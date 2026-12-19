using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The storage branch of Building_Remove (0x4617fd, docs/rules/storehouse.md, "The take-down") over a storehouse, whichever way it goes: the click, the
// computer's take-down (Removal.TakeDown), the capture's sweep, and a lost node. The tables are made up. The castle stands at 15,5 with its flag at
// 16,6; a row of flags at 18,6, 20,6, and 22,6 is joined by roads east, and the storehouse stands at 21,5 with its flag at 22,6 (slot 3). The values of the
// original's take-down are in the recordings of src/Adapters.Tests/storehouse-takedowns.txt (StorehouseTakeDownRecordingTests).
[TestClass]
public sealed class StorehouseTakeDownTests
{
    const int StoreX = 21;
    const int StoreY = 5;

    static Game World()
    {
        // The object classes of the original's table: the flag 3, code 2 4, the storehouse (code 3, the large hut) 5, and the castle (code 4) 6, so that
        // only the castle guard of the click refuses the castle.
        var game = GameBench.Create(
            ConstructionTables.Tables(stepTime: 100, largeBuildingClass: 5, objectSizes: [0, 3, 4, 5, 6]),
            GameBench.Flat()
        );
        GameBench.Apply(game, CommandKind.PlaceCastle, 15, 5).Should().BeTrue();
        foreach (var x in new[] { 18, 20, 22 })
        {
            GameBench.Apply(game, CommandKind.PlaceFlag, x, 6).Should().BeTrue();
        }

        foreach (var x in new[] { 16, 18, 20 })
        {
            GameBench.Apply(game, CommandKind.BuildRoad, x, 6, [0, 0]).Should().BeTrue();
        }

        GameBench.Run(game, 600);

        return game;
    }

    // The storehouse at 21,5, run until its keeper has marked the flag as a storage's.
    static (Building Building, StorageItem Item) Storehouse(Game game)
    {
        game.PlaceFinishedBuilding(BuildingType.Storehouse, StoreX, StoreY).Should().BeTrue();
        var building = game.Buildings.Single(candidate => candidate.Type == BuildingType.Storehouse);
        for (var tick = 0; tick < 3000 && !game.Flags[building.Flag].IsStorage; tick++)
        {
            game.Tick();
        }

        game.Flags[building.Flag].IsStorage.Should().BeTrue(because: "the keeper arrived");

        return (building, game.Storages.OfBuilding(SlotOf(game, building))!);
    }

    static int SlotOf(Game game, Building building) => game.Buildings.ToList().IndexOf(building);

    // The table's count falls past the free slots at its end, so a freed slot there is no slot any more.
    static bool IsFree(Game game, int slot) =>
        slot >= game.Settlers.Count || ((SettlerTable)game.Settlers).IsFree(slot);

    // A settler of the job that waits in the item (state 1), on the building's node.
    static int Waits(Game game, StorageItem item, Job job) =>
        ((SettlerTable)game.Settlers).Add(
            new Settler(job, 0, StoreX, StoreY, 0, new WaitsInCastle { Storage = item.Slot })
        );

    [TestMethod]
    public void TheClickOnAnOwnStorehouseIsOfferedAndTheClickOnTheCastleRefused()
    {
        var game = World();
        Storehouse(game);

        game.Removal.ClickClass(StoreX, StoreY).Should().Be(3, because: "a storehouse that stands");
        game.Removal.CommandAt(StoreX, StoreY).Should().Be(CommandKind.RemoveBuilding);
        game.Removal.ClickClass(15, 5).Should().Be(0, because: "the castle");
        game.Removal.CommandAt(15, 5).Should().BeNull();
    }

    [TestMethod]
    public void ATakenDownStorehouseLosesItsStockAndItsItemAndTheGoldLeavesTheTotal()
    {
        var game = World();
        var (building, item) = Storehouse(game);
        item.Add(Good.Log, 7);
        item.Add(Good.Gold, 3);
        item.Add(Good.GoldOre, 2);
        game.Map.Resource1Total = 50;

        game.Removal.RemoveBuildingAt(StoreX, StoreY).Should().BeTrue();

        game.Storages.OfBuilding(SlotOf(game, building)).Should().BeNull(because: "the item is freed");
        game.Storages.IsUsed(item.Slot).Should().BeFalse();
        game.Map.Resource1Total.Should().Be(45, because: "the stock's gold and gold ore are lost");
        game.Flags[building.Flag].IsStorage.Should().BeFalse();
    }

