using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The storage table (ADR 0027, docs/rules/item-tables.md): every storage of the game is an item of one ordered table; a new item takes the
// first free slot and a freed slot is used again; a waiting settler is listed in the item its activity names.
[TestClass]
public sealed class StorageTableTests
{
    [TestMethod]
    public void AFreedSlotIsTakenAgainByTheNextItemAndHoldsNoWaitingSettler()
    {
        var table = new StorageTable(TestCatalog.Default);
        table.Allocate(0);
        var second = table.Allocate(1);
        table.Allocate(0);
        second.Entry(new Woodcutter()) = 5;

        table.Free(second.Slot);
        var again = table.Allocate(2);

        again.Slot.Should().Be(1);
        table[1].Should().BeSameAs(again);
        again
            .Waiting(new Woodcutter())
            .Should()
            .Be(0, because: "a settler that waited in the freed item is in no list");
        table.OfPlayer(1).Should().BeEmpty();
        table.OfPlayer(2).Should().Equal(again);
    }

    [TestMethod]
    public void TheCountFallsPastTheFreeSlotsAtTheEndOfTheTable()
    {
        var table = new StorageTable(TestCatalog.Default);
        table.Allocate(0);
        table.Allocate(0);

        table.Free(1);

        table.Count.Should().Be(1);
        table.NextSlot.Should().Be(1);
    }

    [TestMethod]
    public void AWaitingSettlerIsListedInTheItemItsActivityNamesAndNotInThePlayersFirstItem()
    {
        var game = GameBench.Create(MadeProgram.MadeTables(), GameBench.Flat());
        game.Storages.Allocate(0);
        game.Storages.Allocate(0);
        var settlers = (SettlerTable)game.Settlers;
        settlers.Add(new Settler(new Jobless(), 0, 0, 0, 0, new RawState { StateCode = 0 }));
        var slot = settlers.Add(new Settler(new Woodcutter(), 0, 0, 0, 0, new WaitsInCastle { Storage = 1 }));

        for (var tick = 0; tick < 100 && game.Storages[1].Waiting(new Woodcutter()) == 0; tick++)
        {
            game.Tick();
        }

        game.Storages[1].Waiting(new Woodcutter()).Should().Be(slot);
        game.Storages[0].Waiting(new Woodcutter()).Should().Be(0);
    }

    [TestMethod]
    public void TheTableIsFullWhereTheNextSlotLiesAtTheLimitAndAFreedSlotMakesRoom()
    {
        var table = new StorageTable(TestCatalog.Default) { Limit = 2 };
        table.IsFull.Should().BeFalse();
        table.Allocate(0);
        var second = table.Allocate(0);

        table.IsFull.Should().BeTrue(because: "the next slot is the limit");

        table.Free(second.Slot);

        table.IsFull.Should().BeFalse();
    }

    [TestMethod]
    public void TheItemOfABuildingIsTheOneAnchoredToItsSlotAndNullForNone()
    {
        var table = new StorageTable(TestCatalog.Default);
        table.Allocate(0).Anchor(4, 7);
        var other = table.Allocate(1);
        other.Anchor(9, 12);

        table.OfBuilding(9).Should().BeSameAs(other);
        table.OfBuilding(5).Should().BeNull();
    }
}
