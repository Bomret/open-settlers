using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Application;

/// <summary>
/// A game: a <see cref="Map"/> and a queue of <see cref="Command"/>s, advanced one tick (ADR 0005) at a time, the commands due
/// at a tick applied player by player, each player's in the order of the <see cref="Enqueue"/> calls, so that the order in which the
/// commands of different players arrive does not change the game (INV-0002).
/// The game only applies commands, runs the tick in the original's order, and builds the digest: each kind of command has its
/// handler, the tick is the main pass, the digest is the port's, and everything else a caller reaches is a read-only part or a
/// read-only query (<see cref="SearchOf"/>).
/// The behaviours that change the game are internal. The digest reads the game's state as values, a layout's setup is a set of
/// operations of the game, and the removal is a query.
/// </summary>
/// <remarks>
/// A game of <paramref name="parts"/>, at tick 0 with no command queued and no castle. Throws
/// <see cref="ArgumentException"/> where two handlers apply the same kind.
/// </remarks>
/// <param name="parts">The parts the game is built from.</param>
public sealed class Game(GameParts parts)
{
    /// <summary>Ticks in a second at normal speed: 4 timer calls of 20 milliseconds make one tick.</summary>
    public const double TicksPerSecond = 12.5;

    readonly GameParts _parts = parts;
    readonly List<Command> _applied = [];
    IReadOnlyList<Command>? _appliedView;

    /// <summary>The handler of each kind of command.</summary>
    internal IReadOnlyDictionary<int, ICommandHandler> Handlers { get; } =
        parts.Handlers.ToDictionary(handler => handler.Kind);

    /// <summary>
    /// The number of commands applied so far. A view that draws the flags, roads, and buildings redraws when it changes: a
    /// taken-down flag leaves the lists as long as they were.
    /// </summary>
    public int Revision => _applied.Count;

    /// <summary>The number of ticks run so far; the next <see cref="Tick"/> is the tick with this number.</summary>
    public long TickCount { get; private set; }

    /// <summary>The map the game is played on.</summary>
    public Map Map => _parts.Map;

    /// <summary>The rule tables.</summary>
    public RuleTables Tables => _parts.Tables;

    /// <summary>Player 0's distribution settings (<c>docs/rules/distribution.md</c>): <see cref="SettingsOf"/> for player 0.</summary>
    public DistributionSettings Settings => SettingsOf(0);

    /// <summary>The distribution settings of the player. Throws <see cref="ArgumentOutOfRangeException"/> for a player outside 0 to 3, naming it.</summary>
    public DistributionSettings SettingsOf(int player) => _parts.Players.Distribution[Territory.CheckPlayer(player)];

    /// <summary>
    /// The storage items of the game in the order of their slots (<c>CONTEXT.md</c>, ADR 0027). They are the castles and the storehouses of every
    /// player, each with its goods, its waiting settlers, and its counts of leaving and jobless settlers.
    /// </summary>
    public StorageTable Storages => _parts.Storages;

    /// <summary>
    /// The flags in the order of their slots in the flag table, each placed flag in the next free slot, those of every player in
    /// the one table. Empty before the first flag is placed.
    /// </summary>
    public FlagTable Flags => _parts.Flags;

    /// <summary>The finished roads in the order they were built, and the questions the rules ask of them.</summary>
    public RoadNetwork Network => _parts.Network;

    /// <summary>The values of the players' blocks the rules read: the counts of knights a second party's building made.</summary>
    public PlayerBlocks Players => _parts.Players;

    /// <summary>The sink through which the computer opponent's tasks send their commands: applied at once, never queued.</summary>
    public CommandSink Sink => _sink ??= new CommandSink(Players, () => TickCount, Send);

    CommandSink? _sink;

    /// <summary>The number of nodes the player (0 to 3) owns, as the territory update counted them (each node's owner is in <see cref="Map"/>).</summary>
    public int OwnedNodes(int player) => _parts.Territory.OwnedNodes(player);

    /// <summary>The buildings in the order of their slots, each placed building in the next free slot, the castles among them.</summary>
    public IReadOnlyList<Building> Buildings => _parts.Buildings;