    [TestMethod]
    public void ANewStorehouseThatTakesTheFreedItemHoldsNothingOfTheOldOne()
    {
        var game = World();
        var (_, item) = Storehouse(game);
        item.Add(Good.Log, 7);
        var slot = item.Slot;
        Waits(game, item, new Woodcutter());
        game.Removal.RemoveBuildingAt(StoreX, StoreY).Should().BeTrue();

        var fresh = game.Storages.Allocate(0);

        fresh.Slot.Should().Be(slot, because: "the freed slot is used again");
        fresh.Count(Good.Log).Should().Be(0);
        fresh.Waiting(new Woodcutter()).Should().Be(0);
        fresh.BuildingSlot.Should().Be(-1);
    }

    [TestMethod]
    public void TheFirstTwelveSettlersInsideEscapeAndTheRestAreFreedAndAFreedKnightLowersTheStrength()
    {
        var game = World();
        var (_, item) = Storehouse(game);
        var inside = Enumerable.Range(0, 12).Select(_ => Waits(game, item, new Woodcutter())).ToList();
        var knight = Waits(game, item, new Knight(0));
        var veteran = Waits(game, item, new Knight(2));
        var miner = Waits(game, item, new Jobless());
        game.Players.Strength[0] = 100;
        game.Players.KnightsAt[0][0] = 5;
        game.Players.KnightsAt[0][2] = 3;

        game.Removal.RemoveBuildingAt(StoreX, StoreY).Should().BeTrue();

        inside
            .Should()
            .AllSatisfy(slot =>
                game.Settlers[slot].Activity.Should().BeOfType<ClaimsHomeNode>(because: "the first twelve leave")
            );
        IsFree(game, knight).Should().BeTrue();
        IsFree(game, veteran).Should().BeTrue();
        IsFree(game, miner).Should().BeTrue();
        game.Players.Strength[0].Should().Be(95, because: "a level 0 knight weighs 1 and a level 2 knight 4");
        game.Players.KnightsAt[0][0].Should().Be(4);
        game.Players.KnightsAt[0][2].Should().Be(2);
    }

    // The take-downs of src/Adapters.Tests/storehouse-takedowns.txt (the emulator verb capture with down@0=3/2 and the setting stores, docs/rules/storehouse.md):
    // the settlers inside as their job numbers in slot order, the first of the line's "start down" without the keeper; the slots the line "down" frees
    // (freed=) as indexes into that list; the owner's strength before and after. A knight (job 22 to 26) takes 1 shifted left by its level off it.
    [TestMethod]
    [DataRow(
        "down-store-few",
        new[] { 21, 21, 0, 0, 0, 24 },
        new int[0],
        7,
        7,
        new[] { 3, 0, 1, 0, 0 },
        new[] { 3, 0, 1, 0, 0 }
    )]
    [DataRow(
        "down-store-many",
        new[] { 0, 0, 0, 0, 0, 0, 21, 21, 21, 22, 22, 22, 22, 25, 25 },
        new[] { 12, 13, 14 },
        23,
        6,
        new[] { 7, 0, 0, 2, 0 },
        new[] { 6, 0, 0, 0, 0 }
    )]
    public void ARecordedTakeDownEscapesAndFreesTheSettlersAsTheOriginalDoes(
        string scenario,
        int[] jobs,
        int[] freed,
        int before,
        int after,
        int[] knightsBefore,
        int[] knightsAfter
    )
    {
        var game = World();
        var (_, item) = Storehouse(game);
        var slots = jobs.Select(code => Waits(game, item, Job.Of(code))).ToList();
        game.Players.Strength[0] = before;
        // The counts of the knights' jobs 22 to 26 of the line "start down" (the owner's whole count, the settlers elsewhere included).
        for (var level = 0; level < knightsBefore.Length; level++)
        {
            game.Players.KnightsAt[0][level] = knightsBefore[level];
        }

        game.Removal.RemoveBuildingAt(StoreX, StoreY).Should().BeTrue();

        foreach (var (slot, index) in slots.Select((slot, index) => (slot, index)))
        {
            IsFree(game, slot)
                .Should()
                .Be(freed.Contains(index), because: $"{scenario}: the settler {index} of the node");
            if (!freed.Contains(index))
            {
                game.Settlers[slot].Activity.Should().BeOfType<ClaimsHomeNode>(because: $"{scenario}: it leaves");
            }
        }

        game.Players.Strength[0].Should().Be(after, because: $"{scenario}: the strength after the take-down");
        for (var level = 0; level < knightsAfter.Length; level++)
        {
            game.Players.KnightsAt[0][level]
                .Should()
                .Be(
                    knightsAfter[level],
                    because: $"{scenario}: the count of the level {level} knights after the take-down"
                );
        }
    }

