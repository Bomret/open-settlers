using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The lines of second-party-passes.txt are the output of the emulator verb mission with its passes (tools/GhidraDump/emulate.py, ADR 0008): a
// game with the castle of player 0, a second party's military building placed as the original's mission start places it, and then the original's
// passes over the item tables, with no road to any storage (a second party has no castle). A line "pass=N" gives, where it changed, byte 8 of each
// building of player 1 (b8=: the knights on the way in the low nibble, inside in the high nibble) and the state and mode bytes of each
// settler of player 1 in table order (kn=). "pass=start" is the state after the placement. The scenarios with no SET keep the occupation
// bytes the mission start writes (0x44444444: occupation 4 on every line), so the building keeps its full room; the scenarios with a SET
// "pw@PASS,OFFSET,VALUE" write player 1's occupation bytes as a click of the Settings controls does (the word at -4: the hinterland in its low byte, the
// third line in its high byte), so the building holds more than it wants and sends its lowest-level knight out
// (docs/rules/military-buildings.md, "The knight sent out"). The engine places the same building through a layout's entry and must hold the
// same bytes at each pass.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class SecondPartyPassesTests
{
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
        foreach (var line in RecordingLines.WithoutSlashComments("second-party-passes.txt"))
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
                .Lines.Add(line.Split(' ').Select(field => field.Split('=', 2)).ToDictionary(p => p[0], p => p[1]));
        }

        return scenarios;
    }

    static readonly Dictionary<int, BuildingType> Types = new()
    {
        [11] = BuildingType.GuardHut,
        [21] = BuildingType.Watchtower,
        [22] = BuildingType.LargeCastle,
    };

    // The state of the second party as the fixture lists it: byte 8 of its buildings and the state and mode bytes of its settlers.
    static (string B8, string Kn) StateOf(Game game, int width) =>
        (
            string.Join(
                ',',
                game.Buildings.Where(building => building.Player == 1)
                    .Select(building =>
                    {
                        var fill = BuildingEncoder.Fill(building);

                        return (fill & 0xff).ToString("X2", CultureInfo.InvariantCulture);
                    })
            ),
            string.Join(
                ',',
                game.Settlers.Where(settler => settler.Player == 1)
                    .Select(settler => WorkerBytes.Hex(settler, width)[20..24])
            )
        );

    // The occupation bytes of a "pw@PASS,OFFSET,VALUE" write: the word at -4 holds the hinterland's byte in its low byte and the third line's in
    // its high byte, the word at -2 the second line's and the front line's. The kept minimum goes first, so that a lower occupation is allowed.
    static void WriteOccupation(Game game, int offset, int value)
    {
        var first = offset == -4 ? 0 : 2;
        var settings = game.Players.Military[1];
        foreach (var (line, bits) in new[] { (first, value & 0xff), (first + 1, value >> 8) })
        {
            settings.TrySet(MilitarySetting.Kept(line), bits & 0xf).Should().BeTrue();
            settings.TrySet(MilitarySetting.Occupation(line), bits >> 4).Should().BeTrue();
        }
    }

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheSecondPartysBuildingHoldsOrSendsOutItsKnightsAsTheOriginalsPassesDo(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        // mission:N:SEED:L:cx,cy:BUILDINGS:dist:PASSES[:SETS]
        var command = scenario.Command.Split(':');
        MapSize.TryFromValue(int.Parse(command[1], CultureInfo.InvariantCulture), out var size, out _);
        var seed = command[2].Split(',').Select(word => Convert.ToUInt16(word, 16)).ToArray();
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
        var game = GameFactory.Create(
            tables,
            map,
            int.Parse(command[3], CultureInfo.InvariantCulture),
            setup: Setups.ReplayWithSecondParty()
        );
        var castle = command[4].Split(',').Select(int.Parse).ToArray();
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
        game.ApplyCommands();
        foreach (var at in command[5].Split(';').Select(text => text.Split(',').Select(int.Parse).ToArray()))
        {
            game.PlaceFinishedBuilding(Types[at[2]], at[0], at[1], 1).Should().BeTrue();
            game.StandKnightsInBuilding(at[0], at[1], null).Should().BeNull();
        }

        var width = map.Size.Width;
        var passes = int.Parse(command[7], CultureInfo.InvariantCulture);
        var writes = (command.Length > 8 ? command[8].Split(';') : [])
            .Select(set => set[3..].Split(',').Select(int.Parse).ToArray())
            .ToList();
        var recorded = new Dictionary<int, Dictionary<string, string>>();
        foreach (var line in scenario.Lines)
        {
            recorded[line["pass"] == "start" ? -1 : int.Parse(line["pass"], CultureInfo.InvariantCulture)] = line;
        }

        var expected = (B8: "", Kn: "");
        for (var pass = -1; pass < passes; pass++)
        {
            if (pass >= 0)
            {
                foreach (var write in writes.Where(write => write[0] == pass))
                {
                    WriteOccupation(game, write[1], write[2]);
                }

                game.Tick();
            }

            if (recorded.TryGetValue(pass, out var line))
            {
                expected = (line["b8"], line["kn"]);
            }

            StateOf(game, width).Should().Be(expected, because: $"{name}: the second party after pass {pass}");
        }
    }
}
