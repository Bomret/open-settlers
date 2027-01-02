using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Adapters.Simulation;

/// <summary>
/// Builds a <see cref="Game"/>: it makes every part and wires the graph by hand, the rules in the application layer and the
/// original's encodings (the digest, the residue of a settler's item) from the adapters.
/// </summary>
public static class GameFactory
{
    /// <summary>
    /// A game on <paramref name="map"/> with the rule tables of <paramref name="tables"/> (read from the install's program), at
    /// tick 0 with no command queued and no castle. Each player's castle will hold the stock (<see cref="StartStock.At"/>) of
    /// the level its setup names (<see cref="PlayerSetup.StockLevel"/>), else of <paramref name="stockLevel"/>, and a computer player
    /// reads the same level (<see cref="OpponentFields.StartStock"/>). The game changes the map it is given: placing the castle writes the castle, its flag,
    /// the heights, and the territory into the map. With <paramref name="everyPassTurns"/> each pass gives the settlers in
    /// motion one more turn (<see cref="MainPass.EveryPassTurns"/>). <paramref name="digest"/> is the game's digest port,
    /// <see cref="GameDigest"/> by default. With <paramref name="handsOutGoods"/> the pass of the last phase of each cycle runs the
    /// original's phase routine. That routine draws once from the generator and hands the storages' goods out to the requests of building
    /// sites (<see cref="StorageDistribution"/>). The scenarios that compare a game with an emulator verb that skips the phase routine
    /// leave it off. With <paramref name="settlerSupply"/> each player's storages gain new settlers and knights over time at the settler
    /// rate its setup names (<see cref="PlayerSetup.SettlerRate"/>), else at <paramref name="settlerRate"/>, 0 to 40
    /// (<see cref="SettlerSupply"/>). A rate outside that range is refused. Without the supply no rate is read. The games that
    /// replay a recording made without the supply leave it off. <paramref name="withoutModulesOf"/> names job types whose rules module the
    /// game leaves out. The tests of the converter worker use it to play an original converter without its own module (ADR 0022), and a
    /// game of play never gives it. The <paramref name="setup"/> names the players in the game and any second party, which is
    /// not in the game, as the original's player setup (<c>0x42055e</c>) fixes them at the start. Without it the game has player 0 alone
    /// (<see cref="GameStart.Default"/>). Every game runs the player's emergency program (<see cref="EmergencyState"/>), which the castle's
    /// placement starts, as the original runs it for a player in the game (byte 2 bit 6). A setup can mark a player
    /// <see cref="PlayerSetup.OutOfGame"/> (<see cref="GameStart.Replay"/>), which leaves the bit clear, as the emulator verbs that run without the
    /// settler supply do. That player still gives commands, but its placement starts no program and the player check
    /// <c>0x42abed</c> skips it. The worlds that replay such a recording say so, and a game of play never does. With <paramref name="draws"/> the
    /// game draws its random words from that port. A game of play gives none and draws from the generator the map's generation left
    /// (<see cref="GeneratorDraws"/>). A test that replays a recording sets the generator it reads at a pass with it.
    /// <paramref name="keptEvents"/> is the limit of the game's <see cref="EventStore"/>. A test that runs past the limit gives a small one.
    /// </summary>
    public static Game Create(
        RuleTables tables,
        Map map,
        int stockLevel = 0,
        bool everyPassTurns = false,
        IGameDigest? digest = null,
        bool handsOutGoods = false,
        bool settlerSupply = false,
        int settlerRate = 0,
        IReadOnlyCollection<Type>? withoutModulesOf = null,
        GameStart? setup = null,
        IRandomDraws? draws = null,
        int keptEvents = EventStore.Limit
    ) =>
        Build(
            tables,
            map,
            new StartParameters
            {
                StockLevel = stockLevel,
                EveryPassTurns = everyPassTurns,
                HandsOutGoods = handsOutGoods,
                SettlerSupply = settlerSupply,
                SettlerRate = settlerRate,
                Setup = setup is null ? GameStart.Default : setup with { Players = [.. setup.Players] },
            },
            draws ?? new GeneratorDraws(map.Generator),
            digest,
            withoutModulesOf,
            state: null,
            keptEvents
        );

