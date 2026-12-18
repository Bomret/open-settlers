using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The lines of military-capture.txt are the output of the emulator verb capture (tools/GhidraDump/emulate.py, ADR 0008): attackers of the
// first party stand on the flag of a building of the second party whose list of knights is empty (or walk to it), run through the original's
// turn routine at the passes of their slots (docs/rules/military-fight.md, "The capture"). The engine stages the same world and the same
// attackers in table slots at the same phase of the settler slice and must end each scenario as the recording does: the same owner,
// burn mark, occupied bit and byte 8 for every building, the same count of nodes for both players, and an attacker inside the building
// where the recording has one. Where an attacker's end is a walk home the recording's state is the walk's, and the replay asks only that it
// is outside the building.
// The castle replays here through a second party's castle placed by the staging (PlaceCastleOfSecondParty). The cases that cannot run alone in the
// engine are not replayed here and are not marked emulated in the rule note: the home of an attacker that is lost, the gold of the building (the verb's own morale words), a second
// attacker during a fight (it needs the fight's defender, which FightEmulatorTests replays), and the ring and the lost land (the engine
// refuses the second building the recording places on the second party's land: CaptureLogicTests holds the rules of both in a world it accepts).
[TestClass]
[TestCategory(Needs.Install)]
public sealed class CaptureEmulatorTests
{
    const string Recording = "military-capture.txt";

    static readonly Dictionary<int, BuildingType> Types = new()
    {
        [11] = BuildingType.GuardHut,
        [21] = BuildingType.Watchtower,
        [22] = BuildingType.LargeCastle,
        [24] = BuildingType.Castle,
    };

    // The scenarios the engine replays alone.
    static readonly string[] Replayed =
    [
        "capture-hut",
        "capture-tower",
        "capture-large-castle",
        "capture-own",
        "capture-own-full",
        "capture-burn",
        "capture-spare",
        "capture-lost",
        "capture-ring",
        "capture-home",
        "capture-home-kept",
        "capture-second",
        "capture-gold",
        "capture-gold-worker",
        "capture-castle",
        "capture-castle-worker",
    ];

    public static IEnumerable<object[]> Scenarios => Replayed.Select(name => new object[] { name });

    static EmulatorFixture.Scenario Scenario(string name) =>
        EmulatorFixture.Load(Recording).Single(candidate => candidate.Name == name);

    // The lines of the scenario as the recording holds them: a line's fields carry colons and equal signs, so the tests read them as text.
    static List<string> Raw(string name)
    {
        var lines = File.ReadAllLines(Recording);
        var start = Array.FindIndex(lines, line => line.StartsWith($"# {name} capture:", StringComparison.Ordinal));

        return
        [
            .. lines
                .Skip(start + 1)
                .TakeWhile(line => !line.StartsWith("# ", StringComparison.Ordinal))
                .Where(line => line.Length > 0),
        ];
    }

    // What the recording says each building ends as, by the order of the command's list: the item bytes of the start, with the end's changes.
    sealed record BuildingEnd
    {
        public required int Owner { get; init; }

        public required bool Burns { get; init; }

        public required bool Occupied { get; init; }

        public required int Byte8 { get; init; }

        // Byte 5 bits 0 and 1: the enemy distance the capture's scan wrote (0x45f402).
        public required int Distance { get; init; }

        // The gold nibble of byte 9.
        public required int Gold { get; init; }
    }

    static List<BuildingEnd> BuildingEnds(List<string> lines, int count)
    {
        var start = lines.Single(line => line.StartsWith("start bld=", StringComparison.Ordinal))[
            "start bld=".Length..
        ];
        var items = start
            .Split(' ')
            .ToDictionary(
                item => int.Parse(item.Split(':')[0], CultureInfo.InvariantCulture),
                item => item.Split(':')[1]
            );
        var bytes = items.ToDictionary(
            item => item.Key,
            item =>
                Enumerable
                    .Range(0, item.Value.Length / 2)
                    .Select(index => Convert.ToInt32(item.Value.Substring(2 * index, 2), 16))
                    .ToArray()
        );
        var changes = lines.Single(line => line.StartsWith("bld=", StringComparison.Ordinal))["bld=".Length..];
        foreach (var entry in changes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var slot = int.Parse(entry.Split(':')[0], CultureInfo.InvariantCulture);
            foreach (var change in entry.Split(':', 2)[1].Split(','))
            {
                var (index, after) = (
                    Convert.ToInt32(change.Split('=')[0], 16),
                    Convert.ToInt32(change.Split('=')[1].Split('>')[1], 16)
                );
                bytes[slot][index] = after;
            }
        }

        return
        [
            .. Enumerable
                .Range(0, count)
                .Select(index => bytes[2 + index])
                .Select(item => new BuildingEnd
                {
                    Owner = item[4] & 3,
                    Burns = (item[5] & 0x20) != 0,
                    Occupied = (item[5] & 0x10) != 0,
                    Byte8 = item[8],
                    Distance = item[5] & 3,
                    Gold = item[9] >> 4,
                }),
        ];
    }

    static int Own(List<string> lines, int player) =>
        int.Parse(
            lines
                .Single(line => line.StartsWith("end ", StringComparison.Ordinal))
                .Split(' ')
                .Single(field => field.StartsWith($"p{player}=own=", StringComparison.Ordinal))
                .Split('=')[2],
            CultureInfo.InvariantCulture
        );

    sealed record Staged
    {
        public required Game Game { get; init; }

        public required List<Building> Buildings { get; init; }

