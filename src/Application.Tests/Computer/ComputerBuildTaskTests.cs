using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Computer;

// The build task (docs/rules/computer-build.md) reads the original's words of the player's block; the task rebuilds those it needs from the engine's
// state. The entry itself is checked against the emulator's recordings (BuildEntryTests).
[TestClass]
public sealed class ComputerBuildTaskTests
{
    static BuildingType TypeOf(int code) => RingSearchesTests.TypeOf(code);

    static (
        ComputerBuildTask Task,
        PlayerBlocks Players,
        BuildingTable Buildings,
        List<(int Player, int Goal)> Placed,
        List<int> Surveyed
    ) Task(Func<int, int>? ownedNodes = null, List<Command>? sent = null, ContentCatalog? catalog = null)
    {
        var players = ComputerExecutorTests.Blocks([(1, 0)]);
        var buildings = new BuildingTable();
        List<(int, int)> placed = [];
        List<int> surveyed = [];
        var task = new ComputerBuildTask(
            players,
            buildings,
            catalog ?? RingSearchesTests.Catalog(),
            ownedNodes ?? (_ => 0),
            (player, goal) => placed.Add((player, goal)),
            surveyed.Add,
            (command, _) =>
            {
                sent?.Add(command);

                return true;
            }
        );

        return (task, players, buildings, placed, surveyed);
    }

    // A catalog of the given stable names, with no original code at all: a content set that is not the original's.
    static ContentCatalog CodelessCatalog(params BuildingType[] types) =>
        new(
            [],
            types.Select(
                (type, index) =>
                    new BuildingEntry
                    {
                        Name = type.Name,
                        TieRank = index + 1,
                        Size = BuildingSize.None,
                        Needs = new BuildingNeeds { Planks = 0, Stones = 0 },
                        StandingDoor = 0,
                        ConstructingDoor = 0,
                        EarlyBlowStep = 0,
                        LateBlowStep = 0,
                        SecondFigure = false,
                        IsStorage = false,
                    }
            ),
            []
        );

    [TestMethod]
    public void ABuildingTypeWithNoGoalIsNoGoalAndNoCount()
    {
        var (task, _, buildings, _, _) = Task(
            catalog: CodelessCatalog(BuildingType.Woodcutter, new() { Name = "windmill" })
        );
        buildings.Add(new Building(new() { Name = "windmill" }, 0, 0, 0, constructing: false) { Player = 1 });
        buildings.Add(new Building(BuildingType.Woodcutter, 0, 0, 0, constructing: false) { Player = 1 });

        var words = task.WordsOf(1);

        words[2 + (2 * 2)]
            .Should()
            .Be(1, because: "the woodcutter is goal 2, though the set gives its types no original code");
        Enumerable
            .Range(0, 24)
            .Sum(code => words[2 + (2 * code)])
            .Should()
            .Be(1, because: "the type beyond the original's has no goal");
    }

    [TestMethod]
    public void AGoalIsAvailableWhereItsTypeIsAnEntryThePlayersPlace()
    {
        var (task, _, _, _, _) = Task(
            catalog: CodelessCatalog(BuildingType.Woodcutter, BuildingType.Storehouse, new() { Name = "windmill" })
        );

        task.Available(2).Should().BeTrue("a content set with no original codes builds the woodcutter");
        task.Available(4).Should().BeFalse("the catalog holds no stonecutter");
        task.Available(10).Should().BeTrue("the catalog holds a storehouse, which a player's placement builds");
        task.Available(3).Should().BeFalse("the catalog holds no boat builder");
        task.Available(24).Should().BeTrue();
        task.Available(25).Should().BeTrue();
    }

    [TestMethod]
    public void AComputerPlayerCountsItsBoatBuildersAndSitesAsGoalThree()
    {
        var (task, _, buildings, _, _) = Task();
        buildings.Add(new Building(BuildingType.BoatBuilder, 0, 0, 0, constructing: false) { Player = 1 });
        buildings.Add(new Building(BuildingType.BoatBuilder, 0, 0, 0, constructing: true) { Player = 1 });

        var words = task.WordsOf(1);

        words[2 + (2 * 3)].Should().Be(1, because: "one finished boat builder");
        words[0x30 + (2 * 3)].Should().Be(1, because: "one boat builder's site");
    }