    /// <summary>
    /// A game that goes on from <paramref name="state"/> as the game it was taken from does (<see cref="Game.State"/>), with the rule tables of the same
    /// content set. It shares nothing with that game. Its history starts anew (<see cref="Game.Restore"/>). Throws <see cref="ArgumentException"/> where
    /// the state does not fit the tables or itself. <paramref name="digest"/> and <paramref name="withoutModulesOf"/> are those of
    /// <see cref="Create"/>.
    /// </summary>
    public static Game Restore(
        RuleTables tables,
        GameState state,
        IGameDigest? digest = null,
        IReadOnlyCollection<Type>? withoutModulesOf = null
    ) =>
        Build(
            tables,
            new Map(state.Map),
            state.Start,
            new GeneratorDraws(state.Generator),
            digest,
            withoutModulesOf,
            state
        );

    // The one wiring of a game: at its start, or from the state given.
    static Game Build(
        RuleTables tables,
        Map map,
        StartParameters start,
        IRandomDraws draws,
        IGameDigest? digest,
        IReadOnlyCollection<Type>? withoutModulesOf,
        GameState? state,
        int keptEvents = EventStore.Limit
    )
    {
        var stockLevel = start.StockLevel;
        var setup = start.Setup;
        ArgumentOutOfRangeException.ThrowIfNegative(stockLevel);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stockLevel, byte.MaxValue);
        // Two code-less entries of one kind with one word: the flag word, the carrier's mode, the building table's item, a settler's
        // item, the snapshot, and the digest could not tell them apart.
        var catalog = tables.Catalog;
        ExporterWords.CheckCodeless(
            "goods",
            catalog.Goods.Where(entry => entry.OriginalCode is null).Select(entry => entry.Name),
            nameof(tables)
        );
        ExporterWords.CheckCodeless(
            "building types",
            catalog.Buildings.Where(entry => entry.OriginalCode is null).Select(entry => entry.Name),
            nameof(tables)
        );
        ExporterWords.CheckCodeless(
            "jobs",
            catalog.Jobs.Where(entry => entry.OriginalCode is null).Select(entry => entry.Name),
            nameof(tables)
        );
        var clock = new GameClock();
        var storages = new StorageTable(tables.Catalog);
        var players = new PlayerBlocks(
            tables.MilitaryDefaults,
            setup,
            tables.DistributionDefaults,
            tables.Characters,
            (byte)stockLevel
        );
        if (players.HasComputer && tables.ObjectCounters is null)
        {
            throw new ArgumentException(
                "The content set states no object counter table, so no player can be a computer player.",
                nameof(tables)
            );
        }

        if (players.HasComputer && tables.AttackChances is null)
        {
            throw new ArgumentException(
                "The content set states no attack chance table, so no player can be a computer player.",
                nameof(tables)
            );
        }

        if (players.HasComputer && tables.RoadAvoidance is null)
        {
            throw new ArgumentException(
                "The content set states no road avoidance shapes, so no player can be a computer player.",
                nameof(tables)
            );
        }

        var settings = players.Distribution;
        var flags = new FlagTable(state is null ? [] : state.Flags);
        var network = new RoadNetwork(state is null ? [] : state.Roads);
        var buildings = new BuildingTable(state is null ? [] : state.Buildings);
        var settlers = new SettlerTable(state is null ? [] : state.Settlers)
        {
            Capacity = SettlerTable.SizeOf(map.Size),
        };
        var behaviours = new ActivityRegistry();
        // The history reads the tick count of the game, which exists once the parts are wired.
        Game? game = null;
        var history = new GameHistory(
            new SnapshotExporter(settlers, buildings, flags, tables.Catalog, players),
            () => game!.TickCount,
            keptEvents
        );
        var movement = new SettlerMovement(
            map,
            buildings,
            tables,
            () => clock.Now,
            activity => SettlerEncoder.ResidueOf(activity, tables.Catalog)
        )
        {
            SlotZeroIsNobody = setup.WithoutSettlerDummy,
        };

