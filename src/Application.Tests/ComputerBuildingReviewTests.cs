using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// computer-review.txt holds the output of the emulator verb review (tools/GhidraDump/emulate.py, ADR 0008): the building review task 0x46aaca on a world of
// buildings and map nodes written as the original's bytes. The review must leave the recorded cursor and budget and take down the recorded buildings.
[TestClass]
public sealed class ComputerBuildingReviewTests
{
    static List<EmulatorFixture.Scenario> Load() => EmulatorFixture.Load("computer-review.txt");

    static IEnumerable<object[]> Cases(params string[] prefixes) =>
        Load()
            .Where(scenario =>
                prefixes.Any(prefix => scenario.Name.StartsWith(prefix, System.StringComparison.Ordinal))
            )
            .Select(scenario => new object[] { scenario.Name });

    public static IEnumerable<object[]> LoopCases =>
        Cases("wc-", "sc-", "person", "site-", "burning-", "free-slot", "cursor-", "useful-");

    public static IEnumerable<object[]> SearchCases => Cases("fisher-", "mine", "forester-");

    public static IEnumerable<object[]> FarmCases => Cases("farm-");

    public static IEnumerable<object[]> StorehouseCases => Cases("storehouse-");

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    static Building BuildingOf(string item)
    {
        var bytes = System.Convert.FromHexString(item);
        var position = bytes[0] | (bytes[1] << 8);
        var type = (bytes[4] >> 2) & 0x1f;
        return new Building(
            new BuildingType { Name = $"type-{type}" },
            (position >> 2) & 31,
            position >> 8,
            bytes[6],
            constructing: (bytes[4] & 0x80) != 0
        )
        {
            Player = bytes[4] & 3,
            IsDemolishing = (bytes[5] & 0x20) != 0,
            WorkerInside = (bytes[5] & 0x40) != 0,
        };
    }

    // Runs the review on the scenario's world and checks the recorded cursor, budget, and take-downs.
    static void Check(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var players = ComputerExecutorTests.Blocks([(1, 0)]);
        var table = new BuildingTable();
        var slots = arguments[2]
            .Split(';')
            .Select(item => (Slot: Hex(item.Split('=')[0]), Item: item.Split('=')[1]))
            .ToList();
        for (var slot = 0; slot <= slots.Max(item => item.Slot); slot++)
        {
            var given = slots.Where(item => item.Slot == slot).ToList();
            table.Add(given.Count > 0 ? BuildingOf(given[0].Item) : BuildingOf("0000000009000000"));
        }

        // A slot the scenario does not write is free: the table keeps it where a building follows it.
        for (var slot = 0; slot < slots.Max(item => item.Slot); slot++)
        {
            if (slots.All(item => item.Slot != slot))
            {
                table.Free(slot);
            }
        }

        var map = new Map(MapSize.Offered[0]);
        if (arguments[3] != "-")
        {
            foreach (var node in arguments[3].Split(';'))
            {
                var p = node.Split(',').Select(Hex).ToArray();
                ref var at = ref map.At(p[0], p[1]);
                at.Roads = new RoadSet { Bits = (byte)(p[2] & 0x3f) };
                at.LakeMark = (p[2] & 0x40) != 0;
                at.FlagMark = (p[2] & 0x80) != 0;
                at.Upper = new Terrain { Code = p[4] >> 4 };
                at.Lower = new Terrain { Code = p[4] & 15 };
                at.Object = new MapObject { Code = (byte)(p[5] & 0x7f) };
                at.WaterTriangle = (p[5] & 0x80) != 0;
                at.LakeDetail = p[6];
            }
        }

        var words = arguments[4].Split(',').Select(Hex).ToArray();
        var fields = players.FieldsOf(1)!;
        for (var entry = 0; entry < 6; entry++)
        {
            fields.Stock[entry] = (ushort)words[1 + entry];
        }

        fields.ReviewCursor = (ushort)Hex(arguments[1]);
        var removed = new List<string>();
        var causes = new List<string>();
        var sink = new CommandSink(
            players,
            () => 0,
            (command, cause) =>
            {
                removed.Add($"{command.X},{command.Y}");
                causes.Add(cause);
                return command.Kind == CommandKind.RemoveBuilding && command.Player == 1;
            }
        );

        var left = new BuildingReview(players, table, map, RingSearchesTests.Catalog(), () => sink).Run(1);

        var expected = scenario.Lines.Single();
        fields
            .ReviewCursor.ToString("x", CultureInfo.InvariantCulture)
            .Should()
            .Be(expected["cursor"], because: "the cursor (+0x19a)");
        ((ushort)left)
            .ToString("x", CultureInfo.InvariantCulture)
            .Should()
            .Be(expected["left"], because: "the budget left");
        (removed.Count == 0 ? "-" : string.Join(";", removed)).Should().Be(expected["rm"], because: "the take-downs");
        causes.Should().OnlyContain(cause => cause == BuildingReview.Name);
    }

    [TestMethod]
    [DynamicData(nameof(LoopCases))]
    public void TheReviewWalksTheBuildingsAndTakesDownAWoodcutterOrStonecutterWithNothingToWorkAsTheOriginalDoes(
        string name
    ) => Check(name);

    [TestMethod]
    [DynamicData(nameof(SearchCases))]
    public void TheReviewTakesDownAFisherMineOrForesterWithNothingToWorkAsTheOriginalDoes(string name) => Check(name);

    [TestMethod]
    [DynamicData(nameof(FarmCases))]
    public void TheReviewTakesDownTheFarmsThatTheFoodStockDoesNotFeedAsTheOriginalDoes(string name) => Check(name);

    [TestMethod]
    [DynamicData(nameof(StorehouseCases))]
    public void TheReviewSpendsItsBudgetOnAStorehouseWithAWorkerAsTheOriginalDoes(string name) => Check(name);
}
