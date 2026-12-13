using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The lines of knight-walks.txt are the output of the emulator verb goods (tools/GhidraDump/emulate.py, ADR 0008) with a finished guard
// hut (type 11), watchtower (type 21), or large castle (type 22) at a flag: the original's passes over the item tables, in which the
// building asks the castle for knights, the knights walk out and enter, and the first entry occupies the building. A line gives, for a
// pass, the 16 bytes of the castle's knights (slots 6, 7, and 8: s6=, s7=, s8=) and the 18 bytes of the building (b=) where they changed,
// the count of nodes the player owns (own=) where it moved, the generator's words (rng=) where they moved, and the words of the castle's
// storage item (c=: the swords and shields, the settlers sent out, the jobless settler, and the knights of the levels 0 to 4 that wait).
// The engine runs the same commands and must hold the same values at each listed pass (docs/rules/military-buildings.md). The scenarios of
// castle-defenders.txt add the SET field's pw@PASS,394,VALUE: the engine sends a SetSetting command of the castle's defenders at that pass
// (docs/rules/military-settings.md).
//
// **Inferred input:** the verb writes the marks the castle leaves on the building's node by hand, as the woodcutter's scenarios have
// them, and the flag pointer a built site leaves in the building's item (0x43ef82).
[TestClass]
[TestCategory(Needs.Install)]
public sealed class KnightWalkTests
{
    static readonly string[] Fixtures =
    [
        "knight-walks.txt",
        "castle-defenders.txt",
        "hinterland-occupation.txt",
        "military-tail.txt",
        "knight-no-road.txt",
    ];
    const int HutSlot = 1;
    static readonly int[] KnightSlots = [6, 7, 8];

    sealed record Scenario
    {
        public required string Name { get; init; }

        public required string Command { get; init; }

        public required List<Dictionary<string, string>> Lines { get; init; }
    }

    public static IEnumerable<object[]> Scenarios => Load().Select(scenario => new object[] { scenario.Name });

    static List<Scenario> Load()
    {
        var scenarios = new List<Scenario>();
        foreach (var line in Fixtures.SelectMany(RecordingLines.WithoutSlashComments))
        {
            if (line.StartsWith("# ", StringComparison.Ordinal))
            {
                var parts = line[2..].Split(' ', 2);
                scenarios.Add(
                    new Scenario
                    {
                        Name = parts[0],
                        Command = parts[1],
                        Lines = [],
                    }
                );
                continue;
            }

            scenarios[^1]
                .Lines.Add(line.Split(' ').Select(field => field.Split('=')).ToDictionary(p => p[0], p => p[1]));
        }

        return scenarios;
    }

    static List<int[]> Points(string list) =>
        list.Length == 0 ? [] : [.. list.Split(';').Select(point => point.Split(',').Select(int.Parse).ToArray())];

    // The building's first 14 bytes (the flag pointer a built site leaves at +0xe is no byte of the engine's), with the two fill bytes
    // as the encoder writes them: the knights on the way and inside are in byte 8.
    static string BuildingHex(Building building, int width)
    {
        var hex = WorkerBytes.Hex(building, width);
        var fill = BuildingEncoder.Fill(building);

        return hex[..16] + (fill & 0xff).ToString("X2") + (fill >> 8).ToString("X2") + hex[20..28];
    }

    static string Words(RandomGenerator generator) =>
        string.Join(
            ',',
            new[] { generator.W0, generator.W1, generator.W2 }.Select(word =>
                word.ToString("X4", CultureInfo.InvariantCulture)
            )
        );

    // The castle's words the fixture lists (c=): the stock of the goods 25 and 26 (0x36, 0x38), the settlers sent out (0x4a), the jobless
    // settler (0x6c), and the knights that wait, of the levels 0 to 4 (0x6e to 0x76).
    static string CastleWords(Game game) =>
        string.Join(
            ',',
            (
                (int[])
                    [
                        game.CastleStock.Count(Good.Sword),
                        game.CastleStock.Count(Good.Shield),
                        game.CastleLeavingCount,
                        game.CastleWaitingSlot(new Jobless()),
                        .. Enumerable
                            .Range(0, Knight.LastLevel + 1)
                            .Select(level => game.CastleWaitingSlot(new Knight(level))),
                    ]
            ).Select(word => word.ToString("X4", CultureInfo.InvariantCulture))
        );