        var goods = new GoodsTransport(movement, flags, network, history, buildings);
        var walkHome = new WalkHomeBehavior(movement, storages, flags, network, history, draws);
        var causes = new Causes(history, buildings, walkHome);
        var territory = new Territory(map, buildings, tables);
        var statistics = new Statistics(
            players,
            territory.OwnedNodes,
            clock,
            tables.Catalog.Goods.Select(entry => new Good { Name = entry.Name })
        );
        var hut = new HutWork(
            movement,
            settlers,
            flags,
            history,
            draws,
            walkHome,
            (flag, place, good) => goods.LayGood(flag, place, good),
            () => causes.InLayout,
            statistics
        );
        var roster = new CastleRoster(
            movement,
            settlers,
            buildings,
            flags,
            network,
            history,
            causes,
            draws,
            clock,
            storages,
            tables,
            players,
            hut
        );
        var roadStep = new RoadStep(movement, settlers, history, causes);
        var carriers = new CarrierBehavior(
            movement,
            settlers,
            buildings,
            flags,
            network,
            history,
            goods,
            roster,
            roadStep.Step,
            (buildingSlot, good) => storages.OfBuilding(buildingSlot)?.Add(good),
            () => causes.InLayout
        );
        var supplies = start.SettlerSupply
            ? new SettlerSupplies(
                OfEachPlayer(setup, entry => entry.SettlerRate, start.SettlerRate),
                clock,
                storages,
                buildings,
                settlers,
                history,
                players,
                territory
            )
            : null;
        var removal = new Removal(
            movement,
            settlers,
            buildings,
            flags,
            network,
            history,
            carriers,
            goods,
            walkHome.Begin,
            players.HasCastle,
            id => causes.ForgetPlacement(id),
            territory,
            players,
            () => causes.Sender,
            storages
        );
        territory.TakeDownLost = removal.TakeDownLostNode;
        // The job rules modules (ADR 0016): the generated registry builds each from the shared parts.
        var parts = new JobParts
        {
            Territory = territory,
            Removal = removal,
            Settlers = settlers,
            Players = players,
            Settings = settings,
            Movement = movement,
            Buildings = buildings,
            Flags = flags,
            History = history,
            Draws = draws,
            LayGood = (flag, place, good) => goods.LayGood(flag, place, good),
            Hut = hut,
        };
        var modules = JobModules
            .Build(parts)
            .Where(module => withoutModulesOf?.Contains(module.JobType) != true)
            .ToArray();
        foreach (var module in modules)
        {
            hut.RegisterModule(module);
            module.Register(behaviours);
        }