    /// <summary>The settlers in the order of their slots: the castle's first 20, then each created one.</summary>
    public IReadOnlyList<Settler> Settlers => _parts.Settlers;

    /// <summary>The number of settlers the settler table still takes (<see cref="SettlerTable.Room"/>).</summary>
    public int SettlerRoom => _parts.Settlers.Room;

    /// <summary>
    /// The history of the game: the thing IDs, the causes, and the events the rules recorded (ADR 0011). It is outside
    /// <see cref="Digest"/>; no rule reads it.
    /// </summary>
    public GameHistory History => _parts.History;

    /// <summary>
    /// The statistics of the game: each player's shares, their history, and the goods made (<c>docs/rules/statistics.md</c>). They are outside
    /// <see cref="Digest"/>; no rule reads them.
    /// </summary>
    public Statistics Statistics => _parts.Statistics;

    /// <summary>
    /// The number of the player who won, or null while none has (<see cref="Statistics.Winner"/>). Play goes on after it, and it never changes again.
    /// </summary>
    public int? Winner => _parts.Statistics.Winner;

    /// <summary>The game clock, in clock units (16 bits, 8 for each tick): the settlers' timers and stamps count in it.</summary>
    public GameClock Clock => _parts.Clock;

    /// <summary>Player 0's settler supply, or null in a game that does not run it.</summary>
    internal SettlerSupply? Supply => _parts.Supplies?.Of(0);

    /// <summary>Player 0's settler supply's values, or null in a game that does not run it: <see cref="SupplyStateOf"/> for player 0.</summary>
    public SupplyState? SupplyState => SupplyStateOf(0);

    /// <summary>
    /// The values of the player's settler supply, or null in a game that does not run it. Throws <see cref="ArgumentOutOfRangeException"/>
    /// for a player outside 0 to 3, naming it.
    /// </summary>
    public SupplyState? SupplyStateOf(int player)
    {
        Territory.CheckPlayer(player);

        return _parts.Supplies?.Of(player).State();
    }

    /// <summary>The commands applied so far, in the order they were applied.</summary>
    public IReadOnlyList<Command> AppliedCommands => _appliedView ??= _applied.AsReadOnly();

    /// <summary>The index of the flag the carriers' flag pass scans next.</summary>
    public int CarrierFlagCursor => _parts.Carriers.FlagCursor;

    /// <summary>The state of the game's random generator.</summary>
    public RandomGenerator RandomState => _parts.Draws.Generator;

    /// <summary>The state the huts' workers share for the map's object pass.</summary>
    public (ushort Stamp, ushort Timer, int X, int Y, ushort Decay) HutPassState => _parts.Hut.ObjectPassState;

    /// <summary>The phase the main pass is in.</summary>
    public int PassPhase => _parts.Pass.Phase;

    /// <summary>The index of the building the main pass scans next.</summary>
    public int PassScanCursor => _parts.Pass.ScanCursor;

    /// <summary>The occupied places of the shared ground, each as the index of the node and the slot of its settler.</summary>
    public IReadOnlyList<(int Index, int Slot)> OccupiedMovementSlots => [.. _parts.Movement.Occupied];

    /// <summary>The causes the rules give their events.</summary>
    internal Causes Causes => _parts.Causes;

    /// <summary>The game's random generator: it starts as the map's generation left it and draws only in the passes.</summary>
    internal IRandomDraws Draws => _parts.Draws;

    /// <summary>The ground the settlers share.</summary>
    internal SettlerMovement Movement => _parts.Movement;

    /// <summary>The behaviour of each activity type that the table pass hands a settler to.</summary>
    internal ActivityRegistry Behaviours => _parts.Behaviours;

    /// <summary>The pass of the main loop: the phase, the scan cursor, and whether every pass gives the settlers a turn.</summary>
    internal MainPass Pass => _parts.Pass;

    /// <summary>The settlers of the storages and the lists of those that wait.</summary>
    internal CastleRoster Roster => _parts.Roster;

    /// <summary>The carriers: the flag table's pass, the carrier requests, and the walk along the roads.</summary>
    internal CarrierBehavior Carriers => _parts.Carriers;

    /// <summary>The goods on the flags: their destinations, directions, and the exchange with the carriers.</summary>
    internal GoodsTransport Goods => _parts.Goods;

