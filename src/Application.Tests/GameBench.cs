using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Tests;

// A game wired from its parts by hand, as GameFactory in the adapters wires one, for the tests that read the game's internal parts.
// This pair reaches no adapter, so the original's encodings are stand-ins: a settler's snapshot holds its state code alone, the residue
// a settler keeps is the one its activity carries, the castle holds the start stock's row 0 as the table gives it, and the game has no
// digest. The maps are flat: no map generator runs here.
static class GameBench
{
    // The settler's state code (its activity's code), the one field of a snapshot the history reads.
    sealed class StateSnapshots(SettlerTable settlers) : IThingSnapshots
    {
        public ThingState Building(int slot) => new() { Fields = [] };

        public ThingState Flag(int slot) => new() { Fields = [] };

        public ThingState Settler(int slot) =>
            new() { Fields = slot < settlers.Count ? [("state", settlers[slot].Activity.Code)] : [] };

        public string GoodText(Good good) => good.Name;
    }

    sealed class GeneratorDraws(RandomGenerator start) : IRandomDraws
    {
        public RandomGenerator Generator { get; private set; } = start;

        public ushort Draw()
        {
            Generator = Generator.Step();

            return Generator.W0;
        }
    }

    sealed class NoDigest : IGameDigest
    {
        public ulong Of(Game game) => throw new NotSupportedException("the bench's game has no digest");
    }

    // A map of the given size (the first offered one by default) whose every node is grass at height 1, as a layout's flat grass map is, with the generator a
    // layout of the seed 1234,5678,1234 starts from.
    public static Map Flat(MapSize? size = null)
    {
        var map = new Map(size ?? MapSize.Offered[0])
        {
            Generator = new RandomGenerator
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x1234,
            }
                .Step()
                .Step(),
        };
        for (var index = 0; index < map.Count; index++)
        {
            map.At(index).Height = 1;
            map.At(index).Upper = Terrain.Lowland;
            map.At(index).Lower = Terrain.Lowland;
        }

        return map;
    }

    // The game in the state the other bench game left, wired with what that one was started with.
    public static Game Restored(RuleTables tables, GameState state) =>
        Create(
            tables,
            new Map(state.Map),
            state.Start.EveryPassTurns,
            state.Start.HandsOutGoods,
            state.Start.SettlerSupply,
            state.Start.SettlerRate,
            state.Start.Setup,
            state: state
        );

    // The game on the map with the tables, at tick 0 with no castle, or in the state given.
    public static Game Create(
        RuleTables tables,
        Map map,
        bool everyPassTurns = false,
        bool handsOutGoods = false,
        bool settlerSupply = false,
        int settlerRate = 0,
        GameStart? setup = null,
        Action<int>? survey = null,
        IRandomDraws? passDraws = null,
        GameState? state = null
    )
    {
        var clock = new GameClock();
        var storages = new StorageTable(tables.Catalog);
        var players = new PlayerBlocks(tables.MilitaryDefaults, setup, tables.DistributionDefaults, tables.Characters);
        var settings = players.Distribution;
        var flags = new FlagTable(state is null ? [] : state.Flags);
        var network = new RoadNetwork(state is null ? [] : state.Roads);
        var buildings = new BuildingTable(state is null ? [] : state.Buildings);
        var settlers = new SettlerTable(state is null ? [] : state.Settlers)
        {
            Capacity = SettlerTable.SizeOf(map.Size),
        };
        var behaviours = new ActivityRegistry();
        var draws = new GeneratorDraws(state?.Generator ?? map.Generator);
        Game? game = null;
        var history = new GameHistory(new StateSnapshots(settlers), () => game!.TickCount);
        var movement = new SettlerMovement(map, buildings, tables, () => clock.Now, activity => activity.Residue);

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
            (player, good) => storages.Of(player).Add(good),
            () => causes.InLayout
        );
        var supplies = settlerSupply
            ? new SettlerSupplies(
                [.. Enumerable.Repeat(settlerRate, Territory.Players)],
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
            player => players.HasCastle(player),
            id => causes.ForgetPlacement(id),
            territory,
            players,
            () => causes.Sender,
            storages
        );
        territory.TakeDownLost = removal.TakeDownLostNode;
        var modules = JobModules.Build(
            new JobParts
            {
                Movement = movement,
                Settings = settings,
                Buildings = buildings,
                Flags = flags,
                History = history,
                Draws = draws,
                LayGood = (flag, place, good) => goods.LayGood(flag, place, good),
                Hut = hut,
                Players = players,
                Removal = removal,
            }
        );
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
                passDraws ?? draws,
                removal
            ),
            modules,
            handsOutGoods
                ? new StorageDistribution(tables, storages.All, flags, network, buildings, settlers, draws, history)
                : null,
            supplies,
            // The pass reads the player blocks and the draws only for a game with a computer player, so the other bench games keep the pass they had.
            players.HasComputer
                ? players
                : null,
            players.HasComputer ? passDraws ?? draws : null,
            new EmergencyCheck(players, storages, buildings)
        )
        {
            EveryPassTurns = everyPassTurns,
            Survey = survey ?? (_ => { }),
            Executor = ComputerExecutor
                .Of(
                    players,
                    survey ?? (_ => { }),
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
                        passDraws ?? draws,
                        () => game!.Sink
                    ),
                    flagRoads: new FlagRoads(
                        players,
                        map,
                        slot => flags[slot].IsStorage && storages.OfFlag(slot) is not null,
                        tables,
                        () => new ComputerRoads(tables, map, buildings, network, flags),
                        () => game!.Sink,
                        survey ?? (_ => { })
                    )
                )
                .Turn,
        };
        var garrison = new Garrison(movement, settlers, buildings, roster, territory, history, tables.Catalog, players);
        var attacks = new AttackLaunch(movement, settlers, buildings, flags, tables.Catalog, players, history, causes);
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
        // simplicity: the castle's stock is the row 0 of the tables as it stands; StartStock in the adapters also takes away what the
        // castle's construction and first settlers use. A test that needs a stock names it in its castle command (Command.Stock).
        var startStock = tables.StartStock[0].ToDictionary(entry => entry.Key, entry => (int)entry.Value);
        var parts = new GameParts
        {
            Start = new StartParameters
            {
                StockLevel = 0,
                EveryPassTurns = everyPassTurns,
                HandsOutGoods = handsOutGoods,
                SettlerSupply = settlerSupply,
                SettlerRate = settlerRate,
                Setup = setup ?? GameStart.Default,
            },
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
                    [.. Enumerable.Repeat(startStock, Territory.Players)],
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
            Digest = new NoDigest(),
        };
        game = state is null ? new Game(parts) : Game.Restore(parts, state);

        return game;
    }

    // Applies a command of player 0 at the game's tick and ticks once.
    public static void Do(
        Game game,
        int kind,
        int x,
        int y,
        int[]? directions = null,
        IReadOnlyList<Job>? settlers = null
    )
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = kind,
                X = x,
                Y = y,
                Directions = directions,
                Settlers = settlers,
            }
        );
        game.Tick();
    }

    // Applies a command of player 0 at once, with no tick, as a layout's entry does (Layout.Apply), and tells whether the game
    // applied it.
    public static bool Apply(Game game, int kind, int x, int y, int[]? directions = null)
    {
        var revision = game.Revision;
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = kind,
                X = x,
                Y = y,
                Directions = directions,
            }
        );
        game.ApplyCommands();

        return game.Revision > revision;
    }

    public static void Run(Game game, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            game.Tick();
        }
    }
}