        var walks = new WalkBehavior(
            movement,
            buildings,
            flags,
            network,
            history,
            causes,
            clock,
            walkHome,
            carriers,
            roadStep,
            roster,
            settlers,
            modules
        );
        roster.Register(behaviours);
        walks.Register(behaviours);
        removal.Register(behaviours);
        carriers.Register(behaviours);
        hut.Register(behaviours);
        walkHome.Register(behaviours);
        var attacks = new AttackLaunch(movement, settlers, buildings, flags, tables.Catalog, players, history, causes);
        var opponent = new ComputerOpponent(players, map, buildings, tables, draws, players.HasCastle);
        var executor = ComputerExecutor.Of(
            players,
            computer => opponent.Survey(computer),
            new Census(players, buildings, settlers, storages, tables.Catalog),
            new SitePruning(map, tables, players),
            review: new BuildingReview(
                players,
                buildings,
                map,
                () => game!.Sink,
                new StorehouseReview(
                    players,
                    buildings,
                    map,
                    storages,
                    flags,
                    goods,
                    network,
                    tables.Catalog,
                    OpponentNumbering.Original
                )
            ),
            settings: new SettingsTask(
                players,
                buildings,
                settlers,
                storages.OfPlayer,
                territory.OwnedNodes,
                draws,
                () => game!.Sink
            ),
            flagRoads: new FlagRoads(
                players,
                map,
                slot => flags[slot].IsStorage && storages.OfFlag(slot) is not null,
                tables,
                () => new ComputerRoads(tables, map, buildings, network, flags),
                () => game!.Sink,
                computer => opponent.Survey(computer)
            ),
            build: BuildTask(
                players,
                map,
                buildings,
                tables,
                territory,
                flags,
                network,
                (command, cause) => game!.Sink.Send(command, cause),
                computer => opponent.Survey(computer)
            ),
            attack: new AttackTask(
                players,
                map,
                buildings,
                settlers,
                opponent,
                tables.AttackChances?.Words ?? [],
                (player, x, y) => attacks.OfferAt(player, x, y)?.Total ?? 0,
                draws,
                computer => opponent.Survey(computer),
                () => game!.Sink
            ),
            siting: new CastleSiting(
                players,
                map,
                buildings,
                tables,
                draws,
                () => clock.Now,
                computer => opponent.Survey(computer),
                (command, cause) => game!.Sink.Send(command, cause)
            )
        );
        var pass = new MainPass(
            clock,
            tables,
            map,
            flags,
            settlers,
            buildings,
            history,
            causes,
            new TablePass(settlers, buildings, behaviours),
            carriers,
            hut,
            removal,
            roster,
            new SitePass(
                map,
                flags,
                tables,
                settings,
                modules,
                roster.AskForWorker,
                players,
                buildings,
                draws,
                removal
            ),
            modules,
            start.HandsOutGoods
                ? new StorageDistribution(tables, storages.All, flags, network, buildings, settlers, draws, history)
                : null,
            supplies,
            players,
            draws,
            new EmergencyCheck(players, storages, buildings),
            territory.OwnedNodes
        )
        {
            EveryPassTurns = start.EveryPassTurns,
            // The survey of a computer player (phases 0 to 31): its castle bit is set once the player has its castle.
            Survey = computer => opponent.Survey(computer),
            Executor = executor.Turn,
        };
        var garrison = new Garrison(movement, settlers, buildings, roster, territory, history, tables.Catalog, players);
        var placement = new BuildingPlacement(
            tables,
            map,
            flags,
            buildings,
            history,
            causes,
            removal,
            territory,
            players
        );
        RoadPlanner[] planners =
        [
            .. Enumerable.Range(0, Territory.Players).Select(player => new RoadPlanner(tables, map, players, player)),
        ];
        IReadOnlyDictionary<Good, int>[] startStocks =
        [
            .. OfEachPlayer(setup, entry => entry.StockLevel, stockLevel).Select(level => StartStock.At(tables, level)),
        ];
        var gameParts = new GameParts
        {
            Start = start,
            Tables = tables,
            Map = map,
            Storages = storages,
            Flags = flags,
            Network = network,
            Buildings = buildings,
            Territory = territory,
            Garrison = garrison,
            Attacks = attacks,
            Players = players,
            Settlers = settlers,
            History = history,
            Causes = causes,
            Clock = clock,
            Statistics = statistics,
            Draws = draws,
            Movement = movement,
            Behaviours = behaviours,
            Pass = pass,
            Roster = roster,
            Carriers = carriers,
            Goods = goods,
            Removal = removal,
            WalkHome = walkHome,
            Walks = walks,
            Hut = hut,
            Placement = placement,
            RoadPlanner = planners[0],
            Queue = new CommandQueue(),
            Handlers =
            [
                new PlaceCastleHandler(
                    tables,
                    map,
                    storages,
                    startStocks,
                    flags,
                    buildings,
                    roster,
                    history,
                    causes,
                    territory,
                    players,
                    supplies
                ),
                new PlaceFlagHandler(tables, map, players, flags, history, causes, removal, buildings),
                new BuildRoadHandler(planners, network, carriers, history, causes),
                new PlaceBuildingHandler(placement),
                new RemoveFlagHandler(removal),
                new RemoveBuildingHandler(removal),
                new RemoveRoadHandler(removal),
                new TakeInRoadsHandler(map, flags, history, causes, removal),
                new SetSettingHandler(players, storages, history, causes),
                new SendGeologistHandler(tables, map, players, roster, history, causes),
                new AttackHandler(attacks),
                new RecruitHandler(settlers, storages, players, history, causes),
                new SetSwitchHandler(movement, settlers, buildings, storages, flags, tables, history, causes, removal),
            ],
            Supplies = supplies,
            Digest = digest ?? new GameDigest(),
        };
        game = state is null ? new Game(gameParts) : Game.Restore(gameParts, state);

