using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// computer-census.txt holds the output of the emulator verb census (tools/GhidraDump/emulate.py, ADR 0008): the census task 0x474265 on a world of
// buildings, settlers, and storages written as the original's items. The census must leave the recorded words in the statistics. computer-decay.txt
// holds the verb decay: the threshold decay 0x42a74a on the goal timers of four player blocks.
[TestClass]
public sealed class ComputerCensusTests
{
    static List<EmulatorFixture.Scenario> Load(string fixture) => EmulatorFixture.Load(fixture);

    public static IEnumerable<object[]> CensusCases =>
        Load("computer-census.txt").Select(scenario => new object[] { scenario.Name });

    public static IEnumerable<object[]> DecayCases =>
        Load("computer-decay.txt").Select(scenario => new object[] { scenario.Name });

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    static byte[] Bytes(string hex) => System.Convert.FromHexString(hex);

    static ContentCatalog Catalog() =>
        new(
            Enumerable
                .Range(1, 26)
                .Select(code => new GoodEntry
                {
                    Name = $"good-{code}",
                    Counter = FillCounter.Low,
                    HandoverCounter = FillCounter.Low,
                    CountsAgainstResource1 = false,
                    TransportRank = code,
                    PushOutResidue = 0,
                }),
            RingSearchesTests.Catalog().Buildings,
            []
        );

    static Building BuildingOf(string item)
    {
        var bytes = Bytes(item);
        var type = bytes[4] >> 2;
        var building = new Building(RingSearchesTests.TypeOf(type & 0x1f), 0, 0, 0, constructing: (type & 0x20) != 0)
        {
            Player = bytes[4] & 3,
            FillLow = bytes[8],
            FillHigh = bytes[9],
        };
        if (building.Constructing)
        {
            building.Site = new BuildingSite
            {
                Planks = bytes[16],
                Stones = bytes[17],
                TargetHeight = 0,
            };
        }

        return building;
    }

    [TestMethod]
    [DynamicData(nameof(CensusCases))]
    public void TheCensusLeavesTheRecordedStatistics(string name)
    {
        var scenario = Load("computer-census.txt").Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var catalog = Catalog();
        var players = ComputerExecutorTests.Blocks([(1, 0)]);
        var buildings = new BuildingTable();
        if (arguments[1] != "-")
        {
            foreach (var item in arguments[1].Split(';'))
            {
                buildings.Add(BuildingOf(item.Split('=')[1]));
            }
        }

        var settlers = new SettlerTable { Capacity = 64 };
        if (arguments[2] != "-")
        {
            foreach (var item in arguments[2].Split(';'))
            {
                var bytes = Bytes(item.Split('=')[1]);
                settlers.Add(
                    new Settler(
                        Job.Of(bytes[0] >> 2),
                        bytes[0] & 3,
                        0,
                        0,
                        0,
                        bytes[10] == 1 ? new WaitsInCastle() : new BuildsCastle()
                    )
                );
            }
        }

        var storages = new StorageTable(catalog);
        var stock = new Dictionary<int, int[]>();
        if (arguments[3] != "-")
        {
            foreach (var item in arguments[3].Split(';'))
            {
                var parts = item.Split('=')[1].Split('-');
                var player = Hex(parts[0]);
                var words = parts[1].Split(',').Select(Hex).ToArray();
                stock[player] = stock.TryGetValue(player, out var sum) ? [.. sum.Zip(words, (a, b) => a + b)] : words;
            }
        }

        foreach (var (player, words) in stock)
        {
            storages
                .Of(player)
                .Place(
                    new Castle
                    {
                        X = 3,
                        Y = 3,
                        Height = 1,
                    },
                    words
                        .Select((count, entry) => (Good: new Good { Name = $"good-{entry + 1}" }, count))
                        .ToDictionary(pair => pair.Good, pair => pair.count)
                );
        }

        var owed = arguments[4].Split(',').Select(Hex).ToArray();
        players.Emergency(1).OwedPlanks = owed[0];
        players.Emergency(1).OwedStones = owed[1];
        var fields = players.FieldsOf(1)!;
        fields.PlankSum = 0x100;
        fields.StoneSum = 0xfffe;

        new Census(players, buildings, settlers, storages, catalog, RingSearchesTests.Fixture).Run(1);

        var expected = scenario.Lines.Single();
        string Words(IEnumerable<ushort> words) =>
            string.Join(",", words.Select(word => word.ToString("x", CultureInfo.InvariantCulture)));
        Words(fields.Ratios).Should().Be(expected["a"], because: "the ratios of the buildings (+0x33c)");
        Words(fields.Waiting).Should().Be(expected["w"], because: "the waiting settlers by job (+0x366)");
        Words(fields.Stock).Should().Be(expected["s"], because: "the stock by entry (+0x39c)");
        Words([fields.PlankSum, fields.StoneSum])
            .Should()
            .Be(expected["o"], because: "the oddity's words (+0x3de, +0x3e2)");
    }

