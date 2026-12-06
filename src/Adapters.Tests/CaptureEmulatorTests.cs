using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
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
// The cases that cannot run alone in the engine are not replayed here and are not marked emulated in the rule note: the castle (the engine
// has no castle of a second party), the home of an attacker that is lost, the gold of the building (the verb's own morale words), a second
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
        var game = GameFactory.Create(tables, map, int.Parse(command[4], CultureInfo.InvariantCulture));
        var options = command.ElementAtOrDefault(9)?.Split(',') ?? [];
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

        var listed = command[6].Split(';').Select(entry => entry.Split(',')).ToList();
        foreach (var entry in listed.AsEnumerable().Reverse())
        {
            var (x, y, type) = (int.Parse(entry[0]), int.Parse(entry[1]), int.Parse(entry[2]));
            game.PlaceFinishedBuilding(Types[type], x, y, 1).Should().BeTrue($"{name}: the building at {x},{y}");
        }

        var buildings = listed
            .Select(entry =>
                game.Buildings.Single(candidate =>
                    candidate.X == int.Parse(entry[0], CultureInfo.InvariantCulture)
                    && candidate.Y == int.Parse(entry[1], CultureInfo.InvariantCulture)
                )
            )
            .ToList();

        // The mission start places every building before a knight goes in.
        foreach (var building in buildings)
        {
            game.StandKnightsInBuilding(
                    building.X,
                    building.Y,
                    [.. Enumerable.Range(0, 3).Select(_ => (Job)new Knight(0))]
                )
                .Should()
                .BeNull();
        }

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
        // The world the recording starts from: each building's list holds the knights the command keeps (the first holds the option's fill),
        // the building stays occupied, and a building of the first party or one that burns is marked as the options say.
        foreach (var (building, index) in buildings.Select((building, index) => (building, index)))
        {
            var idle = listed[index].ElementAtOrDefault(3) == "e";
            var keep =
                index == 0 ? fill
                : idle ? 0
                : int.Parse(listed[index].ElementAtOrDefault(3) ?? "3", CultureInfo.InvariantCulture);
            building.Occupied = !idle;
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
            buildings[0].OtherStatus &= ~0x18;
        }

        var flag = game.Flags[buildings[0].Flag];
        var attackers = new List<int>();
        var wanted = command[7].Split(';');
        var first = int.Parse(
            raw.Single(line => line.StartsWith("start a=", StringComparison.Ordinal))["start a=".Length..].Split('@')[
                0
            ],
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

        var held = buildings.SelectMany(building => building.Knights).Concat(attackers).ToHashSet();
        foreach (var slot in Enumerable.Range(0, game.Settlers.Count).Where(slot => !held.Contains(slot)))
        {
            game.Settlers[slot].Activity = new RawState { StateCode = 0 };
        }

        return new Staged
        {
            Game = game,
            Buildings = buildings,
            Attackers = attackers,
            Passes = int.Parse(command[8], CultureInfo.InvariantCulture),
        };
    }

    static Staged Run(string name)
    {
        var staged = Stage(name);
        var last = new string[staged.Attackers.Count];
        for (var pass = 0; pass <= staged.Passes; pass++)
        {
            staged.Game.Tick();
            for (var index = 0; index < last.Length; index++)
            {
                var now = staged.Game.Settlers[staged.Attackers[index]].Activity.GetType().Name;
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
                Occupied = building.Occupied,
                Byte8 = building.IsFree ? 0 : BuildingEncoder.Fill(building) & 0xff,
            })
            .ToList();

        for (var index = 0; index < got.Count; index++)
        {
            var expected = ends[index] with { Byte8 = ends[index].Burns ? got[index].Byte8 : ends[index].Byte8 };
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

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void AnAttackerIsInsideTheBuildingWhereTheEmulatorsIs(string name)
    {
        var raw = Raw(name);
        var staged = Run(name);
        var fin = raw.Single(line => line.StartsWith("fin=", StringComparison.Ordinal))["fin=".Length..].Split(' ');
        var inside = fin.Select(token => token.Split('=')[1][20..22] is "46" or "47" or "48").ToList();

        staged
            .Attackers.Select(slot => staged.Buildings[0].Knights.Contains(slot))
            .Should()
            .Equal(
                inside,
                because: $"{name}: which attackers stand in the building's list (they end as {string.Join(", ", staged.Attackers.Select(slot => $"{staged.Game.Settlers[slot].Activity.GetType().Name} timer {staged.Game.Settlers[slot].Timer} stamp {staged.Game.Settlers[slot].Stamp}"))}; {string.Join(" ", staged.Log)})"
            );
    }
}
