using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Transport;

// The flag table and the road network are typed Domain state (ADR 0013): a flag's slot is its position in the table, a
// freed slot is reused before the table grows, and the table holds as many flags as the original's.
[TestClass]
public sealed class FlagTableTests
{
    [TestMethod]
    public void AFlagTakesTheEndOfTheTableAndKeepsItsNode()
    {
        var table = new FlagTable();

        var slot = table.Add(4, 5);

        slot.Should().Be(0);
        (((int, int))((table[0].X, table[0].Y))).Should().Be((4, 5));
        table[0].IsFree.Should().BeFalse();
    }

    [TestMethod]
    public void TheSlotOfANodeIsFoundAndAFreedFlagsNodeHasNone()
    {
        var table = new FlagTable
        {
            { 1, 1 },
            { 2, 2 },
            { 3, 3 },
        };
        table.Free(1);

        table.SlotAt(3, 3).Should().Be(2);
        table.SlotAt(2, 2).Should().Be(-1);
        table.SlotAt(9, 9).Should().Be(-1);
    }

    [TestMethod]
    public void AFreedSlotInTheMiddleStaysAndTheNextFlagTakesIt()
    {
        var table = new FlagTable
        {
            { 1, 1 },
            { 2, 2 },
            { 3, 3 },
        };

        table.Free(1);

        table.Count.Should().Be(3);
        table[1].IsFree.Should().BeTrue();
        table.Add(9, 9).Should().Be(1);
        (((int, int))((table[1].X, table[1].Y))).Should().Be((9, 9));
    }

    [TestMethod]
    public void TheCountFallsPastTheFreeSlotsAtTheEnd()
    {
        var table = new FlagTable
        {
            { 1, 1 },
            { 2, 2 },
            { 3, 3 },
        };
        table.Free(1);

        table.Free(2);

        table.Count.Should().Be(1);
    }

    // The original's table has 16391 slots at the memory class 8 of a normal start and gives the first to a dummy; the emulator's
    // allocator takes the slot 16390 and refuses the next (the verb flaglimit:4194304:1, docs/rules/item-tables.md).
    [TestMethod]
    public void ATableOf16390FlagsIsFullAndOneWithAFreeSlotIsNot()
    {
        var table = new FlagTable();
        for (var i = 0; i < 16389; i++)
        {
            table.Add(i, 0);
        }

        table.IsFull.Should().BeFalse(because: "the last slot is free");

        table.Add(16389, 0).Should().Be(16389);

        table.IsFull.Should().BeTrue();

        table.Free(7);

        table.IsFull.Should().BeFalse();
    }

    [TestMethod]
    public void TheRoadNetworkFindsTheRoadThatLeavesAFlagAndItsFarEnd()
    {
        var network = new RoadNetwork();
        var road = new Road
        {
            FromSlot = 0,
            FromDirection = 3,
            ToSlot = 2,
            ToDirection = 0,
            Directions = [3, 3],
            Water = false,
        };
        network.Add(road);

        network.RoadAt(0, 3).Should().BeSameAs(road);
        network.RoadAt(2, 0).Should().BeSameAs(road);
        network.RoadAt(0, 0).Should().BeNull();
        RoadNetwork.FarEnd(road, 0, 3).Should().Be((2, 0));
        RoadNetwork.FarEnd(road, 2, 0).Should().Be((0, 3));
        network.FlagNeighbour(0, 3).Should().Be(2);
        network.FlagNeighbour(0, 4).Should().Be(-1);
    }

    [TestMethod]
    public void TheRoadNetworkListsItsRoadsInTheOrderTheyWereAddedAndForgetsARemovedOne()
    {
        var network = new RoadNetwork();
        var first = new Road
        {
            FromSlot = 0,
            FromDirection = 3,
            ToSlot = 1,
            ToDirection = 0,
            Directions = [3],
            Water = false,
        };
        var second = new Road
        {
            FromSlot = 1,
            FromDirection = 1,
            ToSlot = 2,
            ToDirection = 4,
            Directions = [1],
            Water = false,
        };
        network.Add(first);
        network.Add(second);

        network.Remove(first);

        network.Roads.ToArray().Should().Equal([second]);
    }
}