    [TestMethod]
    public void TheCensusChangesNothingOutsideTheOpponentsStatistics()
    {
        var players = ComputerExecutorTests.Blocks([(1, 0)]);
        var buildings = new BuildingTable { BuildingOf("00000000" + "0d00000023" + "00000000000000000000") };
        var catalog = Catalog();
        var settlers = new SettlerTable { Capacity = 8 };
        var storages = new StorageTable(catalog);
        var other = players.FieldsOf(1)!;
        other.GoalTimers[0] = 5;
        other.Sites.All[0].Entries[0].Mark = 1;

        new Census(players, buildings, settlers, storages, catalog, RingSearchesTests.Fixture).Run(1);

        other.GoalTimers[0].Should().Be(5);
        other.Sites.All[0].Entries[0].Mark.Should().Be(1);
        buildings[0].FillLow.Should().Be(0x23);
        players.ExecutorState[1].Should().Be(0);
    }

    [TestMethod]
    [DynamicData(nameof(DecayCases))]
    public void TheThresholdDecayLeavesTheRecordedGoalTimersOfAComputerPlayerAndTouchesNoOther(string name)
    {
        var scenario = Load("computer-decay.txt").Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var elapsed = Hex(arguments[1]);
        var blocks = arguments[2].Split(';').Select(block => block.Split('/')).ToArray();
        var recorded = scenario.Lines.Single();
        for (var player = 0; player < 4; player++)
        {
            // The original's routine acts on a block with bits 7 and 6 of byte 2 set, a computer player; the others keep their words.
            var computer = (Hex(blocks[player][0]) & 0xc0) == 0xc0;
            var timers = blocks[player][3].Split(',').Select(Hex).ToArray();
            var fields = new OpponentFields();
            for (var timer = 0; timer < timers.Length; timer++)
            {
                fields.GoalTimers[timer] = (ushort)timers[timer];
            }

            if (blocks[player].Length > 4)
            {
                fields.BuildThreshold = (ushort)Hex(blocks[player][4]);
            }

            if (computer)
            {
                GoalTimers.Decay(fields, elapsed, (uint)Hex(blocks[player][1]), (uint)Hex(blocks[player][2]));
            }

            fields
                .GoalTimers.Select(timer => (int)timer)
                .Should()
                .Equal(recorded[$"t{player}"].Split(',').Select(Hex), because: $"player {player}'s timers");
            if (recorded.TryGetValue($"b{player}", out var threshold))
            {
                // The word +0x1b8 falls by the elapsed units to 0 (0x42a7e8) and is refilled from the owned nodes +0x112 and the weight counter +0x116 (0x42a801 to 0x42a860).
                fields.BuildThreshold.Should().Be((ushort)Hex(threshold), because: $"player {player}'s threshold");
            }
        }
    }

    [TestMethod]
    public void TheDecayOfAGameRunsOnlyForComputerPlayersWithTheUnitsSinceTheLastDecay()
    {
        var players = ComputerExecutorTests.Blocks([(1, 0)]);

        players.DecayGoalTimers(392, _ => 0);
        players.DecayGoalTimers(784, _ => 0);

        players.FieldsOf(1)!.GoalTimers[0].Should().Be(98);
        players.FieldsOf(1)!.GoalTimers[10].Should().Be(1568);
        players.FieldsOf(0).Should().BeNull();
    }
}