    // The words of a player whose largest need is goal 3: a settler without a job and a hammer for the worker, no boat in stock, and the goal's timer high.
    static void NeedsABoatBuilder(OpponentFields fields)
    {
        fields.Waiting[21] = 3;
        fields.Stock[16] = 1;
        fields.GoalTimers[2] = ushort.MaxValue;
    }

    [TestMethod]
    [DataRow(true, new[] { 3 }, DisplayName = "the set has the boat builder")]
    [DataRow(false, new int[0], DisplayName = "the set lacks the boat builder")]
    public void TheTaskPlacesGoalThreeWhereTheSetHasTheBoatBuilder(bool hasBoatBuilder, int[] expected)
    {
        var (task, players, _, placed, _) = Task(
            catalog: CodelessCatalog(
                hasBoatBuilder ? [BuildingType.Woodcutter, BuildingType.BoatBuilder] : [BuildingType.Woodcutter]
            )
        );
        NeedsABoatBuilder(players.FieldsOf(1)!);
        players.FieldsOf(1)!.BuildThreshold = 1000;

        task.Run(1);

        placed.Select(entry => entry.Goal).Should().Equal(expected);
    }

    public static IEnumerable<object[]> BoatBuilderNeeds =>
        EmulatorFixture
            .Load("computer-needs.txt")
            .Where(scenario =>
                scenario.Name.StartsWith("n-471401-boats", StringComparison.Ordinal)
                || scenario.Name is "n-471401-waiting-worker" or "n-471401-site-taken"
            )
            .Select(scenario => new object[] { scenario.Name });

    // The recorded words of goal 3's routine stand for the state of a game: its stock, its waiting settlers, its goal timer, and its sites.
    [TestMethod]
    [DynamicData(nameof(BoatBuilderNeeds))]
    public void TheStateOfTheGameGivesTheRecordedNeedAndPlanksWordOfGoalThree(string name)
    {
        var scenario = EmulatorFixture.Load("computer-needs.txt").Single(candidate => candidate.Name == name);
        var given = scenario
            .Command.Split(':')[2]
            .Split(';')
            .Select(item => item.Split('='))
            .ToDictionary(
                item => int.Parse(item[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                item => ushort.Parse(item[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            );
        var (task, players, buildings, _, _) = Task();
        var fields = players.FieldsOf(1)!;
        fields.Stock[8] = given.GetValueOrDefault(0x3ac);
        fields.Stock[16] = given.GetValueOrDefault(0x3bc);
        fields.Waiting[17] = given.GetValueOrDefault(0x388);
        fields.Waiting[21] = given.GetValueOrDefault(0x390);
        fields.GoalTimers[2] = given[0x406];
        for (var site = 0; site < given.GetValueOrDefault(0x36); site++)
        {
            buildings.Add(new Building(BuildingType.BoatBuilder, 0, 0, 0, constructing: true) { Player = 1 });
        }

        players.Distribution[1].TrySetWord(DistributionSetting.BoatBuilderPlanks, given[0x14a]);
        var words = task.WordsOf(1);
        BuildNeeds.Goal3(words);

        var recorded = scenario.Lines.Single();
        words[0x3d4].Should().Be(ushort.Parse(recorded["n"].Split(',')[2], NumberStyles.HexNumber));
        var written = recorded.GetValueOrDefault("d", "").Split('=') is ["14a", var word]
            ? ushort.Parse(word, NumberStyles.HexNumber)
            : given[0x14a];
        words[0x14a].Should().Be(written);
    }

    [TestMethod]
    public void GoalThreesWordReachesTheDistributionThroughACommandOfThePlayer()
    {
        List<Command> sent = [];
        var (task, players, _, _, _) = Task(sent: sent);
        var fields = players.FieldsOf(1)!;
        fields.Waiting[21] = 3;
        fields.Stock[16] = 1;

        task.Run(1);

        sent.Should()
            .ContainSingle(command => command.Kind == CommandKind.SetSetting)
            .Which.Should()
            .Match<Command>(command =>
                command.Player == 1
                && command.Setting == DistributionSetting.BoatBuilderPlanks
                && command.Word == 35000
                && command.Value == null
            );
        players
            .Distribution[1]
            .Word(DistributionSetting.BoatBuilderPlanks)
            .Should()
            .NotBe(35000, because: "the task changes no word itself");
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
        fields.MilitaryLevel = 0x88;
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