    [TestMethod]
    public void TheKeeperLosesTheStorageJobAndGoesHome()
    {
        var game = World();
        var (building, _) = Storehouse(game);
        var keeper = building.Worker;
        game.Settlers[keeper].Job.Should().BeOfType<CastleSettler>(because: "the keeper runs the storage");

        game.Removal.RemoveBuildingAt(StoreX, StoreY).Should().BeTrue();

        game.Settlers[keeper].Job.Should().BeOfType<Carrier>();
        game.Settlers[keeper]
            .Activity.Should()
            .Match(activity => activity is ClaimsHomeNode || activity is SearchesHome);
    }

    [TestMethod]
    public void AStorehouseThatFallsWithItsLandIsTakenDownAsTheClickTakesItDown()
    {
        var game = World();
        var (building, item) = Storehouse(game);
        item.Add(Good.Log, 7);
        var waiting = Waits(game, item, new Knight(1));
        game.Players.Strength[0] = 10;
        game.Players.KnightsAt[0][1] = 1;

        game.Removal.TakeDownLostNode(StoreX, StoreY);

        building.IsDemolishing.Should().BeTrue();
        game.Storages.OfBuilding(SlotOf(game, building)).Should().BeNull();
        game.Settlers[waiting].Activity.Should().BeOfType<ClaimsHomeNode>();
        game.Players.Strength[0].Should().Be(10, because: "a settler that escapes stays a knight");
        game.Players.KnightsAt[0][1].Should().Be(1);
    }

    [TestMethod]
    public void AStorehouseInTheSweepOfACaptureIsTakenDownWhoseverItIs()
    {
        var game = World();
        var (building, item) = Storehouse(game);
        item.Add(Good.Log, 7);
        item.Add(Good.Gold, 2);
        game.Map.Resource1Total = 50;
        foreach (var _ in Enumerable.Range(0, 12))
        {
            Waits(game, item, new Woodcutter());
        }

        var freed = Waits(game, item, new Jobless());
        var freedKnight = Waits(game, item, new Knight(2));
        game.Players.Strength[0] = 10;
        game.Players.KnightsAt[0][2] = 1;
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, 19, 5).Should().BeTrue();
        var hut = game.Buildings.Single(candidate => candidate.Type == BuildingType.Woodcutter);

        game.Removal.HandOver(hut, 1);

        building.IsDemolishing.Should().BeTrue(because: "the building lies within two nodes of the captured one");
        game.Storages.OfBuilding(SlotOf(game, building)).Should().BeNull();
        IsFree(game, freed)
            .Should()
            .BeTrue(because: "the thirteenth settler of the node, the fourteenth with the keeper, is freed");
        IsFree(game, freedKnight).Should().BeTrue();
        game.Players.Strength[0].Should().Be(6, because: "the freed level 2 knight weighs 4");
        game.Players.KnightsAt[0][2].Should().Be(0);
        game.Map.Resource1Total.Should().Be(48, because: "the stock's gold is lost");
    }

    [TestMethod]
    public void TheComputersTakeDownOfAStorehouseFreesItsItemAndItsSettlers()
    {
        var game = World();
        var (building, item) = Storehouse(game);
        item.Add(Good.Log, 7);
        var waiting = Waits(game, item, new Knight(0));
        game.Players.Strength[0] = 10;
        game.Players.KnightsAt[0][0] = 1;

        game.Removal.TakeDown(building);

        building.IsDemolishing.Should().BeTrue();
        game.Storages.OfBuilding(SlotOf(game, building)).Should().BeNull(because: "the item is freed");
        game.Settlers[waiting].Activity.Should().BeOfType<ClaimsHomeNode>();
    }

    [TestMethod]
    public void AGoodBoundForTheStorehousesFlagLosesItsDestinationWhenTheStorehouseIsTakenDown()
    {
        var game = World();
        var (building, _) = Storehouse(game);
        var holder = game.Flags.Single(flag => flag.X == 20 && flag.Y == 6);
        holder.Places[0].Lay(Good.Log, building.Flag, null);

        game.Removal.RemoveBuildingAt(StoreX, StoreY).Should().BeTrue();

        holder.Places[0].Good.Should().Be(Good.Log, because: "the good stays on its flag");
        holder.Places[0].Destination.Should().BeNull(because: "ReleaseGoodsFor sends it elsewhere");
    }
}
