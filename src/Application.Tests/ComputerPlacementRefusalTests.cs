using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The placement's commands go through the game's sink, which refuses what the rules do not allow (INV-0020). The original's own test of a failed call
// ends the placement where it fails: no threshold raise for a building that was not placed, and no road search from a node that holds no flag. The
// recorded placements (computer-placement.txt) supply the worlds; the game's answer is made up here.
[TestClass]
public sealed class ComputerPlacementRefusalTests
{
    static IEnumerable<string> Names() =>
        EmulatorFixture.Load("computer-placement.txt").Select(scenario => scenario.Name);

    // The scenarios whose accepted run starts with the given call (b building, f flag).
    static List<string> StartingWith(string call) =>
        [
            .. Names()
                .Where(name =>
                    ComputerPlacementTests.Replay(name).Calls.FirstOrDefault()?.StartsWith(call + " ") == true
                ),
        ];

    static int ThresholdOf(string command)
    {
        var words = command.Split(':')[10];

        return words
            .Split(';')
            .Select(item => item.Split('='))
            .Where(pair => pair[0] == "1b8")
            .Select(pair => int.Parse(pair[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture))
            .FirstOrDefault();
    }

    [TestMethod]
    public void ARefusedBuildingRaisesNoThresholdAndSearchesNoRoad()
    {
        var names = StartingWith("b");

        names.Should().NotBeEmpty("the recordings place buildings");
        foreach (var name in names)
        {
            var (scenario, calls, fields, _, sent) = ComputerPlacementTests.Replay(
                name,
                command => command.Kind != CommandKind.PlaceBuilding
            );

            sent.Should().ContainSingle(because: $"{name}: the placement stops where the building is refused");
            calls.Should().HaveCount(1, because: $"{name}: no follow-up and no road search");
            fields
                .BuildThreshold.Should()
                .Be((ushort)ThresholdOf(scenario.Command), because: $"{name}: the raise of +0x1b8 is not kept");
        }
    }

    [TestMethod]
    public void ARefusedFlagSearchesNoRoadAndSendsNoGeologist()
    {
        var names = StartingWith("f");

        names.Should().NotBeEmpty("the recordings place flags");
        foreach (var name in names)
        {
            var (_, calls, _, _, sent) = ComputerPlacementTests.Replay(
                name,
                command => command.Kind != CommandKind.PlaceFlag
            );

            sent.Should().ContainSingle(because: $"{name}: nothing follows a flag that is refused");
            calls.Should().HaveCount(1, because: $"{name}: no road search from a node with no flag");
        }
    }

    // A full building table, no land left, or no room for a flag: the game refuses every command of the placement.
    [TestMethod]
    public void AGameThatRefusesEveryCommandLeavesTheThresholdAndSendsAtMostOne()
    {
        foreach (var name in Names())
        {
            var (scenario, calls, fields, _, sent) = ComputerPlacementTests.Replay(name, _ => false);

            sent.Count.Should()
                .BeLessThanOrEqualTo(1, because: $"{name}: the first refused command ends the placement");
            calls
                .Count(call => call.StartsWith("r ") || call.StartsWith("k ") || call.StartsWith("d "))
                .Should()
                .Be(0, because: name);
            fields.BuildThreshold.Should().Be((ushort)ThresholdOf(scenario.Command), because: name);
        }
    }

    [TestMethod]
    public void WithNoSiteInAnyListNothingIsSentAndTheThresholdStays()
    {
        var players = ComputerExecutorTests.Blocks([(1, 0)]);
        var (map, buildings) = RingSearchesTests.World(1, empty: true, ownedBy: 1);
        var tables = MadeProgram.MadeTables().WithCatalog(RingSearchesTests.Catalog());
        List<Command> sent = [];
        var placement = new ComputerPlacement(
            players,
            map,
            buildings,
            tables,
            _ => true,
            _ => 0,
            (command, _) =>
            {
                sent.Add(command);

                return true;
            },
            (_, _, _, _) => 0xffff
        );

        for (var goal = 1; goal <= 25; goal++)
        {
            placement.Place(1, goal);
        }

        sent.Should().BeEmpty();
        players.FieldsOf(1)!.BuildThreshold.Should().Be(0);
    }

    [TestMethod]
    public void AFlagThatWouldTakeTheFreeSiteModeIsNotPlacedWhereTheRoadSearchHasNoSuchMode()
    {
        // The flag goal (25) of the recordings that places a flag, with the rescore of the flag condition's water-mark case, 0x88b8.
        var flags = Names()
            .Where(name =>
                ComputerPlacementTests.GoalOf(
                    EmulatorFixture.Load("computer-placement.txt").Single(s => s.Name == name)
                ) == 25
                && ComputerPlacementTests.Replay(name, rescore: _ => 0x88b8).Calls.FirstOrDefault()?.StartsWith("f ")
                    == true
            )
            .ToList();

        flags.Should().NotBeEmpty("a recorded world of the flag goal holds a site the flag condition scores");
        foreach (var name in flags)
        {
            var (_, original, _, _, _) = ComputerPlacementTests.Replay(name, rescore: _ => 0x88b8);
            var (_, calls, _, _, sent) = ComputerPlacementTests.Replay(
                name,
                freeSiteRoads: false,
                rescore: _ => 0x88b8
            );

            original
                .Any(call => call.StartsWith("r ") && (Convert.ToInt32(call.Split(' ')[^1], 16) & 0x10) != 0)
                .Should()
                .BeTrue(because: $"{name}: the original's flag takes the free-site mode");
            sent.Should().BeEmpty(because: $"{name}: the flag would stay with no road");
            calls.Should().BeEmpty();
        }
    }

    [TestMethod]
    public void ARefusedFlagOfTheFlagGoalSearchesNoRoad()
    {
        var flags = Names()
            .Where(name =>
                ComputerPlacementTests.GoalOf(
                    EmulatorFixture.Load("computer-placement.txt").Single(s => s.Name == name)
                ) == 25
                && ComputerPlacementTests.Replay(name, rescore: _ => 0x9c40).Calls.FirstOrDefault()?.StartsWith("f ")
                    == true
            )
            .ToList();

        flags.Should().NotBeEmpty("a recorded world of the flag goal holds a site the flag condition scores");
        foreach (var name in flags)
        {
            var (_, calls, _, _, sent) = ComputerPlacementTests.Replay(
                name,
                command => command.Kind != CommandKind.PlaceFlag,
                rescore: _ => 0x9c40
            );

            sent.Should().ContainSingle(because: name);
            calls.Should().HaveCount(1, because: $"{name}: no road search from a node with no flag");
        }
    }

    [TestMethod]
    public void AGoalWithNoEngineTypeSendsNothing()
    {
        var names = Names()
            .Where(name =>
                ComputerPlacementTests.GoalOf(
                    EmulatorFixture.Load("computer-placement.txt").Single(s => s.Name == name)
                ) == 3
            )
            .ToList();

        names.Should().NotBeEmpty("the recordings place the boat builder's goal");
        foreach (var name in names)
        {
            var (scenario, _, fields, _, sent) = ComputerPlacementTests.Replay(name);

            sent.Should().BeEmpty(because: $"{name}: the boat builder has no engine type");
            fields.BuildThreshold.Should().Be((ushort)ThresholdOf(scenario.Command), because: name);
        }
    }
}