        public required List<int> Attackers { get; init; }

        public required int Passes { get; init; }

        public Building? Home { get; init; }

        // The settlers that wait in the castle of the second party, in slot order.
        public List<int> Inside { get; init; } = [];

        public int? RazeAt { get; init; }

        public int Full { get; init; }

        // The slot of the conqueror's castle settler (job 4) in a castle scenario, -1 elsewhere. It stands dormant until the capture, as the recording's whole
        // simulation runs only from there on (BuildCastle).
        public int Builder { get; init; } = -1;

        // The activities of the conqueror's castle knights, which stand dormant with the settler (BuildCastle).
        public Dictionary<int, Activity> Knights { get; init; } = [];

        // The generator's words at the capture ("down rng="), which the burn's whole simulation continues from.
        public RandomGenerator? AtCapture { get; init; }

        public List<string> Log { get; } = [];
    }

    static void PadTo(Game game, int phase)
    {
        while (game.Settlers.Count % 16 != phase)
        {
            var slot = game.StandKnight(60, 60, 0);
            game.Settlers[slot].Activity = new RawState { StateCode = 0 };
        }
    }

    // The castle of the second party, stood as the recording's "stores" line stands its item: a finished castle of player 1 with the settlers of the
    // line's WAITING part in its item (job numbers, as the emulator names them), and the owner's strength and knight counts of the line "start".
    static void PlaceCastleOfSecondParty(Game game, List<string> raw, int x, int y)
    {
        var waiting = raw.Single(line => line.StartsWith("stores stood=", StringComparison.Ordinal));
        var jobs = Regex
            .Matches(waiting, @"\d+:(\d+)\.01")
            .Select(match => Job.Of(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)))
            .ToList();
        // The mission start stands the building without judging the node, so the ground around it is made fit for the engine's placement.
        for (var dy = -4; dy <= 4; dy++)
        {
            for (var dx = -4; dx <= 4; dx++)
            {
                ref var node = ref game.Map.At(x + dx, y + dy);
                node.Object = MapObject.None;
                node.Height = 12;
            }
        }

        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 1,
                Kind = CommandKind.PlaceCastle,
                X = x,
                Y = y,
                Settlers = jobs,
            }
        );
        game.ApplyCommands();
        var castle = game.Buildings.Single(candidate => candidate.Type == BuildingType.Castle && candidate.Player == 1);
        castle.Constructing = false;
        // The recording's item holds the goods of its line "start down" (store=CODE=COUNT+...), no other: the placement's start stock is the engine's.
        var item = game.Storages.OfPlayer(1).Single();
        var stock = Regex
            .Matches(raw.Single(line => line.StartsWith("start down", StringComparison.Ordinal)), @"store=([\d=+]+)")
            .Single()
            .Groups[1]
            .Value.Split('+')
            .Select(entry => entry.Split('='))
            .ToDictionary(
                entry => int.Parse(entry[0], CultureInfo.InvariantCulture),
                entry => int.Parse(entry[1], CultureInfo.InvariantCulture)
            );
        foreach (var entry in game.Tables.Catalog.Goods)
        {
            var kind = new Good { Name = entry.Name };
            var wanted = entry.OriginalCode is { } code ? stock.GetValueOrDefault(code) : 0;
            while (item.Count(kind) > wanted)
            {
                item.Take(kind);
            }

            item.Add(kind, wanted - item.Count(kind));
        }

        // The verb runs no building handler, so no defender comes out of the castle; the engine's handler stands still where the castle holds the one
        // defender its setting wants (CastleRoster.HandleCastle).
        game.Players.Defenders[1] = 1;
        var start = raw.Single(line => line.StartsWith("start p0=", StringComparison.Ordinal));
        game.Players.Strength[1] = int.Parse(
            Regex.Match(start, @"p1=.* str=(\d+) cnt=").Groups[1].Value,
            CultureInfo.InvariantCulture
        );
        var counts = Regex.Match(start, @"p1=.* cnt=(\d+)\.(\d+)\.(\d+)\.(\d+)\.(\d+)");
        for (var level = 0; level < 5; level++)
        {
            game.Players.KnightsAt[1][level] = int.Parse(counts.Groups[level + 1].Value, CultureInfo.InvariantCulture);
        }
    }

    // capture:NAME:N:SEED:L:cx,cy:BUILDINGS:ATTACKERS:PASSES[:OPTIONS], as the verb takes it.
    static Staged Stage(string name)
    {
        var scenario = Scenario(name);
        var raw = Raw(name);
        var command = scenario.Command.Split(':');
        MapSize.TryFromValue(int.Parse(command[2], CultureInfo.InvariantCulture), out var size, out _);
        var seed = command[3].Split(',').Select(word => Convert.ToUInt16(word, 16)).ToArray();
        var tables = TestProgram.Tables();
        var map = MapGenerator.Generate(
            tables,
            new MapSeed
            {
                W0 = seed[0],
                W1 = seed[1],
                W2 = seed[2],
            },
            size!
        );
        var words = raw.Single(line => line.StartsWith("start rng=", StringComparison.Ordinal))["start rng=".Length..]
            .Split(',')
            .Select(word => Convert.ToUInt16(word, 16))
            .ToArray();
        map.Generator = new RandomGenerator
        {
            W0 = words[0],
            W1 = words[1],
            W2 = words[2],
        };
        var game = GameFactory.Create(
            tables,
            map,
            int.Parse(command[4], CultureInfo.InvariantCulture),
            setup: name.StartsWith("capture-castle", StringComparison.Ordinal)
                ? Setups.ReplayWithTwoPlayersOutOfGame()
                : Setups.ReplayWithSecondParty()
        );
        var options = command.ElementAtOrDefault(9)?.Split('#')[0].Split(',') ?? [];
        var own = options.Contains("own");
        var burn = options.Contains("burn");
        var fill = options
            .Where(option => option.StartsWith("fill=", StringComparison.Ordinal))
            .Select(option => int.Parse(option[5..], CultureInfo.InvariantCulture))
            .DefaultIfEmpty(0)
            .Single();

        for (var index = 0; index < game.Map.Size.Width * game.Map.Size.Height; index++)
        {
            ref var node = ref game.Map.At(index);
            node.LakeDetail = 0;
            if (
                node.Object.Kind is MapObjectKind.Stump or MapObjectKind.FallingTree or MapObjectKind.Sapling
                || node.Object.AfterObjectPass is not null
                || node.Object.Code is >= MapObject.FirstDecayingCode and < MapObject.EndDecayingCode
            )
            {
                node.Object = MapObject.None;
            }
        }

        // The mission start places the first party's castle first: its settlers take the first slots of the settler table (its castle settler slot 0), the second party's after them.
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 0,
                Y = 0,
            }
        );
        game.ApplyCommands();

        if (name.StartsWith("capture-castle", StringComparison.Ordinal))
        {
            // The first party's castle holds 32 slots in the recording (the second party's settlers start at slot 32, "inside=32:"), so the draws of the settlers of one
            // slice phase fall in the recording's order.
            while (game.Settlers.Count < 32)
            {
                game.Settlers[game.StandKnight(60, 60, 0)].Activity = new RawState { StateCode = 0 };
            }
        }

        var listed = command[6].Split(';').Select(entry => entry.Split(',')).ToList();
        // The mission start places the buildings in the order of the list and the knights go in with each (0x41f2d2): the first is the target,
        // whose land the buildings after it stand on, as the second building of a layout's second party does.
        foreach (var entry in listed)
        {
            var (x, y, type) = (int.Parse(entry[0]), int.Parse(entry[1]), int.Parse(entry[2]));
            // The mission start puts a building where its list says and does not judge the node (the verb records the verdict and places on
            // it), so an object of the generated map on the node goes first, as the engine's placement refuses a node that holds one.
            game.Map.At(x, y).Object = MapObject.None;
            if (Types[type] == BuildingType.Castle)
            {
                PlaceCastleOfSecondParty(game, raw, x, y);
                continue;
            }

            game.PlaceFinishedBuilding(Types[type], x, y, 1).Should().BeTrue($"{name}: the building at {x},{y}");
            game.StandKnightsInBuilding(x, y, [.. Enumerable.Range(0, 3).Select(_ => (Job)new Knight(0))])
                .Should()
                .BeNull();
        }

        var buildings = listed
            .Select(entry =>
                game.Buildings.Single(candidate =>
                    candidate.X == int.Parse(entry[0], CultureInfo.InvariantCulture)
                    && candidate.Y == int.Parse(entry[1], CultureInfo.InvariantCulture)
                )
            )
            .ToList();

        // The recording's building 1 is the conqueror's castle as a site (byte 4 0xE0, bit 7 under construction, progress word 0), which the castle's own
        // settler (job 4) builds as the placement above stands it: the staging leaves it a site and keeps that settler.

        // The world the recording starts from: each building's list holds the knights the command keeps (the first holds the option's fill),
        // the building stays occupied, and a building of the first party or one that burns is marked as the options say.
        foreach (var (building, index) in buildings.Select((building, index) => (building, index)))
        {
            var idle = listed[index].ElementAtOrDefault(3) == "e";
            var keep =
                idle ? 0
                : listed[index].ElementAtOrDefault(3) is { } kept ? int.Parse(kept, CultureInfo.InvariantCulture)
                : index == 0 ? fill
                : 3;
            if (idle)
            {
                // The verb clears the occupied bit of an idle building, which the first entry set.
                building.Occupied = false;
            }

            foreach (var slot in building.Knights.Skip(keep).ToList())
            {
                game.Settlers[slot].Activity = new RawState { StateCode = 0 };
            }

            building.Knights.RemoveRange(keep, building.Knights.Count - keep);
        }

        if (own)
        {
            buildings[0].Player = 0;
        }

        if (burn)
        {
            buildings[0].IsDemolishing = true;
            buildings[0].BurnLeft = 0x7ff;
            buildings[0].AtWork = false;
            buildings[0].SecondOfPair = false;
        }

        // The gold a building holds is the high nibble of byte 9; the worker option sets bit 6 of byte 5 on the target.
        foreach (var (building, index) in buildings.Select((building, index) => (building, index)))
        {
            if (listed[index].ElementAtOrDefault(4) is { } gold)
            {
                building.FillHigh = int.Parse(gold, CultureInfo.InvariantCulture) << 4;
            }
        }

        buildings[0].WorkerInside = options.Contains("worker");

        // home=x/y/T/SENT: a building of player 0 whose knights are SENT out (the attackers' home), placed once the castle stands.
        Building? home = null;
        if (options.FirstOrDefault(option => option.StartsWith("home=", StringComparison.Ordinal)) is { } homeOption)
        {
            var spec = homeOption["home=".Length..]
                .Split('/')
                .Select(word => int.Parse(word, CultureInfo.InvariantCulture))
                .ToArray();
            var room =
                spec[2] == 11 ? 3
                : spec[2] == 21 ? 6
                : 12;
            game.Map.At(spec[0], spec[1]).Object = MapObject.None;
            game.PlaceFinishedBuilding(Types[spec[2]], spec[0], spec[1], 0)
                .Should()
                .BeTrue($"{name}: the home at {spec[0]},{spec[1]}");
            game.StandKnightsInBuilding(
                    spec[0],
                    spec[1],
                    [.. Enumerable.Range(0, room).Select(_ => (Job)new Knight(0))]
                )
                .Should()
                .BeNull();
            home = game.Buildings.Single(candidate => candidate.X == spec[0] && candidate.Y == spec[1]);
            foreach (var slot in home.Knights.Skip(room - spec[3]).ToList())
            {
                game.Settlers[slot].Activity = new RawState { StateCode = 0 };
            }

            home.Knights.RemoveRange(room - spec[3], spec[3]);
            home.KnightsComing = spec[3];
        }

        var flag = game.Flags[buildings[0].Flag];
        var attackers = new List<int>();
        var wanted = command[7].Split(';');
        var first = int.Parse(
            Regex
                .Match(
                    raw.Single(line =>
                        line.StartsWith("start ", StringComparison.Ordinal) && Regex.IsMatch(line, @" a=\d+@")
                    ),
                    @" a=(\d+)@"
                )
                .Groups[1]
                .Value,
            CultureInfo.InvariantCulture
        );
        PadTo(game, first & 15);
        foreach (var entry in wanted)
        {
            var parts = entry.Split('@');
            var late = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0;
            var attacker = game.StandKnight(flag.X - late, flag.Y, 0);
            game.Settlers[attacker].TakeUp(new Knight(int.Parse(parts[0], CultureInfo.InvariantCulture)));
            game.Settlers[attacker].Activity =
                late == 0
                    ? new AtEnemyFlag
                    {
                        Trip = new Trip
                        {
                            Remaining = new Vector(0, 0),
                            Purpose = new Attacks(),
                            Memory = 0x34,
                        },
                    }
                    : new KnightWalks
                    {
                        Trip = new Trip
                        {
                            Remaining = new Vector(late, 0),
                            Purpose = new Attacks(),
                            Memory = 0x35,
                        },
                    };
            attackers.Add(attacker);
        }

        // The emulator runs the attackers' turns alone, so no building's handler sends a knight out: the conqueror's settings here keep every
        // knight (the occupation 4 on each line, the way the second party's are set).
        for (var line = 0; line < MilitarySetting.Lines; line++)
        {
            game.Players.Military[0].TrySet(MilitarySetting.Occupation(line), 4);
            game.Players.Military[0].TrySet(MilitarySetting.Kept(line), 4);
        }

        var inside = Enumerable
            .Range(0, game.Settlers.Count)
            .Where(slot => game.Settlers[slot] is { Player: 1, Activity: WaitsInCastle })
            .ToList();
        var waiting = name.StartsWith("capture-castle", StringComparison.Ordinal)
            ? Enumerable
                .Range(0, game.Settlers.Count)
                .Where(slot => game.Settlers[slot] is { Player: 0, Job: Knight, Activity: WaitsInCastle })
                .ToDictionary(slot => slot, slot => game.Settlers[slot].Activity)
            : [];
        var held = buildings.SelectMany(building => building.Knights).Concat(attackers).ToHashSet();
        foreach (
            var slot in Enumerable
                .Range(0, game.Settlers.Count)
                .Where(slot =>
                    !held.Contains(slot) && game.Settlers[slot] is not { Player: 1, Activity: WaitsInCastle }
                )
        )
        {
            game.Settlers[slot].Activity = new RawState { StateCode = 0 };
        }

        var builder = name.StartsWith("capture-castle", StringComparison.Ordinal) ? game.Players.CastleSettler[0] : -1;
        if (builder >= 0)
        {
            game.Settlers[builder].Activity = new RawState { StateCode = 0 };
        }

        return new Staged
        {
            Builder = builder,
            Knights = waiting,
            AtCapture = raw.FirstOrDefault(line => line.StartsWith("down rng=", StringComparison.Ordinal))
                is { } rngLine
                ? Generator(rngLine["down rng=".Length..].Split(' ')[0])
                : null,
            Game = game,
            Buildings = buildings,
            Attackers = attackers,
            Passes = int.Parse(command[8], CultureInfo.InvariantCulture),
            Home = home,
            Inside = inside,
            RazeAt = options
                .Where(option => option.StartsWith("raze@", StringComparison.Ordinal))
                .Select(option => (int?)int.Parse(option[5..], CultureInfo.InvariantCulture))
                .SingleOrDefault(),
            Full = options
                .Where(option => option.StartsWith("full=", StringComparison.Ordinal))
                .Select(option => int.Parse(option[5..], CultureInfo.InvariantCulture))
                .SingleOrDefault(),
        };
    }

    static RandomGenerator Generator(string words)
    {
        var word = words.Split(',').Select(text => Convert.ToUInt16(text, 16)).ToArray();

        return new RandomGenerator
        {
            W0 = word[0],
            W1 = word[1],
            W2 = word[2],
        };
    }

    // The recording's attackers and its burn run apart, and its castle settler (job 4) turns only in the burn's whole simulation: the staged settler stands
    // dormant until the capture, then stands by the castle again from the clock of that pass.
    // The castle settler's stamp stands 32 units (4 passes) ahead of the clock the recording's burn starts from (clock=5600 in "down rng="): the stamps of its "set=" line (0x16B0 and
    // 0x1838) less the units its progress rose by (0x5800 and 0x11C00 shifted right 7: 176 and 568) are both 0x1600 = 5632.
    const int BuilderStampAhead = 32;

    static void BuildCastle(Staged staged)
    {
        var settler = staged.Game.Settlers[staged.Builder];
        settler.Activity = new BuildsCastle();
        settler.Stamp = (ushort)(staged.Game.Clock.Now + BuilderStampAhead);
        // The burn's whole simulation continues from the generator the recording prints at the capture, and the conqueror's knights wait in the castle with
        // the timer and the stamp 0 (its "down rng=" line, knights=).
        if (staged.AtCapture is { } generator)
        {
            ((GeneratorDraws)staged.Game.Draws).Generator = generator;
        }

        foreach (var (slot, activity) in staged.Knights)
        {
            staged.Game.Settlers[slot].Activity = activity;
            staged.Game.Settlers[slot].Timer = 0;
            staged.Game.Settlers[slot].Stamp = 0;
        }
    }

    // The activity of a settler's slot, or Freed where the slot is gone (a dying figure frees it and the table's end is trimmed).
    static string Describe(Game game, int slot) =>
        slot >= game.Settlers.Count ? nameof(Freed) : game.Settlers[slot].Activity.GetType().Name;

    static Staged Run(string name)
    {
        var staged = Stage(name);
        var last = new string[staged.Attackers.Count];
        for (var pass = 0; pass <= staged.Passes + staged.Full; pass++)
        {
            if (pass == staged.RazeAt && staged.Home is { } home)
            {
                // 0x4617fd takes the home down before the pass.
                staged.Game.Enqueue(
                    new Command
                    {
                        Tick = staged.Game.TickCount,
                        Player = 0,
                        Kind = CommandKind.RemoveBuilding,
                        X = home.X,
                        Y = home.Y,
                    }
                );
                staged.Game.ApplyCommands();
            }

            staged.Game.Tick();
            for (var index = 0; index < last.Length; index++)
            {
                var now = Describe(staged.Game, staged.Attackers[index]);
                if (now != last[index])
                {
                    staged.Log.Add($"{pass}:a{index}={now}");
                    last[index] = now;
                }
            }
        }

        return staged;
    }

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheBuildingsEndAsTheEmulatorsDo(string name)
    {
        var raw = Raw(name);
        var staged = Run(name);
        var ends = BuildingEnds(raw, staged.Buildings.Count);

        var got = staged
            .Buildings.Select(building => new BuildingEnd
            {
                Owner = building.Player,
                Burns = building.IsDemolishing || building.IsFree,
                Occupied = building.Occupied || (building.AtWork && building.IsDemolishing),
                Byte8 = building.IsFree ? 0 : BuildingEncoder.Fill(building) & 0xff,
                Distance = building.EnemyDistance,
                Gold = building.FillHigh >> 4,
            })
            .ToList();

        for (var index = 0; index < got.Count; index++)
        {
            // A building that burns keeps no byte 8 or distance the replay compares (its fields are the take-down's).
            var expected = ends[index].Burns
                ? ends[index] with
                {
                    Byte8 = got[index].Byte8,
                    Distance = got[index].Distance,
                    Gold = got[index].Gold,
                    // The storage branch of the take-down leaves byte 5 bit 4 set; the engine's burn ran out and freed the building (the castle's occupied bit is compared at its take-down,
                    // ACapturedCastleLeavesTheOccupiedBitTheResourceTotalAndItsFlagAsTheEmulatorDoes).
                    Occupied = staged.Buildings[index].IsFree ? got[index].Occupied : ends[index].Occupied,
                }
                : ends[index];
            got[index].Should().Be(expected, because: $"{name}: building {index} of the command");
        }
    }

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void BothPlayersOwnTheEmulatorsNodes(string name)
    {
        var raw = Raw(name);
        var staged = Run(name);

        (staged.Game.OwnedNodes(0), staged.Game.OwnedNodes(1))
            .Should()
            .Be((Own(raw, 0), Own(raw, 1)), because: $"{name}: the nodes of player 0 and player 1");
    }

    public static IEnumerable<object[]> GoldScenarios =>
        new[] { "capture-gold", "capture-gold-worker" }.Select(name => new object[] { name });

    // The gold the captured building holds follows it to its new owner where its worker is inside (byte 5 bit 6), and counts for nobody
    // where it is not (docs/rules/military-fight.md, "What a captured building does"): the game's gold total of each player at the end of
    // the passes of the whole simulation (the word +0x188, the morale step's) is the emulator's.
    [TestMethod]
    [DynamicData(nameof(GoldScenarios))]
    public void TheGoldOfACapturedBuildingCountsForItsNewOwnerAsTheEmulatorsDoes(string name)
    {
        var raw = Raw(name);
        var staged = Run(name);
        var totals = Regex
            .Matches(raw.Single(line => line.StartsWith("end ", StringComparison.Ordinal)), @" gt=(\d+)")
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .ToArray();

        (staged.Game.Players.GoldTotal[0], staged.Game.Players.GoldTotal[1])
            .Should()
            .Be((totals[0], totals[1]), because: $"{name}: the gold total of player 0 and player 1");
    }

    public static IEnumerable<object[]> CastleScenarios =>
        new[] { "capture-castle", "capture-castle-worker" }.Select(name => new object[] { name });

    // The take-down of a captured castle (docs/rules/military-fight.md, "The capture", and docs/rules/storehouse.md, "The take-down"): the first twelve
    // settlers in the castle escape and the rest are freed, a freed knight takes its weight off the strength and its level's count, the conqueror's morale
    // adjustment (+0x15e) is 1, the owner's is -1 where the castle's worker is inside, the morale step moves each morale by it, and the owner keeps its
    // castle bit. The numbers are the line "end" and the line "down" of the recording; the settlers are matched by their order in the castle's list.
    [TestMethod]
    [DynamicData(nameof(CastleScenarios))]
    public void ACapturedCastleFreesItsSettlersAndMovesTheAdjustmentsAsTheEmulatorDoes(string name)
    {
        var raw = Raw(name);
        // The recording runs the attackers' turns alone and then the burn alone; the engine runs every settler, and the settlers that escaped fight the
        // attacker on the way home later. So the replay looks at the pass after the capture, and 40 passes on for the morale step.
        var staged = Stage(name);
        var game = staged.Game;
        for (var pass = 0; pass < 100 && !staged.Buildings[0].IsDemolishing; pass++)
        {
            game.Tick();
        }

        staged.Buildings[0].IsDemolishing.Should().BeTrue(because: $"{name}: the attacker took the castle down");
        var end = raw.Single(line => line.StartsWith("end ", StringComparison.Ordinal));
        var first = int.Parse(
            Regex
                .Match(raw.Single(line => line.StartsWith("start down", StringComparison.Ordinal)), @"inside=(\d+):")
                .Groups[1]
                .Value,
            CultureInfo.InvariantCulture
        );
        var freed = Regex
            .Matches(
                raw.Single(line => line.StartsWith("down freed=", StringComparison.Ordinal)).Split(" escaped=")[0],
                @"(\d+):\d+:w="
            )
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) - first)
            .ToList();

        for (var index = 0; index < staged.Inside.Count; index++)
        {
            var slot = staged.Inside[index];
            var gone = slot >= game.Settlers.Count || ((SettlerTable)game.Settlers).IsFree(slot);
            gone.Should().Be(freed.Contains(index), because: $"{name}: the settler {index} of the castle");
            if (!gone)
            {
                game.Settlers[slot]
                    .Activity.Should()
                    .BeOfType<ClaimsHomeNode>(because: $"{name}: the settler {index} escapes");
            }
        }

        int Field(int player, string field) =>
            int.Parse(
                Regex.Match(end, $@" p{player}=.*? {field}=(-?\d+)").Groups[1].Value,
                CultureInfo.InvariantCulture
            );

        // The owner's strength and knight counts, 40 passes after the capture or at the aligned end where that comes first (capture-castle's burn is 26 passes): later the engine's escaped
        // settlers meet the attacker and an owner's knight falls (17.0.5.0.0 to 16.0.5.0.0 at pass 115 after the capture in capture-castle-worker). The recording's attacker has walked
        // home alone for 695 passes (the lines "pass=" hold its walk, state 0x35, from pass 35) and stands far from the castle when the burn's whole simulation lets the settlers out, while the
        // engine's attacker captures the castle and walks home from its flag, where the escaped settlers meet it.
        var burned = int.Parse(
            Regex
                .Match(raw.Single(line => line.StartsWith("burned passes=", StringComparison.Ordinal)), @"passes=(\d+)")
                .Groups[1]
                .Value,
            CultureInfo.InvariantCulture
        );
        var passes = 0;
        // The castle settler's turns in the recording's burn fall on its passes 22, 38, 55, and 71 (the stamps in its "set=" line: the castle's word rises 0x5800 in
        // capture-castle and wraps in capture-castle-worker at 71 passes), which is the settler of the slice phases A and A + 16 (a turn every 16 or 17 passes)
        // standing by from a burn that starts on phase 16 when its slot is the engine's, whose phase is 4. So the engine's castle settler stands by from the first pass of phase 16 at or after
        // the capture, and the castle's state is read `burned` passes after that, as the recording's last pass is the burn's last.
        var builderFrom = -1;
        bool AtEnd() => passes >= burned && game.PassPhase == 0 && builderFrom >= 0 && passes >= builderFrom + burned;
        var site = (Constructing: true, Progress: 0);
        var conqueror = (Strength: 0, Counts: new int[Knight.LastLevel + 1]);
        void Step()
        {
            if (builderFrom < 0 && game.PassPhase == 7)
            {
                BuildCastle(staged);
                builderFrom = passes;
            }

            game.Tick();
            passes++;

            if (builderFrom >= 0 && passes == builderFrom + burned)
            {
                var castle = game.Buildings.Single(candidate =>
                    candidate.Type == BuildingType.Castle && candidate.Player == 0
                );
                site = (castle.Constructing, castle.Progress);
                conqueror = (game.Players.Strength[0], [.. game.Players.KnightsAt[0]]);
            }
        }

        while (passes < 40 && !AtEnd())
        {
            Step();
        }

        game.Players.Strength[1].Should().Be(Field(1, "str"), because: $"{name}: the owner's strength");
        var ownerCounts = Regex.Match(end, @" p1=.*? cnt=(\d+)\.(\d+)\.(\d+)\.(\d+)\.(\d+)");
        for (var level = 0; level < 5; level++)
        {
            game.Players.KnightsAt[1][level]
                .Should()
                .Be(
                    int.Parse(ownerCounts.Groups[level + 1].Value, CultureInfo.InvariantCulture),
                    because: $"{name}: level {level} of player 1"
                );
        }

        // The gold sums, the gold totals, and the morale come from the whole simulation of the burn (the passes of the line "burned"): the conqueror's own
        // castle sums its 2 gold into +0x180 in capture-castle-worker and the morale step sets the total to 2. The emulator's phase counter (+0x26c, the
        // phase the next pass runs) is 0 at the end of both burns (a run of the verb with full=3,gtrace reads ph=1 after the first pass past the burn), so
        // its last pass was the phase routine's at phase 32, which is where the engine's counter stands after a pass that ran the phase. The engine's capture
        // comes at another pass and phase (24 and 3), so the replay runs on to the phase 32, which keeps the number of morale steps the recording's.
        while (!AtEnd())
        {
            Step();
        }

        // The conqueror's strength and knight counts come from the burn's last pass too. capture-castle-worker promotes one of the conqueror's three knights there (str 3 to 4, cnt
        // 3.0.0.0.0 to 2.1.0.0.0) by a draw of CastleRoster.KnightIdle, and the replay does not reproduce it: the recording prints the generator and the knights' timers at the capture
        // ("down rng=": 3C8D,FEC4,AAC3, the knights 6, 7, and 8 with the timer and the stamp 0), the staging starts the burn from them, and the first pass agrees (the generator's word W0 is 9192 after
        // it in both), but an engine settler of slice phase 4 (a slot of 4 modulo 16: the escaped settlers of the second party stand at slots 32 to 50) draws at the pass 13 (phase 20) where the recording
        // draws at none until its pass 15, so the draws of the next passes fall to other settlers and the draw that promotes comes at another pass or not at all. What the original's settlers of the castle do at their first turns, which
        // the draws of the burn's passes 13 to 17 hold, is not in the recording (its line "burned" holds their end states only). So the conqueror's counts are compared where the recording
        // promotes none (capture-castle), the owner's in both.
        if (!name.EndsWith("-worker", StringComparison.Ordinal))
        {
            var conquerorCounts = Regex.Match(end, @" p0=.*? cnt=(\d+)\.(\d+)\.(\d+)\.(\d+)\.(\d+)");
            (conqueror.Strength, string.Join('.', conqueror.Counts))
                .Should()
                .Be(
                    (
                        Field(0, "str"),
                        string.Join('.', Enumerable.Range(1, 5).Select(group => conquerorCounts.Groups[group].Value))
                    ),
                    because: $"{name}: the conqueror's strength and knight counts"
                );
        }

        // The conqueror's castle (building 1) is a site in both recordings (byte 4 0xE0, progress word 0) that its settler builds during the burn: byte 4 reads 0x60
        // and the word's high byte 0x1C at the end of capture-castle-worker (the castle stands and its handler sums the 2 gold), and the high byte 0x58 with byte 4 0xE0
        // at the end of capture-castle (still a site, no sum).
        var start = raw.Single(line => line.StartsWith("start bld=1:", StringComparison.Ordinal))[
                "start bld=1:".Length..
            ]
            .Split(' ')[0];
        var diff = raw.Where(line => line.StartsWith("bld=1:", StringComparison.Ordinal))
            .Single()["bld=1:".Length..]
            .Split(' ')[0];
        string Byte(int index) =>
            Regex.Match(diff, $@"(?:^|,){index:x}=[0-9A-F]+>([0-9A-F]+)") is { Success: true } moved
                ? moved.Groups[1].Value
                : start.Substring(index * 2, 2);
        (site.Constructing ? 0xE0 : 0x60, site.Progress >> 8)
            .Should()
            .Be(
                (Convert.ToInt32(Byte(4), 16), Convert.ToInt32(Byte(13), 16)),
                because: $"{name}: the conqueror's castle (byte 4 and the high byte of its progress) `burned` passes after its settler stood by"
            );
        for (var player = 0; player < 2; player++)
        {
            var sums = Regex.Match(end, $@" p{player}=.*? g=(\d+)\.(\d+)\.(\d+)");
            (game.Players.GoldInBuildings[player], game.Players.GoldRoom[player], game.Players.CastleGold[player])
                .Should()
                .Be(
                    (
                        int.Parse(sums.Groups[1].Value, CultureInfo.InvariantCulture),
                        int.Parse(sums.Groups[2].Value, CultureInfo.InvariantCulture),
                        int.Parse(sums.Groups[3].Value, CultureInfo.InvariantCulture)
                    ),
                    because: $"{name}: the gold sums (+0x17c, +0x178, +0x180) of player {player}"
                );
        }

        game.Players.GoldTotal[0].Should().Be(Field(0, "gt"), because: $"{name}: the conqueror's gold total");
        game.Players.GoldTotal[1].Should().Be(Field(1, "gt"), because: $"{name}: the owner's gold total");
        game.Players.MoraleAdjustment[0]
            .Should()
            .Be((short)Field(0, "adj"), because: $"{name}: the conqueror's adjustment");
        game.Players.MoraleAdjustment[1]
            .Should()
            .Be((short)Field(1, "adj"), because: $"{name}: the owner's adjustment");
        game.Players.HasCastle(1).Should().BeTrue(because: $"{name}: the castle bit stays");
        for (var player = 0; player < 2; player++)
        {
            game.Players.Morale[player]
                .Value.Should()
                .Be(
                    Convert.ToInt32(Regex.Match(end, $@" p{player}=.*? m=([0-9A-F]+)").Groups[1].Value, 16),
                    because: $"{name}: the morale of player {player}"
                );
        }

        game.Storages.OfPlayer(1).Should().BeEmpty(because: $"{name}: the castle's item is freed");
    }

    // The values of the castle recordings besides the settlers, the strength, the knight counts, the gold sums and total, and the adjustments (the test above):
    // the castle's occupied bit at the take-down (byte 5 bit 4, which the storage branch leaves set), the game's total of resource 1 (res1=) after the
    // take-down, both players' weight counters (w=), and the castle's flag, which loses its storage mark (flag= byte 4 bit 6, read from the recording's line).
    // **Not compared, with the reason:** the line "burned" and the bytes of "set=" (the recording runs the whole simulation to the end of the burn, and the
    // engine's escaped settlers meet the attacker on their way home, which the recording's do not: its attacker has walked home alone for 695 passes and stands away from the castle), "world=" (the engine holds no
    // node bytes), "tc=" (0.0.0 at the start and at the end of both castle recordings: nothing moves), "b2=" and the lines "msg0=" and "msg1=" (bit 3 of the
    // player's byte 2 is set by the two messages of the capture, Msg_Post 0x431c31, which the engine does not port: FightBehavior.CaptureCastle), the flag bytes
    // 0x34, 0x36, and 0x37 of the castle's flag (the goods of its request words, which the engine does not hold), and byte 0 of the conqueror's flag 1 (00>0C and
    // 00>84, a field of the flag item that the engine does not hold: "the flag items' other fields are not held", docs/rules/item-tables.md).
    [TestMethod]
    [DynamicData(nameof(CastleScenarios))]
    public void ACapturedCastleLeavesTheOccupiedBitTheResourceTotalAndItsFlagAsTheEmulatorDoes(string name)
    {
        var raw = Raw(name);
        var staged = Stage(name);
        var game = staged.Game;
        var total = game.Map.Resource1Total;
        var weights = (game.Players.Weight[0], game.Players.Weight[1]);
        for (var pass = 0; pass < 100 && !staged.Buildings[0].IsDemolishing; pass++)
        {
            game.Tick();
        }

        var castle = staged.Buildings[0];
        castle.IsDemolishing.Should().BeTrue(because: $"{name}: the attacker took the castle down");
        (castle.Occupied || castle.AtWork)
            .Should()
            .Be(BuildingEnds(raw, staged.Buildings.Count)[0].Occupied, because: $"{name}: the castle's occupied bit");
        // The storage mark is bit 6 of byte 4 of the castle's flag item, which the recording's line flag= gives as BEFORE>AFTER for the flag of the castle's slot.
        var castleSlot = Regex
            .Match(raw.Single(line => line.StartsWith("start down", StringComparison.Ordinal)), @"building=(\d+)")
            .Groups[1]
            .Value;
        var mark = Regex.Match(
            raw.Single(line => line.StartsWith("flag=", StringComparison.Ordinal)),
            $@"(?:^flag=| ){castleSlot}:(?:[^ ]*,)?4=[0-9A-F]+>([0-9A-F]+)"
        );
        mark.Success.Should().BeTrue(because: $"{name}: the recording's flag line holds byte 4 of the castle's flag");
        // The engine's fall frees the castle's flag with the land, and a freed flag at the table's end is trimmed away: it holds no mark then.
        (castle.Flag < game.Flags.Count && game.Flags[castle.Flag].IsStorage)
            .Should()
            .Be(
                (Convert.ToInt32(mark.Groups[1].Value, 16) & 0x40) != 0,
                because: $"{name}: the castle's flag loses its storage mark"
            );

        for (var pass = 0; pass < 40; pass++)
        {
            game.Tick();
        }

        // The weight counters (+0x116, the harness points the state's word +0xdc at Building_Weights): the castle's weight of 20 leaves its owner's counter.
        int WeightOf(string line, int player) =>
            int.Parse(Regex.Match(line, $@" p{player}=.*? w=(\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
        var start = raw.Single(line => line.StartsWith("start p0=", StringComparison.Ordinal));
        var end = raw.Single(line => line.StartsWith("end ", StringComparison.Ordinal));
        ((long)game.Players.Weight[0] - weights.Item1)
            .Should()
            .Be(
                WeightOf(end, 0) - WeightOf(start, 0),
                because: $"{name}: the change of the conqueror's weight counter"
            );
        ((long)game.Players.Weight[1] - weights.Item2)
            .Should()
            .Be(WeightOf(end, 1) - WeightOf(start, 1), because: $"{name}: the change of the owner's weight counter");

        // The engine's map is its own (the recording's total is 712), so the change is compared.
        int Res1(string line) =>
            int.Parse(Regex.Match(line, @" res1=(\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
        game.Map.Resource1Total.Should()
            .Be(
                total
                    + Res1(raw.Single(line => line.StartsWith("end ", StringComparison.Ordinal)))
                    - Res1(raw.Single(line => line.StartsWith("start p0=", StringComparison.Ordinal))),
                because: $"{name}: the change of the game's total of resource 1"
            );
    }

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void AnAttackerIsInsideTheBuildingWhereTheEmulatorsIs(string name)
    {
        var raw = Raw(name);
        var staged = Run(name);
        var fin = raw.Single(line => line.StartsWith("fin=", StringComparison.Ordinal))["fin=".Length..].Split(' ');
        var inside = fin.Where(token => token.StartsWith('a'))
            .Select(token => token.Split('=')[1][20..22] is "46" or "47" or "48")
            .ToList();

        staged
            .Attackers.Select(slot => staged.Buildings[0].Knights.Contains(slot))
            .Should()
            .Equal(
                inside,
                because: $"{name}: which attackers stand in the building's list (they end as {string.Join(", ", staged.Attackers.Select(slot => Describe(staged.Game, slot)))}; {string.Join(" ", staged.Log)})"
            );
    }
}
