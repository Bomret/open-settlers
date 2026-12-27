using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Storage;

// The lines of settler-searches.txt are the output of the emulator verbs worker and home (tools/GhidraDump/emulate.py, ADR 0008) on a game
// with a castle, flags, roads, and the storages the scenario setting stores stands (storehouses with the stock and the waiting settlers
// the entry names). The engine builds the same game, stands the same storages at once (an item, its flag's storage mark, a keeper inside, the
// waiting settlers), runs the same passes, and must hold what the recording holds: the settlers the requests of a hut (the worker, the
// knight, the carrier, a storehouse's keeper) and of the tail (the move of a settler without a job) sent, with the bytes of each, and the counts and lists of every
// storage item. The home scenarios send a settler of the castle home and compare its bytes and the list words of the storages;
// the home-*-switch-* ones press a storehouse's panel button while the settler walks to it (the setting switch), and compare its item's switch byte.
// The *-refusing-storehouse* and *-emptying-storehouse* scenarios press the button on the nearest storage of a request before it runs.
// The recording lists the list words as the original writes them from the first pass; a settler that waits in a storage enters its list at
// its first turn, which the engine takes within the first 16 passes, so the lists are compared from the pass 16 on. A keeper
// (job 4) enters no list: the list word of his job (+0x42 + 2 * 4) is the item's count of the settlers sent out (+0x4a), and his way in (0x43ceea) writes neither.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class SettlerSearchRecordingTests
{
    const string Fixture = "settler-searches.txt";
    const int FirstListedPass = 16;
    const int HatchetCode = 21;

    sealed record Scenario
    {
        public required string Name { get; init; }

        public required string Command { get; init; }

        public required List<(int Pass, Dictionary<string, string> Fields)> Lines { get; init; }
    }

    public static IEnumerable<object[]> Scenarios => Load().Select(scenario => new object[] { scenario.Name });

    static List<Scenario> Load() =>
        [
            .. EmulatorFixture
                .Load(Fixture)
                .Select(scenario => new Scenario
                {
                    Name = scenario.Name,
                    Command = scenario.Command,
                    Lines =
                    [
                        .. scenario.Lines.Select(fields =>
                            (int.Parse(fields["pass"], CultureInfo.InvariantCulture), fields)
                        ),
                    ],
                }),
        ];

    static int[][] Points(string list) =>
        list.Length == 0 ? [] : [.. list.Split(';').Select(point => point.Split(',').Select(int.Parse).ToArray())];

    static BuildingType TypeOf(int code) =>
        code switch
        {
            2 => BuildingType.Woodcutter,
            3 => BuildingType.BoatBuilder,
            9 => BuildingType.Forester,
            10 => BuildingType.Storehouse,
            11 => BuildingType.GuardHut,
            _ => throw new InvalidOperationException($"no building type for the code {code}"),
        };

    static Job JobOf(int code) =>
        code >= 22 ? new Knight(code - 22) : Job.Ported.Single(job => job.OriginalCode == code);

    // The game of a command up to its commands: the castle, the flags (those of the storages added where the list lacks them), the roads,
    // and what stand stands at the flags. With the setting tr= (a lake) each command is applied at once, the buildings stand before the
    // terrain is written (their sites touch the lake, and the harness stands them by hand), and the roads follow it.
    static Game Start(string[] parts, string settings, Action<Game> stand, out Map map)
    {
        var terrain = settings
            .Split('#')
            .FirstOrDefault(setting => setting.StartsWith("tr=", StringComparison.Ordinal))
            ?[3..];
        MapSize.TryFromValue(int.Parse(parts[1], CultureInfo.InvariantCulture), out var size, out _);
        var seed = parts[2].Split(',').Select(word => Convert.ToUInt16(word, 16)).ToArray();
        map = MapGenerator.Generate(
            TestProgram.Tables(),
            new MapSeed
            {
                W0 = seed[0],
                W1 = seed[1],
                W2 = seed[2],
            },
            size!
        );
        var game = GameFactory.Create(
            TestProgram.Tables(),
            map,
            int.Parse(parts[3], CultureInfo.InvariantCulture),
            setup: GameStart.Replay
        );
        var castle = Points(parts[4]).Single();
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = castle[0],
                Y = castle[1],
            }
        );
        if (terrain is not null)
        {
            game.ApplyCommands();
        }

        var flags = Points(parts[5]).ToList();
        foreach (var entry in Stores(settings))
        {
            var head = entry[0].Split(',').Select(int.Parse).ToArray();
            if (!flags.Any(flag => flag[0] == head[0] && flag[1] == head[1]))
            {
                flags.Add([head[0], head[1]]);
            }
        }

        foreach (var flag in flags)
        {
            game.Enqueue(
                new Command
                {
                    Tick = 0,
                    Player = 0,
                    Kind = CommandKind.PlaceFlag,
                    X = flag[0],
                    Y = flag[1],
                }
            );
            if (terrain is not null)
            {
                game.ApplyCommands();
            }
        }

        if (terrain is not null)
        {
            stand(game);
            RemovalGame.WriteTerrain(map, terrain);
        }

        foreach (var road in parts[6].Split(';').Select(text => text.Split(',')))
        {
            game.Enqueue(
                new Command
                {
                    Tick = 0,
                    Player = 0,
                    Kind = CommandKind.BuildRoad,
                    X = int.Parse(road[0]),
                    Y = int.Parse(road[1]),
                    Directions = [.. road[2].Select(c => c - '0')],
                }
            );
        }

        game.ApplyCommands();
        if (terrain is null)
        {
            stand(game);
        }

        // The worker verb's late roads (the roads after the warm passes, and their pass).
        if (parts[0] == "worker" && parts.Length > 11 && parts[10].Length > 0)
        {
            foreach (var road in parts[10].Split(';').Select(text => text.Split(',')))
            {
                game.Enqueue(
                    new Command
                    {
                        Tick = int.Parse(parts[11], CultureInfo.InvariantCulture),
                        Player = 0,
                        Kind = CommandKind.BuildRoad,
                        X = int.Parse(road[0], CultureInfo.InvariantCulture),
                        Y = int.Parse(road[1], CultureInfo.InvariantCulture),
                        Directions = [.. road[2].Select(c => c - '0')],
                    }
                );
            }
        }

        // The castle item's word +0x40 is 5 at the start of the original's game (the five settlers without a job); the engine's castle placement
        // writes it where the supply of settlers does, so the replay sets it.
        game.CastleStock.JoblessCount = 5;

        return game;
    }

    // The entries of the setting "stores=HEAD/STOCK/WAITING/SWITCHES;..." as their four fields.
    static List<string[]> Stores(string settings)
    {
        var text = settings
            .Split('#')
            .FirstOrDefault(setting => setting.StartsWith("stores=", StringComparison.Ordinal));

        return text is null
            ? []
            :
            [
                .. text["stores=".Length..]
                    .Split(';')
                    .Select(entry => entry.Split('/').Concat(["", "", "", ""]).Take(4).ToArray()),
            ];
    }

    // The scenario setting stores: a storehouse at the flag of the entry with its item, its flag's storage mark, and a keeper inside, as the
    // harness stands one (EmulateMapStart.standStore), then the stock (the entry plus one is the good's code) and the waiting settlers.
    static void StandStores(Game game, string settings)
    {
        foreach (var entry in Stores(settings))
        {
            var head = entry[0].Split(',').Select(int.Parse).ToArray();
            Huts.Place(game, head[0] - 1, head[1] - 1, BuildingType.Storehouse).Should().BeTrue();
            var building = game.Buildings.Single(candidate => candidate.X == head[0] - 1 && candidate.Y == head[1] - 1);
            var buildingSlot = Enumerable
                .Range(0, game.Buildings.Count)
                .Single(slot => game.Buildings[slot] == building);
            var item = game.Storages.Allocate(0);
            item.Anchor(buildingSlot, building.Flag);
            building.AtWork = true;
            building.FillLow = 0xff;
            building.FillHigh = 0xff;
            // The switches' first field is the flag's byte +0x42; without its bit 6 the flag is no storage's.
            game.Flags[building.Flag].IsStorage =
                entry[3].Length == 0 || (Convert.ToByte(entry[3].Split('.')[0], 16) & 0x40) != 0;
            var keeper = ((SettlerTable)game.Settlers).Add(
                new Settler(new CastleSettler(), 0, building.X, building.Y, 0, new BuiltCastle())
            );
            building.Worker = keeper;
            building.WorkerInside = true;
            foreach (var stock in entry[1].Split('+', StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = stock.Split('=').Select(int.Parse).ToArray();
                item.Add(TestCatalog.GoodOf(pair[0] + 1), pair[1]);
            }

            foreach (var group in entry[2].Split('+', StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = group.Split('=').Select(int.Parse).ToArray();
                for (var n = 0; n < pair[1]; n++)
                {
                    // The settler waits in the storage: it takes its turn in state 1 and enters the list; the count of settlers without a job is the
                    // item's own (the entry through the door counts it, 0x43cc5f).
                    ((SettlerTable)game.Settlers).Add(
                        new Settler(
                            JobOf(pair[0]),
                            0,
                            building.X,
                            building.Y,
                            0,
                            new WaitsInCastle { Storage = item.Slot }
                        )
                    );
                    if (pair[0] == 21)
                    {
                        item.JoblessCount++;
                    }
                }
            }
        }
    }

    // The original's flag table numbers the castle's flag first and then the flags of the command in its order, those the stores add last; the
    // engine's numbering follows its own placement. The flags in the original's order, as their nodes.
    static List<(int X, int Y)> FlagOrder(string[] parts, string settings)
    {
        var castle = Points(parts[4]).Single();
        var order = new List<(int X, int Y)> { (castle[0] + 1, castle[1] + 1) };
        order.AddRange(Points(parts[5]).Select(flag => (flag[0], flag[1])));
        if (parts[0] == "remove")
        {
            // The game of the verb remove numbers its flags one higher: its flag table has a dummy first.
            order.Insert(0, (-1, -1));
        }
        foreach (var entry in Stores(settings))
        {
            var head = entry[0].Split(',').Select(int.Parse).ToArray();
            if (!order.Contains((head[0], head[1])))
            {
                order.Add((head[0], head[1]));
            }
        }

        return order;
    }

    // The settler's 16 bytes as the recording has them. A settler sent to a building, to the end of a road, or to a storage's flag names the
    // flag's slot of the original's order (FlagOrder).
    static string Bytes(Game game, Settler settler, int width, List<(int X, int Y)> order)
    {
        var flag = settler.Activity switch
        {
            Leaving { Errand: ToFlag toFlag } => toFlag.Flag,
            Leaving { Errand: ToRoad road } => road.At,
            Leaving { Errand: ToStorage { Target: { } target } } => target,
            Walks { Errand: ToStorage { Target: { } picked } } => picked,
            Leaving { Errand: ToBuilding building } => building.At,
            WaitsOutStep { Then: Walks { Errand: ToBuilding building } } => building.At,
            _ => -1,
        };
        if (flag < 0)
        {
            return WorkerBytes.BuilderHex(settler, width);
        }

        var bytes = Convert.FromHexString(WorkerBytes.Hex(settler, width));
        var slot = order.IndexOf((game.Flags[flag].X, game.Flags[flag].Y));
        bytes[12] = (byte)slot;
        bytes[13] = (byte)(slot >> 8);

        return Convert.ToHexString(bytes);
    }

    // The jobs whose list the scenarios compare: the carrier, the keeper, whose word is the count of the settlers sent out, the woodcutter, the
    // forester, the boat builder, and a settler without a job. The castle's own settlers of other jobs list in the recording as well.
    static readonly int[] ComparedJobs = [0, KeeperCode, 5, 8, 17, 21];

    const int KeeperCode = 4;

    // The recording's description of an item with the jobs that ComparedJobs leaves out dropped.
    static string Compared(string description)
    {
        var parts = description.Split('.');
        var jobs = parts[2].Split(',').Where(code => code != "-" && ComparedJobs.Contains(int.Parse(code))).ToList();
        parts[2] = jobs.Count == 0 ? "-" : string.Join(',', jobs);

        return string.Join('.', parts);
    }

    // <+0x40>.<+0x4a>.<jobs>.<hatchets>.<swords>.<shields> of an item as the recording writes them, for the compared jobs. A scenario recorded
    // with the first four fields only is compared on those (Truncated).
    static string Describe(StorageItem item)
    {
        var jobs = ComparedJobs
            .Where(code => code == KeeperCode ? item.LeavingCount != 0 : item.Waiting(JobOf(code)) is not null)
            .Select(code => code.ToString(CultureInfo.InvariantCulture));
        var listed = string.Join(',', jobs);

        return $"{item.JoblessCount:x}.{item.LeavingCount:x}.{(listed.Length == 0 ? "-" : listed)}.{item.Count(TestCatalog.GoodOf(HatchetCode)):x}.{item.Count(Good.Sword):x}.{item.Count(Good.Shield):x}";
    }

    // The engine's description cut to the fields the recorded one holds.
    static string Truncated(string description, string recorded) =>
        string.Join('.', description.Split('.').Take(recorded.Count(c => c == '.') + 1));

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheEngineSendsTheSettlersTheRecordingSends(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var settings = scenario.Command.Split('#', 2);
        var parts = settings[0].Split(':');
        if (parts[0] == "home")
        {
            Home(scenario, parts, settings.Length > 1 ? "#" + settings[1] : "");

            return;
        }

        var game = Start(
            parts,
            settings.Length > 1 ? "#" + settings[1] : "",
            started =>
            {
                StandStores(started, settings.Length > 1 ? "#" + settings[1] : "");
                if (parts[0] == "worker")
                {
                    var hut = parts[7].Split(',').Select(int.Parse).ToArray();
                    Huts.Place(started, hut[0] - 1, hut[1] - 1, TypeOf(hut[2]))
                        .Should()
                        .BeTrue(because: "the fixture's hut has its site");
                }
            },
            out var map
        );
        var passes = int.Parse(parts[parts[0] == "worker" ? 8 : 9], CultureInfo.InvariantCulture);
        var firstCompared = FirstListedPass;
        var timed = settings.Length > 1 ? "#" + settings[1] : "";
        if (parts[0] == "remove")
        {
            // remove:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS: the clicks [N=]kind@x,y[,A] run before the pass AT, or N where given:
            // g sends a geologist to the flag at the node, u presses the storage panel's button A, f takes the building down. The recording's
            // lines of the storages settle after the pass 60.
            foreach (var text in parts[10].Split(';'))
            {
                var at = text.Contains('=') ? text.Split('=')[0] : parts[8];
                var click = text.Split('=')[^1].Split('@');
                if (click[0] == "u")
                {
                    timed += $"#switch={at}@{click[1]}";
                }
                else if (click[0] == "f")
                {
                    timed += $"#down={at}@{click[1]}";
                }
                else
                {
                    var node = click[1].Split(',').Select(int.Parse).ToArray();
                    game.Enqueue(
                        new Command
                        {
                            Tick = int.Parse(at, CultureInfo.InvariantCulture),
                            Player = 0,
                            Kind = CommandKind.SendGeologist,
                            X = node[0],
                            Y = node[1],
                        }
                    );
                }
            }

            firstCompared = 60;
        }

        var order = FlagOrder(parts, settings.Length > 1 ? "#" + settings[1] : "");
        var items = new Dictionary<string, string>();
        for (var pass = 0; pass < passes; pass++)
        {
            EmptyCastleLists(game, parts, pass);
            TakeDown(game, timed, pass);
            StorageSwitchRecordingTests.PressRecorded(game, timed, pass);
            game.Tick();
            foreach (var (_, fields) in scenario.Lines.Where(line => line.Pass == pass))
            {
                foreach (var (key, value) in fields.Where(field => field.Key != "pass"))
                {
                    if (key[0] == 'i')
                    {
                        items[key] = value;
                    }
                    else
                    {
                        Bytes(
                                game,
                                game.Settlers[int.Parse(key[1..], CultureInfo.InvariantCulture)],
                                map.Size.Width,
                                order
                            )
                            .Should()
                            .Be(value, because: $"{name}: the settler {key} after pass {pass}");
                    }
                }
            }

            if (pass < firstCompared)
            {
                continue;
            }

            foreach (var (key, value) in items)
            {
                Truncated(Describe(game.Storages[int.Parse(key[1..], CultureInfo.InvariantCulture)]), value)
                    .Should()
                    .Be(Compared(value), because: $"{name}: the storage {key} after pass {pass}");
            }
        }
    }

    // The sets lw@PASS,JOB,0 of a worker command (the field after PUTS, ';' apart) write 0 into the castle's list word of the job before the pass: the castle
    // holds no waiting settler of the job. The engine's castle is the storage of slot 0.
    static void EmptyCastleLists(Game game, string[] parts, int pass)
    {
        if (parts[0] != "worker" || parts.Length <= 13)
        {
            return;
        }

        foreach (var set in parts[13].Split(';').Where(text => text.StartsWith("lw@", StringComparison.Ordinal)))
        {
            var word = set[3..].Split(',').Select(int.Parse).ToArray();
            if (word[0] == pass)
            {
                game.Storages[0].ClearWaiting(JobOf(word[1]));
            }
        }
    }

    // The building at a node of the setting down=PASS@X,Y;... taken down before the pass. A storehouse is taken down as the engine takes it down; the
    // engine takes no castle down, so a castle's flag loses its storage mark, which is what the take-down of 0x4617fd leaves the searches of a player
    // with no other storage (docs/rules/storehouse.md, "The take-down"). Where no storage stands any more the recording's list words are not compared:
    // the original leaves the freed castle item's word in its line.
    static void TakeDown(Game game, string settings, int pass)
    {
        var setting = settings
            .Split('#')
            .FirstOrDefault(candidate => candidate.StartsWith("down=", StringComparison.Ordinal));
        foreach (var entry in setting is null ? [] : setting["down=".Length..].Split(';'))
        {
            var when = entry.Split('@');
            if (int.Parse(when[0], CultureInfo.InvariantCulture) != pass)
            {
                continue;
            }

            var node = when[1].Split(',').Select(int.Parse).ToArray();
            var building = game.Buildings.Single(candidate => candidate.X == node[0] && candidate.Y == node[1]);
            if (building.Type == BuildingType.Castle)
            {
                game.Flags[building.Flag].IsStorage = false;
            }
            else
            {
                game.Enqueue(
                    new Command
                    {
                        Tick = pass,
                        Player = 0,
                        Kind = CommandKind.RemoveBuilding,
                        X = node[0],
                        Y = node[1],
                    }
                );
            }
        }
    }

    // home:N:SEED:L:cx,cy:FLAGS:ROADS:SLOT[@x,y]:AT:PASSES: the settler of the slot is sent home as a take-down sends it.
    static void Home(Scenario scenario, string[] parts, string settings)
    {
        var game = Start(parts, settings, started => StandStores(started, settings), out var map);
        var who = parts[7].Split('@');
        var slot = int.Parse(who[0], CultureInfo.InvariantCulture);
        var at = int.Parse(parts[8], CultureInfo.InvariantCulture);
        var passes = int.Parse(parts[9], CultureInfo.InvariantCulture);
        var order = FlagOrder(parts, settings);
        string? settler = null;
        string? waiting = null;
        string? switches = null;
        for (var pass = 0; pass < passes; pass++)
        {
            if (pass == at)
            {
                var sent = game.Settlers[slot];
                if (who.Length > 1)
                {
                    var node = who[1].Split(',').Select(int.Parse).ToArray();
                    sent.X = node[0];
                    sent.Y = node[1];
                }

                sent.Activity = new ClaimsHomeNode();
            }

            TakeDown(game, settings, pass);
            StorageSwitchRecordingTests.PressRecorded(game, settings, pass);
            game.Tick();
            foreach (var (_, fields) in scenario.Lines.Where(line => line.Pass == pass))
            {
                settler = fields.GetValueOrDefault("s") ?? settler;
                waiting = fields.GetValueOrDefault("w") ?? waiting;
                switches = fields.GetValueOrDefault("item1") ?? switches;
            }

            if (switches is not null)
            {
                // The pressed storehouse is the storage of slot 1.
                StorageSwitchRecordingTests
                    .SwitchByte(game.Storages[1])
                    .Should()
                    .Be(switches, because: $"{scenario.Name}: the storehouse's switches after pass {pass}");
            }

            Bytes(game, game.Settlers[slot], map.Size.Width, order)
                .Should()
                .Be(settler, because: $"{scenario.Name}: the settler after pass {pass}");
            var job = game.Settlers[slot].Job;
            var standing = game
                .Storages.All.Where(item => item.FlagSlot >= 0 && game.Flags[item.FlagSlot].IsStorage)
                .ToList();
            if (standing.Count == 0)
            {
                continue;
            }

            var words = string.Join(
                ',',
                standing.Select(item => item.Waiting(job) ?? 0).Select(listed => $"{listed & 0xff:X2}{listed >> 8:X2}")
            );
            words.Should().Be(waiting, because: $"{scenario.Name}: the lists after pass {pass}");
        }
    }
}
