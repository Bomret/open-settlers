using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// computer-review-storehouse.txt holds the output of the emulator verb storereview (tools/GhidraDump/emulate.py, ADR 0008): the building review 0x46aaca on
// a world with a storehouse, whose item holds the stock, switch byte, and settlers the scenario gives, and the buildings round it. The storage searches
// 0x45d3ea and 0x45d09b are recorded and skipped there with the answer the scenario gives (their own recordings are storage-searches.txt and
// settler-searches.txt); here the flag table makes the same answers. The review must leave the recorded switches, flag bits, word +0x1b2, and budget.
[TestClass]
public sealed class StorehouseReviewTests
{
    const string Recording = "computer-review-storehouse.txt";

    public static IEnumerable<object[]> Cases =>
        EmulatorFixture.Load(Recording).Select(scenario => new object[] { scenario.Name });

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    // The stable type of the original's type number the recordings write.
    static BuildingType TypeOf(int number) =>
        number switch
        {
            10 => BuildingType.Storehouse,
            11 => BuildingType.GuardHut,
            12 => BuildingType.Farm,
            21 => BuildingType.Watchtower,
            22 => BuildingType.LargeCastle,
            24 => BuildingType.Castle,
            _ => new BuildingType { Name = $"type-{number}" },
        };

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
            RingSearchesTests
                .Catalog()
                .Buildings.Select(entry =>
                    entry.Name == BuildingType.Storehouse.Name ? entry with { IsStorage = true } : entry
                ),
            []
        );

    static Building BuildingOf(string item)
    {
        var bytes = System.Convert.FromHexString(item);
        var position = bytes[0] | (bytes[1] << 8);
        var type = (bytes[4] >> 2) & 0x1f;
        var building = new Building(
            TypeOf(type),
            (position >> 2) & 31,
            position >> 8,
            bytes[6],
            constructing: (bytes[4] & 0x80) != 0
        )
        {
            Player = bytes[4] & 3,
            IsDemolishing = (bytes[5] & 0x20) != 0,
            WorkerInside = (bytes[5] & 0x40) != 0,
            Occupied = (bytes[5] & 0x10) != 0,
            EnemyDistance = bytes[5] & 3,
        };
        building.AtWork = building.Occupied;

        return building;
    }

    // The two bits the original's byte 1 holds for a switch: accepting clears both, refusing sets the low one, emptying out sets both.
    static int Bits(SwitchMode mode) =>
        mode switch
        {
            SwitchMode.Accept => 0,
            SwitchMode.Refuse => 1,
            _ => 3,
        };

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheReviewLeavesTheRecordedSwitchesAndBudgetOfAStorehouse(string name)
    {
        var scenario = EmulatorFixture.Load(Recording).Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var catalog = Catalog();
        var players = ComputerExecutorTests.Blocks([(1, 0)]);
        var table = new BuildingTable();
        var slots = arguments[2]
            .Split(';')
            .Select(item => (Slot: Hex(item.Split('=')[0]), Item: item.Split('=')[1]))
            .ToList();
        for (var slot = 0; slot <= slots.Max(item => item.Slot); slot++)
        {
            table.Add(BuildingOf(slots.Single(item => item.Slot == slot).Item));
        }

        var map = new Map(MapSize.Offered[0]);
        if (arguments[3] != "-")
        {
            foreach (var node in arguments[3].Split(';'))
            {
                var p = node.Split(',').Select(Hex).ToArray();
                ref var at = ref map.At(p[0], p[1]);
                at.Object = new MapObject { Code = (byte)(p[5] & 0x7f) };
                at.LinkTo(p[6]);
            }
        }

        // The storehouse's item and its flag (the recording's flag slot 1), as the verb stands them.
        var store = arguments[5].Split('/');
        var storages = new StorageTable(catalog);
        var item = storages.Allocate(1);
        var flags = new FlagTable { { 0, 0 }, { 1, 0 } };
        var storehouse = table.First(building => building.Type == BuildingType.Storehouse);
        item.Anchor(table.SlotOf(storehouse), 1);
        item.Place(
            store[0]
                .Split('+', System.StringSplitOptions.RemoveEmptyEntries)
                .Select(stock => stock.Split('='))
                // The item's words from +0x3a on are no stock (the outstanding slots, the engine holds none): they weigh nothing, as the recording shows.
                .Where(pair => Hex(pair[0]) <= 0x38)
                .ToDictionary(pair => new Good { Name = $"good-{(Hex(pair[0]) - 6) / 2 + 1}" }, pair => Hex(pair[1]))
        );

        var byteOne = Hex(store[1]);
        item.GoodsSwitch = (byteOne & 3) switch
        {
            0 => SwitchMode.Accept,
            1 => SwitchMode.Refuse,
            _ => SwitchMode.EmptyOut,
        };
        item.SettlersSwitch = ((byteOne >> 2) & 3) switch
        {
            0 => SwitchMode.Accept,
            1 => SwitchMode.Refuse,
            _ => SwitchMode.EmptyOut,
        };
        item.JoblessCount = (ushort)Hex(store[2]);
        var flagBytes = store[3].Split(',').Select(Hex).ToArray();
        flags[1].AcceptsSettlers = (flagBytes[0] & 0x80) != 0;
        flags[1].AcceptsGoods = (flagBytes[1] & 0x80) != 0;
        var fields = players.FieldsOf(1)!;
        players.Countdowns(1).Second = Hex(store[5]);

        var sink = new CommandSink(players, () => 0, (_, _) => false);
        var review = new BuildingReview(
            players,
            table,
            map,
            () => sink,
            new StorehouseReview(
                players,
                table,
                map,
                storages,
                flags,
                _ => store[4][0] == '+' ? 2 : -1,
                _ => store[4][1] == '+' ? 2 : -1,
                catalog,
                RingSearchesTests.Fixture
            )
        );

        fields.ReviewCursor = (ushort)Hex(arguments[1]);
        var left = review.Run(1);

        var expected = scenario.Lines.Single();
        ((ushort)left)
            .ToString("x", CultureInfo.InvariantCulture)
            .Should()
            .Be(expected["left"], because: "the budget left");
        fields
            .ReviewCursor.ToString("x", CultureInfo.InvariantCulture)
            .Should()
            .Be(expected["cursor"], because: "the cursor");
        var expectedByte = Hex(expected["b1"]);
        Bits(item.GoodsSwitch)
            .Should()
            .Be(expectedByte & 3, because: "bits 0 and 1 of the item's byte 1: the goods switch");
        Bits(item.SettlersSwitch)
            .Should()
            .Be((expectedByte >> 2) & 3, because: "bits 2 and 3 of the item's byte 1: the settlers switch");
        flags[1]
            .AcceptsSettlers.Should()
            .Be((Hex(expected["f42"]) & 0x80) != 0, because: "bit 7 of the flag's byte +0x42");
        flags[1]
            .AcceptsGoods.Should()
            .Be((Hex(expected["f44"]) & 0x80) != 0, because: "bit 7 of the flag's byte +0x44");
        players
            .Countdowns(1)
            .Second.ToString("x", CultureInfo.InvariantCulture)
            .Should()
            .Be(expected["c"], because: "the word +0x1b2");
    }
}