        return game;
    }

    /// <summary>
    /// Sends the road the computer player's search chose, from the flag at (x, y). Where the road ends at a new flag, the road is judged first, so a
    /// road the rules refuse leaves no flag; then the flag goes out, the take-in of the roads around it where the plan says so, and the road
    /// (<c>docs/rules/computer-roads.md</c>). Returns whether the road stands.
    /// </summary>
    internal static bool BuildRoad(
        RoadNetwork network,
        Func<Command, string, bool> send,
        Func<int, int, int, IReadOnlyList<int>, bool> allows,
        int player,
        int x,
        int y,
        RoadPlan plan
    )
    {
        const string Cause = "build task";
        Command At(int kind, int column, int row) =>
            new()
            {
                Tick = 0,
                Player = player,
                Kind = kind,
                X = column,
                Y = row,
            };

        if (
            plan.EndsAtNewFlag
            && (!allows(player, x, y, plan.Directions) || !send(At(CommandKind.PlaceFlag, plan.EndX, plan.EndY), Cause))
        )
        {
            return false;
        }

        if (plan.TakesInRoads)
        {
            send(At(CommandKind.TakeInRoads, plan.EndX, plan.EndY), Cause);
        }

        // A flag on a road splits it, so the count is taken after the flag.
        var count = network.Roads.Count;
        send(At(CommandKind.BuildRoad, x, y) with { Directions = [.. plan.Directions] }, Cause);

        return network.Roads.Count > count;
    }

    /// <summary>
    /// Whether the road rules allow the player's road from the flag at (x, y) to a flag that is not placed yet, so that flag and road come
    /// together or not at all.
    /// </summary>
    internal static bool RoadAllowed(
        RuleTables tables,
        Map map,
        PlayerBlocks players,
        int player,
        int x,
        int y,
        IReadOnlyList<int> directions
    ) => new RoadPlanner(tables, map, players, player).Check(x, y, directions, flagAtEnd: true) == RoadStatus.Complete;

    // A start parameter of each player by its number: the value its setup names, else the game's.
    static int[] OfEachPlayer(GameStart setup, Func<PlayerSetup, byte?> named, int ofTheGame) =>
        [
            .. Enumerable
                .Range(0, Territory.Players)
                .Select(player =>
                    setup.Players.Where(entry => entry.Player == player).Select(named).FirstOrDefault() ?? ofTheGame
                ),
        ];

    // The build task (0x469a7a): its placement sends the player's commands through the game's sink, which exists once
    // the game does. Its road search sends a flag where the road ends at a new one. Then it sends the take-in of roads
    // where the plan asks for it, and then the road.
    static ComputerBuildTask BuildTask(
        PlayerBlocks players,
        Map map,
        BuildingTable buildings,
        RuleTables tables,
        Territory territory,
        FlagTable flags,
        RoadNetwork network,
        Func<Command, string, bool> send,
        Action<int> survey
    )
    {
        // The road search is built at its first placement, as the roads-and-flags task builds its own: the rule tables of a game whose computer
        // player never places may hold no avoidance shapes.
        var roads = new Lazy<ComputerRoads>(() => new ComputerRoads(tables, map, buildings, network, flags));
        bool Allows(int player, int x, int y, IReadOnlyList<int> directions) =>
            RoadAllowed(tables, map, players, player, x, y, directions);

        var placement = new ComputerPlacement(
            players,
            map,
            buildings,
            tables,
            players.HasCastle,
            territory.OwnedNodes,
            send,
            (player, x, y, settings) =>
                roads.Value.Run(player, x, y, settings, plan => BuildRoad(network, send, Allows, player, x, y, plan))
        );

        return new ComputerBuildTask(
            players,
            buildings,
            tables.Catalog,
            territory.OwnedNodes,
            placement.Place,
            survey,
            send
        );
    }
}
