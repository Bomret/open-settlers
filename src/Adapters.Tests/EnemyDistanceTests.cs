using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The lines of enemy-distances.txt are the output of the emulator verb mission with the part "dist" (tools/GhidraDump/emulate.py, ADR 0008):
// a game with the castle of player 0, then a second party's military buildings placed as the original's mission start places them. After
// each placement the file lists the enemy distance of every castle and military building (the scan 0x45f402 at the castle's placement, the
// rescan 0x45f154 as the last pass of each territory update). The engine places the same buildings through a layout's entry and must hold the
// same distances after each (docs/rules/military-buildings.md, "The enemy distance").
[TestClass]
[TestCategory(Needs.Install)]
public sealed class EnemyDistanceTests
{
    sealed record Scenario
    {
        public required string Name { get; init; }

        public required string Command { get; init; }

        public required List<Dictionary<string, string>> Lines { get; init; }
    }

    public static IEnumerable<object[]> Scenarios => Load().Select(scenario => new object[] { scenario.Name });

    public static IEnumerable<object[]> CastleScenarios =>
        Load("castle-placement-distances.txt").Select(scenario => new object[] { scenario.Name });

    static List<Scenario> Load(string file = "enemy-distances.txt")
    {
        var scenarios = new List<Scenario>();
        foreach (var line in RecordingLines.WithoutSlashComments(file))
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

    // The distances in the order of the building table, of the buildings the rescan reads: the castle and the finished military buildings.
    static string Distances(Game game) =>
        string.Join(
            ',',
            game.Buildings.Where(building =>
                    building.Type == BuildingType.Castle || Types.ContainsValue(building.Type) && !building.Constructing
                )
                .Select(building => building.EnemyDistance.ToString(CultureInfo.InvariantCulture))
        );

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheDistancesAreTheEmulatorsAfterEachPlacement(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        // mission:N:SEED:L:cx,cy:BUILDINGS:dist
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

        foreach (var line in scenario.Lines)
        {
            if (!line.ContainsKey("building"))
            {
                Distances(game).Should().Be(line["dist"], because: $"{name}: the castle after its placement");
                continue;
            }

            var at = line["building"].Split(',').Select(int.Parse).ToArray();
            game.PlaceFinishedBuilding(Types[at[2]], at[0], at[1], 1).Should().BeTrue();
            game.StandKnightsInBuilding(at[0], at[1], null).Should().BeNull();

            Enumerable
                .Range(0, 4)
                .Select(game.OwnedNodes)
                .Should()
                .Equal(
                    line["counts"].Split(',').Select(int.Parse),
                    because: $"{name}: the land after {line["building"]}"
                );
            Distances(game).Should().Be(line["dist"], because: $"{name}: the distances after {line["building"]}");
        }
    }

    // castle-placement-distances.txt: the other party's building stands before the castle is placed, so only the scan at the castle's placement
    // (and the update it ends in) reads the other party's land.
    [TestMethod]
    [DynamicData(nameof(CastleScenarios))]
    public void TheCastleScansAtItsPlacementWithTheOtherPartysLandNear(string name)
    {
        var scenario = Load("castle-placement-distances.txt").Single(candidate => candidate.Name == name);
        // mission:N:SEED:L:cx,cy:BUILDINGS:distfirst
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
        foreach (var at in command[5].Split(';').Select(text => text.Split(',').Select(int.Parse).ToArray()))
        {
            game.PlaceFinishedBuilding(Types[at[2]], at[0], at[1], 1).Should().BeTrue();
            game.StandKnightsInBuilding(at[0], at[1], null).Should().BeNull();
        }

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

        Distances(game).Should().Be(scenario.Lines.Single()["dist"], because: $"{name}: after the castle's placement");
    }
}
