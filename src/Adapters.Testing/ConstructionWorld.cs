using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Adapters.Testing;

// A game on made-up tables for the rules of construction that need no install: the map of the seed 1234,5678,9ABC with its castle at
// 15,5 and its flag at 16,6, no tree anywhere, the flags 18,6, 19,4, and 17,3 (slots 1 to 3) with roads from the castle's flag east
// to 18,6 and from there to 19,4, as HutTests lays them. A building at 17,5 has its flag at 18,6, which a road joins to the castle.
public static class ConstructionWorld
{
    // The jobs of the castle's settlers after its first (docs/rules/castle.md), in the order of their slots.
    static readonly Job[] CastleJobs =
    [
        new Jobless(),
        new Jobless(),
        new Jobless(),
        new Jobless(),
        new Jobless(),
        new Knight(0),
        new Knight(0),
        new Knight(0),
        new Toolmaker(),
        new Woodcutter(),
        new Sawmiller(),
        new Stonecutter(),
        new Digger(),
        new Builder(),
        new Fisher(),
        new Geologist(),
        new Geologist(),
        new Miner(),
        new Miner(),
    ];

    // The castle's settlers with no settler of the jobs given: a castle that has run out of them. A castle command names them
    // (Command.Settlers).
    public static IReadOnlyList<Job> CastleJobsWithout(params Job[] jobs) =>
        [.. CastleJobs.Where(job => !jobs.Contains(job))];

    // With castleSettlers the castle holds those settlers after its first in place of its 20 first settlers (CastleJobsWithout). With
    // planks the castle holds that many planks beside the made-up start stock, which holds none: a castle with no plank starts the player's
    // plank emergency at its first check (docs/rules/emergency-program.md), which gives the sites of the other types and the toolmaker no
    // plank rank, so a test of a rule that is not the emergency's holds planks in the castle. A world with planks names its stock, and a named
    // stock sets nothing aside (docs/rules/emergency-program.md): such a world owes no 7 planks and 2 stones and gets no payback.
    public static Game Create(
        RuleTables? tables = null,
        bool handsOutGoods = false,
        bool everyPassTurns = false,
        bool settlerSupply = false,
        int settlerRate = 0,
        IReadOnlyList<Job>? castleSettlers = null,
        IReadOnlyCollection<System.Type>? withoutModulesOf = null,
        int planks = 0
    )
    {
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x9ABC,
            },
            MapSize.Offered[0]
        );
        for (var index = 0; index < map.Count; index++)
        {
            if (map.At(index).Object.Kind == MapObjectKind.Tree)
            {
                map.At(index).Object = MapObject.None;
            }
        }

        tables ??= ConstructionTables.Tables();
        var game = GameFactory.Create(
            tables,
            map,
            handsOutGoods: handsOutGoods,
            everyPassTurns: everyPassTurns,
            settlerSupply: settlerSupply,
            settlerRate: settlerRate,
            withoutModulesOf: withoutModulesOf,
            // The emulator verbs run without the settler supply leave the player out of the game.
            setup: settlerSupply ? null : GameStart.Replay
        );
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 15,
                Y = 5,
                Settlers = castleSettlers,
                Stock =
                    planks == 0
                        ? null
                        : StartStock
                            .At(tables, 0)
                            .ToDictionary(e => e.Key, e => e.Value + (e.Key == Good.Plank ? planks : 0)),
            }
        );
        game.Tick();
        foreach (var (x, y) in new[] { (18, 6), (19, 4), (17, 3) })
        {
            Do(game, CommandKind.PlaceFlag, x, y);
        }

        Do(game, CommandKind.BuildRoad, 16, 6, [0, 0]);
        Do(game, CommandKind.BuildRoad, 18, 6, [5, 5, 0]);

        return game;
    }

    public static void Do(Game game, int kind, int x, int y, int[]? directions = null)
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
            }
        );
        game.Tick();
    }

    public static void Site(Game game, BuildingType type, int x, int y)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceBuilding,
                X = x,
                Y = y,
                Building = type,
            }
        );
        game.Tick();
    }

    // The longest run of passes, over the ticks, in which a settler the view draws (Activity.IsDrawn) had no time left of its step:
    // its figure stands still until its next turn. Also the activity types such a settler was seen in.
    public static (int Longest, HashSet<System.Type> Seen) LongestStall(Game game, int ticks)
    {
        var stalls = new Dictionary<int, int>();
        var seen = new HashSet<System.Type>();
        var longest = 0;
        for (var tick = 0; tick < ticks; tick++)
        {
            game.Tick();
            for (var slot = 0; slot < game.Settlers.Count; slot++)
            {
                var settler = game.Settlers[slot];
                var drawn = settler.Activity.IsDrawn;
                var ended = ClockUnits.Since(game.Clock.Now, settler.Stamp) >= settler.Timer;
                stalls[slot] = drawn && ended ? stalls.GetValueOrDefault(slot) + 1 : 0;
                longest = System.Math.Max(longest, stalls[slot]);
                if (drawn)
                {
                    seen.Add(settler.Activity.GetType());
                }
            }
        }

        return (longest, seen);
    }

    public static void Run(Game game, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            game.Tick();
        }
    }

    // The settlers of a job, in the order of their slots.
    public static Settler[] OfJob(Game game, Job job) =>
        [.. game.Settlers.Skip(1).Where(settler => settler.Job == job)];
}