    /// <summary>The removal: the click class of a node, the take-downs, and the split of a road.</summary>
    internal Removal Removal => _parts.Removal;

    /// <summary>The walk home: which settlers are on it, and the rules of its claim, search, and arrival.</summary>
    internal WalkHomeBehavior WalkHome => _parts.WalkHome;

    /// <summary>The walk to an errand and the entry into the building at its end.</summary>
    internal WalkBehavior Walks => _parts.Walks;

    /// <summary>The states the workers of the huts share, and the map's object pass.</summary>
    internal HutWork Hut => _parts.Hut;

    /// <summary>
    /// Stands a finished building of <paramref name="type"/> on the node, as a layout's finished-building entry does
    /// (<see cref="BuildingPlacement.PlaceFinished"/>), and tells whether the placement allowed it. No command gives a finished
    /// building. Stand-in: the placement is logged among the commands applied, as the placement command it replaces, with no type,
    /// so the digests the layouts and scenarios of M3 gave stay.
    /// </summary>
    public bool PlaceFinishedBuilding(BuildingType type, int x, int y, int player = 0)
    {
        if (!_parts.Placement.PlaceFinished(type, x, y, player))
        {
            return false;
        }

        _applied.Add(
            new Command
            {
                Tick = TickCount,
                Player = player,
                Kind = CommandKind.PlaceBuilding,
                X = x,
                Y = y,
            }
        );

        return true;
    }

    /// <summary>
    /// Takes the player's castle down as the capture of a castle does (<see cref="Removal.TakeDown"/>, <c>0x4617fd</c>), with no attacker. It is
    /// the seam of a scenario that starts after a castle fell. Tells whether the player had a castle standing.
    /// </summary>
    public bool TakeCastleDown(int player)
    {
        var castle = _parts.Buildings.FirstOrDefault(building =>
            building.Type == BuildingType.Castle
            && building.Player == player
            && !building.IsDemolishing
            && !building.IsFree
        );
        if (castle is null)
        {
            return false;
        }

        _parts.Removal.TakeDown(castle);

        return true;
    }

    /// <summary>
    /// What the attack window offers the player against the building on the node (<see cref="AttackLaunch.OfferAt"/>), or null where the
    /// node is no target. It reads the game and changes nothing.
    /// </summary>
    public AttackOffer? AttackOffer(int x, int y, int player = 0) => _parts.Attacks.OfferAt(player, x, y);

    /// <summary>
    /// Stands the worker of the finished hut of <paramref name="type"/> on the node inside it, as a layout's finished-building
    /// entry does where the type's job lets its settler stand in the hut (<see cref="WalkBehavior.StandsWorker"/>). Returns why it
    /// refused, or null where the worker stands or the type's worker does not stand in a hut.
    /// </summary>
    public string? StandWorkerInFinishedHut(BuildingType type, int x, int y) =>
        _parts.Walks.StandsWorker(type) ? _parts.Walks.StandWorkerInHut(x, y) : null;

    /// <summary>
    /// Takes the castle's waiting knights of the given jobs inside the finished military building on the node and updates the territory
    /// for it, as a layout's building entry with <c>knights</c> does (<see cref="Garrison.StandKnights"/>). Returns why it refused, with no
    /// change, or null.
    /// </summary>
    public string? StandKnightsInBuilding(int x, int y, IReadOnlyList<Job>? knights) =>
        _parts.Garrison.StandKnights(x, y, knights);

    /// <summary>
    /// Stands a knight of the player on the node, as a setup of a situation does where the emulator's attack recordings put a knight of
    /// another player on a flag (the launch keeps its knights inside while one stands on the building's flag) or give the castle the
    /// knights that the recorded buildings take. The knight waits in the castle and takes no turn that moves it. Returns its slot.
    /// </summary>
    public int StandKnight(int x, int y, int player)
    {
        var slot = _parts.Settlers.Add(
            new Settler(
                new Knight(0),
                player,
                x,
                y,
                _parts.Movement.Clock,
                new WaitsInCastle { Storage = Math.Max(0, _parts.Storages.Of(player).Slot) }
            )
        );
        _parts.Movement.Occupy(Map.Index(x, y), slot);

        return slot;
    }

