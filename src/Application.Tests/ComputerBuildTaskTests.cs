using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The build task (docs/rules/computer-build.md) reads the original's words of the player's block; the task rebuilds those it needs from the engine's
// state. The entry itself is checked against the emulator's recordings (BuildEntryTests).
[TestClass]
public sealed class ComputerBuildTaskTests
{
    static BuildingType TypeOf(int code) => new() { Name = $"type-{code}" };

    static (
        ComputerBuildTask Task,
        PlayerBlocks Players,
        BuildingTable Buildings,
        List<(int Player, int Goal)> Placed,
        List<int> Surveyed
    ) Task(Func<int, int>? ownedNodes = null)
    {
        var players = ComputerExecutorTests.Blocks([(1, 0)]);
        var buildings = new BuildingTable();
        List<(int, int)> placed = [];
        List<int> surveyed = [];
        var task = new ComputerBuildTask(
            players,
            buildings,
            RingSearchesTests.Catalog(),
            ownedNodes ?? (_ => 0),
            (player, goal) => placed.Add((player, goal)),
            surveyed.Add
        );

        return (task, players, buildings, placed, surveyed);
    }

    [TestMethod]
    public void TheWordsCarryTheCountsOfTheBuildingsAndSitesByTheirOriginalCode()
    {
        var (task, _, buildings, _, _) = Task();
        buildings.Add(new Building(TypeOf(5), 0, 0, 0, constructing: false) { Player = 1 });
        buildings.Add(new Building(TypeOf(5), 0, 0, 0, constructing: false) { Player = 1 });
        buildings.Add(new Building(TypeOf(5), 0, 0, 0, constructing: false) { Player = 2 });
        buildings.Add(new Building(TypeOf(7), 0, 0, 0, constructing: true) { Player = 1 });

        var words = task.WordsOf(1);

        words[2 + (2 * 5)].Should().Be(2, because: "two finished buildings of the code 5 are the player's");
        words[0x30 + (2 * 7)].Should().Be(1, because: "one site of the code 7");
        words[0x30 + (2 * 5)].Should().Be(0);
    }

    [TestMethod]
    public void TheWordsCarryTheStatisticsTheThresholdAndTheGoalLists()
    {
        var (task, players, _, _, _) = Task(_ => 0x123456);
        var fields = players.FieldsOf(1)!;
        fields.Ratios[3] = 0x1111;
        fields.Waiting[4] = 7;
        fields.Stock[2] = 9;
        fields.Needs[0] = 0x55;
        fields.GoalTimers[1] = 0x66;
        fields.BuildThreshold = 0x77;
        fields.Word1aa = 0x88;
        players.GoalsOf(1)!.Put(25, 2, 0x99, 5, 6);

        var words = task.WordsOf(1);

        words[0x33c + 6].Should().Be(0x1111);
        words[0x366 + 8].Should().Be(7);
        words[0x39c + 4].Should().Be(9);
        words[0x3d0].Should().Be(0x55);
        words[0x404].Should().Be(0x66);
        words[0x1b8].Should().Be(0x77);
        words[0x1aa].Should().Be(0x88);
        words[0x112].Should().Be(0x3456);
        words[0x114].Should().Be(0x12);
        words[0x434 + (48 * 25) + (6 * 2)].Should().Be(0x99);
        words[0x434 + (48 * 25) + (6 * 2) + 2].Should().Be(5);
        words[0x434 + (48 * 25) + (6 * 2) + 4].Should().Be(6);
    }

    [TestMethod]
    public void TheWordsCarryTheEmergencyFlagsAndTheFirstSites()
    {
        var (task, players, _, _, _) = Task();
        var emergency = players.Emergency(1);
        emergency.Over = false;
        emergency.Restricted = true;
        emergency.WoodcutterReady = true;
        emergency.FirstSawmill = 3;

        var words = task.WordsOf(1);

        (words[0x162] >> 8)
            .Should()
            .Be(0x40 | 0x8, because: "the flags of +0x163: restricted and the woodcutter's site ready");
        words[0x168].Should().Be(3);
        words[0x166].Should().Be(0);
    }

    [TestMethod]
    public void ARunWritesBackTheNeedsAndTheTimersAndSurveysWhereNothingCanBeBuilt()
    {
        var (task, players, _, placed, surveyed) = Task();
        var fields = players.FieldsOf(1)!;

        task.Run(1);

        // Nothing is waiting, so no build is possible (0x46d652); the geologist's need stays under 10000, so the survey runs.
        placed.Should().BeEmpty();
        surveyed.Should().Equal(1);
        fields.Needs.Should().OnlyContain(need => need == 0);
    }
}