    static BuildingType TypeOf(string name) =>
        name.StartsWith("guard-hut", StringComparison.Ordinal) ? BuildingType.GuardHut
        : name.StartsWith("watchtower", StringComparison.Ordinal) ? BuildingType.Watchtower
        : BuildingType.LargeCastle;

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheKnightsComeAndOccupyTheBuildingAsTheOriginalsPassesRunIt(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        // goods:N:SEED:L:cx,cy:FLAGS:ROADS:fx,fy,T:PASSES
        var parts = scenario.Command.Split(':');
        MapSize.TryFromValue(int.Parse(parts[1], CultureInfo.InvariantCulture), out var size, out _);
        var seed = parts[2].Split(',').Select(word => Convert.ToUInt16(word, 16)).ToArray();
        var map = MapGenerator.Generate(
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
        foreach (var flag in Points(parts[5]))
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

        // The SET field: pw@PASS,394,VALUE writes the castle's wanted defenders (+0x18a) and pw@PASS,-4,VALUE the word of the hinterland's
        // and the third line's bytes (the click of the Settings control for the hinterland occupation: the low byte holds the occupation in its
        // high nibble and the kept minimum in its low nibble, the high byte the third line's default 0x21) before a pass; k@PASS,GOOD,COUNT
        // sets the castle's stock of a good, and sj@PASS,SLOT,BYTE the job byte of a settler (the job times 4), both written straight into the game.
        var writes = new List<int[]>();
        foreach (var set in parts.Length > 13 ? parts[13].Split(';') : [])
        {
            var write = set[(set.IndexOf('@') + 1)..].Split(',').Select(int.Parse).ToArray();
            if (set.StartsWith("rr@", StringComparison.Ordinal))
            {
                // rr@PASS,X,Y: the road click on a node of a road before a pass, the command that takes the road down.
                game.Enqueue(
                    new Command
                    {
                        Tick = write[0],
                        Player = 0,
                        Kind = CommandKind.RemoveRoad,
                        X = write[1],
                        Y = write[2],
                    }
                );
                continue;
            }

            if (!set.StartsWith("pw@", StringComparison.Ordinal))
            {
                writes.Add([
                    set.StartsWith("k@", StringComparison.Ordinal) ? 0
                    : set.StartsWith("bd@", StringComparison.Ordinal) ? 2
                    : 1,
                    .. write,
                ]);
                continue;
            }

            // The word at -4 holds the bytes of the hinterland (low) and the third line, the word at -2 those of the second line and the front
            // line: the occupation in the high nibble of each byte, the kept minimum in its low nibble, which the fixtures keep at 0.
            (MilitarySetting Setting, int Value)[] changes = write[1] switch
            {
                394 => [(MilitarySetting.CastleDefenders, write[2])],
                -4 =>
                [
                    (MilitarySetting.Occupation(0), (write[2] & 0xff) >> 4),
                    (MilitarySetting.Occupation(1), (write[2] >> 8) >> 4),
                ],
                -2 =>
                [
                    (MilitarySetting.Occupation(2), (write[2] & 0xff) >> 4),
                    (MilitarySetting.Occupation(3), (write[2] >> 8) >> 4),
                ],
                _ => throw new InvalidOperationException($"the fixture writes the player word {write[1]}"),
            };
            foreach (var (setting, value) in changes)
            {
                game.Enqueue(
                    new Command
                    {
                        Tick = write[0],
                        Player = 0,
                        Kind = CommandKind.SetSetting,
                        X = 0,
                        Y = 0,
                        Military = setting,
                        Value = value,
                    }
                );
            }
        }

        game.ApplyCommands();
        var hut = parts[7].Split(',').Select(int.Parse).ToArray();
        Huts.Place(game, hut[0] - 1, hut[1] - 1, TypeOf(name))
            .Should()
            .BeTrue(because: "the fixture's building has its site");
        var width = map.Size.Width;
        var last = scenario.Lines.Max(line => int.Parse(line["pass"], CultureInfo.InvariantCulture));

        for (var pass = 0; pass <= last; pass++)
        {
            foreach (var write in writes.Where(write => write[1] == pass))
            {
                if (write[0] == 2)
                {
                    // The fixture writes the enemy distance of the building under test, as the scan leaves it.
                    game.Buildings[HutSlot].EnemyDistance = write[2];
                }
                else if (write[0] == 0)
                {
                    // The fixture writes the stock words of the goods 25 and 26, the sword and the shield.
                    var good = write[2] == 25 ? Good.Sword : Good.Shield;
                    while (game.CastleStock.Count(good) > write[3] && game.CastleStock.Take(good)) { }
                }
                else
                {
                    game.Settlers[write[2]].TakeUp(new Knight(write[3] / 4 - 22));
                }
            }

            game.Tick();
            var line = scenario.Lines.SingleOrDefault(candidate =>
                candidate["pass"] == pass.ToString(CultureInfo.InvariantCulture)
            );
            if (line is null)
            {
                continue;
            }

            foreach (var slot in KnightSlots.Where(slot => line.ContainsKey($"s{slot}")))
            {
                WorkerBytes
                    .Hex(game.Settlers[slot], width)
                    .Should()
                    .Be(
                        FlagWords.InEngineNumbers(line[$"s{slot}"], 24, game.Flags.Count),
                        because: $"{name}: the knight in slot {slot} after pass {pass}"
                    );
            }

            if (line.TryGetValue("b", out var hutBytes))
            {
                BuildingHex(game.Buildings[HutSlot], width)
                    .Should()
                    .Be(
                        FlagWords.InEngineNumbers(hutBytes[..28], 12, game.Flags.Count),
                        because: $"{name}: the building after pass {pass}"
                    );
            }

            if (line.TryGetValue("own", out var own))
            {
                game.OwnedNodes(0)
                    .Should()
                    .Be(Convert.ToInt32(own, 16), because: $"{name}: the nodes the player owns after pass {pass}");
            }

            if (line.TryGetValue("rng", out var rng))
            {
                Words(game.RandomState).Should().Be(rng, because: $"{name}: the random generator after pass {pass}");
            }

            if (line.TryGetValue("c", out var castleWords))
            {
                CastleWords(game).Should().Be(castleWords, because: $"{name}: the castle's words after pass {pass}");
            }
        }
    }
}
