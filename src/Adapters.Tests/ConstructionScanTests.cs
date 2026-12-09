using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The lines of construction-scan.txt are the output of the emulator verb construct with the click e@x,y,11 (tools/GhidraDump/emulate.py, ADR 0008): a
// guard hut site of player 0 is built to the end while another party's guard hut stands near, and the original's end of the construction (0x43ef20) scans
// for the enemy distance (0x45f402). The engine builds the same site and must hold the status bits the original's scan wrote
// (docs/rules/military-buildings.md, "The end of the construction"). The site is placed before the other party's building, so only the scan at the end of
// the construction reads the other party's land.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class ConstructionScanTests
{
    sealed record Scenario
    {
        public required string Name { get; init; }

        public required string Command { get; init; }

        public required int Status { get; set; }
    }

    public static IEnumerable<object[]> Scenarios => Load().Select(scenario => new object[] { scenario.Name });

    static List<Scenario> Load()
    {
        var scenarios = new List<Scenario>();
        foreach (var line in RecordingLines.WithoutSlashComments("construction-scan.txt"))
        {
            if (line.StartsWith("# ", StringComparison.Ordinal))
            {
                var parts = line[2..].Split(' ', 2);
                scenarios.Add(
                    new Scenario
                    {
                        Name = parts[0],
                        Command = parts[1],
                        Status = 0,
                    }
                );
                continue;
            }

            scenarios[^1].Status = int.Parse(line["status=".Length..], CultureInfo.InvariantCulture);
        }

        return scenarios;
    }

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheEndOfTheConstructionScansForTheEnemyDistanceAsTheOriginalDoes(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        // construct:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS
        var command = scenario.Command.Split(':');
        var game = RemovalGame.Started(
            command,
            RemovalGame.MapOf(command),
            handsOutGoods: true,
            setup: GameStart.WithSecondParty()
        );

        // The clicks: b@x,y,T places the site at the pass AT, and N=e@x,y,T places the other party's guard hut before the pass N.
        var siteAt = command[10].Split(';')[0][2..].Split(',').Select(int.Parse).ToArray();
        var enemyClick = command[10].Split(';')[1];
        var enemyTick = int.Parse(enemyClick[..enemyClick.IndexOf('=')], CultureInfo.InvariantCulture);
        var enemyAt = enemyClick[(enemyClick.IndexOf('@') + 1)..].Split(',').Select(int.Parse).ToArray();
        var start = int.Parse(command[8], CultureInfo.InvariantCulture);
        Building? site = null;
        for (var pass = 0; pass < 4000 && (site is null || site.Constructing); pass++)
        {
            if (pass == start)
            {
                game.Enqueue(
                    new Command
                    {
                        Tick = game.TickCount,
                        Player = 0,
                        Kind = CommandKind.PlaceBuilding,
                        X = siteAt[0],
                        Y = siteAt[1],
                        Building = TestCatalog.BuildingOf(siteAt[2]),
                    }
                );
                game.ApplyCommands();
                site = game.Buildings.Single(building =>
                    building.Player == 0 && building.Type == BuildingType.GuardHut
                );
            }

            if (pass == enemyTick)
            {
                game.PlaceFinishedBuilding(BuildingType.GuardHut, enemyAt[0], enemyAt[1], 1).Should().BeTrue();
                game.StandKnightsInBuilding(enemyAt[0], enemyAt[1], null).Should().BeNull();
            }

            game.Tick();
        }

        site.Should().NotBeNull();
        site!.Constructing.Should().BeFalse(because: $"{name}: the builder finishes the site");
        site.EnemyDistance.Should().Be(scenario.Status, because: $"{name}: the scan at the end of the construction");
    }
}