    /// <summary>
    /// Frees the node at (<paramref name="x"/>, <paramref name="y"/>) of the settler that holds it, as a setup of a situation does where the
    /// emulator's recording stands a castle without the settler who builds it.
    /// </summary>
    public void FreeNode(int x, int y) => _parts.Movement.Release(Map.Index(x, y));

    /// <summary>
    /// Places the carrier of the land road, or the <paramref name="boatman"/> of the water road, that leaves the flag on the node in the
    /// direction, as a layout's settler entry does (<see cref="CarrierBehavior.PlaceCarrierOnRoad"/>). Returns why it refused, or null.
    /// </summary>
    public string? PlaceCarrierOnRoad(int x, int y, int direction, bool boatman = false) =>
        _parts.Carriers.PlaceCarrierOnRoad(x, y, direction, boatman);

    /// <summary>
    /// Puts a good on a place of the flag on the node, as a layout's good entry does (<see cref="GoodsTransport.PlaceGood"/>).
    /// Returns why it refused, or null.
    /// </summary>
    public string? PlaceGood(int x, int y, int place, Good good) => _parts.Goods.PlaceGood(x, y, place, good);

    /// <summary>
    /// Sets or clears the layout mode: while it is set, the rules give their events the cause layout (<see cref="Causes.InLayout"/>).
    /// The caller that sets it clears it again, also where a step of its setup throws.
    /// </summary>
    public void SetLayoutMode(bool inLayout) => _parts.Causes.InLayout = inLayout;

    /// <summary>
    /// The command that removes what stands on the node, by the class of the click (<see cref="CommandKind"/>), or null where
    /// nothing there can be removed.
    /// </summary>
    public int? RemovalCommandAt(int x, int y) => _parts.Removal.CommandAt(x, y);

    /// <summary>The check of the road the player draws.</summary>
    public RoadPlanner RoadPlanner => _parts.RoadPlanner;

    /// <summary>
    /// The job search of the worker of a building of <paramref name="type"/>: the job the rule tables name as its worker
    /// (<see cref="RuleTables.WorkerOf"/>), then that job's rules (<see cref="JobRules.Search"/>). Null for a type with no worker, the
    /// castle included, and for a type whose worker's job declares no search. It reads the game and changes nothing.
    /// </summary>
    public JobSearch? SearchOf(BuildingType type) =>
        Tables.WorkerOf(type) is { } request ? _parts.Hut.RulesOf(request.Job)?.Search : null;

    /// <summary>
    /// Queues a command for its tick, after the commands its player has waiting for that tick. Throws
    /// <see cref="ArgumentOutOfRangeException"/> when that tick has run. Every command is kept, also one equal to another.
    /// </summary>
    public void Enqueue(Command command) => _parts.Queue.Add(command, TickCount);

    /// <summary>
    /// Applies the commands due at this tick, then runs the tick's pass, records the statistics at its end, as the original's main loop does
    /// (<c>0x425a10</c>), and advances the tick count by one.
    /// </summary>
    public void Tick()
    {
        ApplyCommands();
        _parts.Pass.Run();
        _parts.Statistics.Record();
        TickCount++;
    }

    /// <summary>
    /// The full state of the game between two ticks as values (<see cref="GameState"/>), which the later ticks leave alone. Taking it changes nothing in
    /// the game. A game built from it (<see cref="Restore"/>) goes on as this one does.
    /// </summary>
    public GameState State() =>
        new()
        {
            Start = _parts.Start,
            TickCount = TickCount,
            Clock = Clock.Now,
            Generator = RandomState,
            Map = Map.State(),
            Buildings = _parts.Buildings.State(),
            Flags = Flags.State(),
            Roads = Network.State(),
            Settlers = _parts.Settlers.State(),
            Storages = Storages.State(),
            Players = Players.State(),
            Supplies = _parts.Supplies?.State() ?? [],
            OwnedNodes = _parts.Territory.State(),
            OccupiedNodes = [.. _parts.Movement.Occupied],
            ObjectPass = HutPassState,
            PassPhase = PassPhase,
            PassScanCursor = PassScanCursor,
            CarrierFlagCursor = CarrierFlagCursor,
            Statistics = Statistics.State(),
            WaitingCommands = _parts.Queue.State(),
            AppliedCommands = [.. _applied.Select(command => command.Copied())],
            Fills = History.State(),
        };

    /// <summary>
    /// A game that goes on from <paramref name="state"/>. Its <paramref name="parts"/> are new ones: the map, the building, flag, and settler tables, the
    /// roads, and the random generator built from the state already, and every other part as for a new game with the state's start parameters. The
    /// history starts anew, with one <see cref="EventType.Restored"/> event for each thing that stands. Throws <see cref="ArgumentException"/> where the
    /// state does not fit the parts.
    /// </summary>
    public static Game Restore(GameParts parts, GameState state)
    {
        if (parts.Supplies is null && !state.Supplies.IsEmpty)
        {
            throw new ArgumentException("Supplies holds values, and the game runs no settler supply.", nameof(state));
        }

        var game = new Game(parts) { TickCount = state.TickCount };
        game._applied.AddRange(state.AppliedCommands);
        parts.Clock.Restore(state.Clock);
        parts.Storages.Restore(state.Storages);
        parts.Players.Restore(state.Players, parts.Tables.Catalog);
        parts.Supplies?.Restore(state.Supplies);
        parts.Territory.Restore(state.OwnedNodes);
        parts.Movement.Restore(state.OccupiedNodes);
        parts.Hut.Restore(state.ObjectPass);
        parts.Pass.Restore(state.PassPhase, state.PassScanCursor);
        parts.Carriers.Restore(state.CarrierFlagCursor);
        parts.Statistics.Restore(state.Statistics);
        foreach (var command in state.WaitingCommands)
        {
            parts.Queue.Add(command, state.TickCount);
        }

        parts.History.Restore(
            state.Fills,
            state.TickCount,
            Used(parts.Settlers, settler => settler.Activity is Freed),
            Used(parts.Buildings, building => building.IsFree),
            Used(parts.Flags, flag => flag.IsFree)
        );

        return game;
    }

    // The slots of a table that are not free.
    static IEnumerable<int> Used<T>(IReadOnlyList<T> table, Func<T, bool> isFree) =>
        Enumerable.Range(0, table.Count).Where(slot => !isFree(table[slot]));

    /// <summary>The FNV-1a 64-bit fingerprint of the game state the ticks have produced (a command still queued is no part of it).</summary>
    public ulong Digest() => _parts.Digest.Of(this);

    /// <summary>
    /// The layout seam: applies the commands due at this tick and nothing else, with no pass and no tick advance. The layout
    /// loader places its things at tick 0 through it. A game that is played runs only <see cref="Tick"/>.
    /// </summary>
    public void ApplyCommands()
    {
        while (_parts.Queue.TryTakeDue(TickCount, out var command))
        {
            if (Apply(command))
            {
                _applied.Add(command);
            }
        }
    }

    /// <summary>
    /// Applies the command of a computer player at once, in the tick being run (<see cref="CommandSink"/>), and tells whether the rules applied
    /// it. An applied command enters <see cref="AppliedCommands"/> as a person's does; <paramref name="cause"/> names the goal or task that sent
    /// it, which the history records.
    /// </summary>
    internal bool Send(Command command, string cause)
    {
        _parts.Causes.Sender = cause;
        try
        {
            if (!Apply(command))
            {
                return false;
            }

            _applied.Add(command);

            return true;
        }
        finally
        {
            _parts.Causes.Sender = null;
        }
    }

    // Applies a command if its rule allows it and tells whether it did.
    bool Apply(Command command)
    {
        // The commands of a player in the game: a second party is not in the game (0x42055e), so it has no castle and gives no
        // command (the mission start, 0x41eeeb). A player outside 0 to 3 is in no game.
        if (!_parts.Players.IsInGame(command.Player))
        {
            return false;
        }

        var size = Map.Size;
        if (
            CommandKind.TargetsNode(command.Kind)
            && (command.X < 0 || command.X >= size.Width || command.Y < 0 || command.Y >= size.Height)
        )
        {
            return false;
        }

        return Handlers.TryGetValue(command.Kind, out var handler) && handler.Handle(command);
    }
}
