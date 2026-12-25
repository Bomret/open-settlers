using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Buildings;

// The storage branch of Building_Remove (0x4617fd, docs/rules/storehouse.md, "The take-down") over a storehouse, whichever way it goes: the click, the
// computer's take-down (Removal.TakeDown), the capture's sweep, and a lost node, and over the castle, which its capture takes down. The tables are made up. The castle stands at 15,5 with its flag at
// 16,6; a row of flags at 18,6, 20,6, and 22,6 is joined by roads east, and the storehouse stands at 21,5 with its flag at 22,6 (slot 3). The values of the
// original's take-down are in the recordings of src/Adapters.Tests/Buildings/storehouse-takedowns.txt, replayed by ARecordedTakeDownLosesTheStockAndEscapesAndFreesTheSettlersAsTheOriginalDoes.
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
    public void ATakenDownStorehouseLosesItsStockAndItsItem()
    {
        var game = World();
        var (building, item) = Storehouse(game);
        item.Add(Good.Log, 7);

        game.Removal.RemoveBuildingAt(StoreX, StoreY).Should().BeTrue();

        game.Storages.OfBuilding(SlotOf(game, building)).Should().BeNull(because: "the item is freed");
        game.Storages.IsUsed(item.Slot).Should().BeFalse();
        game.Flags[building.Flag].IsStorage.Should().BeFalse();
    }

    // A building site at the flag of the row 6, each fill byte counting two goods on their way to it.
    static Building Site(Game game, int flagX)
    {
        var flag = game.Flags.SlotAt(flagX, 6);
        var site = new Building(BuildingType.Woodcutter, flagX - 1, 5, flag, constructing: true)
        {
            FillLow = 2,
            FillHigh = 2,
        };
        ((BuildingTable)game.Buildings).Add(site);

        return site;
    }

    static OutstandingSlot Bound(Good good, Building site) => new() { Good = good, Destination = site.Flag };

    // The storage of a row: the storehouse, or the castle. The castle's row stands an occupied guard hut at 21,5, which keeps the land of the sites
    // when the castle's claim goes, so the sites stand on.
    static (Building Building, StorageItem Item) Storage(Game game, bool castle)
    {
        if (!castle)
        {
            return Storehouse(game);
        }

        game.PlaceFinishedBuilding(BuildingType.GuardHut, StoreX, StoreY).Should().BeTrue();
        game.Buildings.Single(building => building.Type == BuildingType.GuardHut).Occupied = true;

        return (game.Buildings.Single(building => building.Type == BuildingType.Castle), game.CastleStock);
    }

    // The storage goes: the storehouse by the click, the castle, which the click refuses, as its capture takes it down.
    static void GoesDown(Game game, Building building)
    {
        if (building.Type == BuildingType.Castle)
        {
            game.Removal.TakeDown(building);
        }
        else
        {
            game.Removal.RemoveBuildingAt(building.X, building.Y).Should().BeTrue();
        }

        building.IsDemolishing.Should().BeTrue();
    }

    [TestMethod]
    [DataRow(false, DisplayName = "a storehouse")]
    [DataRow(true, DisplayName = "the castle")]
    public void ATakenDownStorageCountsTheGoodsOfItsSlotsLostTowardTheirSites(bool castle)
    {
        var game = World();
        var (building, item) = Storage(game, castle);
        var (first, second) = (Site(game, 18), Site(game, 20));
        item.FirstOutstanding = Bound(Good.Plank, first);
        item.SecondOutstanding = Bound(Good.Stone, second);

        GoesDown(game, building);

        (first.FillLow, first.FillHigh).Should().Be((1, 2), because: "the plank of the first slot is lost");
        (second.FillLow, second.FillHigh).Should().Be((2, 1), because: "the stone of the second slot is lost");
    }

    [TestMethod]
    [DataRow(false, DisplayName = "a storehouse")]
    [DataRow(true, DisplayName = "the castle")]
    public void AGoodOfAFreeSlotCountsNothingLost(bool castle)
    {
        var game = World();
        var (building, item) = Storage(game, castle);
        var site = Site(game, 18);
        item.FirstOutstanding = Bound(Good.None, site);
        item.SecondOutstanding = Bound(Good.None, site);

        GoesDown(game, building);

        (site.FillLow, site.FillHigh)
            .Should()
            .Be((2, 2), because: "a free slot keeps its destination and holds no good");
    }

    [TestMethod]
    [DataRow(false, DisplayName = "a storehouse")]
    [DataRow(true, DisplayName = "the castle")]
    public void GoldInASlotOfATakenDownStorageLeavesTheGameWithTheStocksGold(bool castle)
    {
        var game = World();
        var (building, item) = Storage(game, castle);
        item.Add(Good.Gold, 2);
        item.FirstOutstanding = new OutstandingSlot { Good = Good.Gold };
        var stocked = item.Count(Good.Gold) + item.Count(Good.GoldOre);
        game.Map.Resource1Total = 50;

        GoesDown(game, building);

        game.Map.Resource1Total.Should().Be(50 - stocked - 1);
    }

    // Each slot holds the slot's good for the site at 17,5 (r, taken down in the test) or the one at 19,5 (k), - a free slot that keeps the released
    // destination. A slot is shown as its good's first letter, - for none, and the destination's letter.
    [TestMethod]
    [DataRow("Pr", "Sk", "Sk", "-k", DisplayName = "the first: the second moves up")]
    [DataRow("Pk", "Sr", "Pk", "-r", DisplayName = "the second: the first stays")]
    [DataRow("Pr", "Sr", "-r", "-r", DisplayName = "both")]
    [DataRow("Pk", "Sk", "Pk", "Sk", DisplayName = "neither")]
    [DataRow("-r", "Sk", "Sk", "-k", DisplayName = "a free first slot moves up as well")]
    public void ATakenDownSiteTakesTheGoodsBoundForItsFlagOutOfTheSlots(
        string first,
        string second,
        string firstAfter,
        string secondAfter
    )
    {
        var game = World();
        var (_, item) = Storehouse(game);
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, 17, 5).Should().BeTrue();
        var (released, kept) = (game.Flags.SlotAt(18, 6), game.Flags.SlotAt(20, 6));
        item.FirstOutstanding = Slot(first);
        item.SecondOutstanding = Slot(second);
        var stock = (item.Count(Good.Plank), item.Count(Good.Stone));

        game.Removal.RemoveBuildingAt(17, 5).Should().BeTrue();

        (item.FirstOutstanding, item.SecondOutstanding).Should().Be((Slot(firstAfter), Slot(secondAfter)));
        (item.Count(Good.Plank), item.Count(Good.Stone))
            .Should()
            .Be(stock, because: "a released good does not return to the stock");

        OutstandingSlot Slot(string text) =>
            new()
            {
                Good = text[0] switch
                {
                    'P' => Good.Plank,
                    'S' => Good.Stone,
                    _ => Good.None,
                },
                Destination = text[1] == 'r' ? released : kept,
            };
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
        fresh.Waiting(new Woodcutter()).Should().BeNull();
        fresh.BuildingSlot.Should().Be(-1);
    }

    const string Recording = "storehouse-takedowns.txt";

    public static IEnumerable<object[]> Recorded =>
        EmulatorFixture.Load(Recording).Select(scenario => new object[] { scenario.Name });

    static int Number(string text) => int.Parse(text, CultureInfo.InvariantCulture);

    // The count of each job in a line's "jobs=" field (JOB=COUNT+...), 0 for a job it lacks.
    static int JobCount(string jobs, int job) =>
        jobs.Split('+')
            .Select(pair => pair.Split('='))
            .Where(pair => Number(pair[0]) == job)
            .Sum(pair => Number(pair[1]));

    // The take-downs of src/Adapters.Tests/Buildings/storehouse-takedowns.txt (the emulator verb capture with down@0=3/2 and the setting stores, docs/rules/storehouse.md),
    // each replayed whole: the stock the line "start down" names, the settlers on the node as their jobs in slot order (the first, the keeper, is the
    // storehouse's own), the owner's strength and knights, and the total of resource 1 before it. The take-down must free the settlers the line "down" frees
    // (freed= as slots, counted from the first settler after the keeper), leave the owner's strength and the knights' counts it gives, and move the total of
    // resource 1 to its res1=. A knight (job 22 to 26) takes 1 shifted left by its level off the strength.
    [TestMethod]
    [DynamicData(nameof(Recorded))]
    public void ARecordedTakeDownLosesTheStockAndEscapesAndFreesTheSettlersAsTheOriginalDoes(string scenario)
    {
        var lines = EmulatorFixture.Load(Recording).Single(candidate => candidate.Name == scenario).Lines;
        var start = lines.Single(line => line.ContainsKey("start") && line.ContainsKey("building"));
        var down = lines.Single(line => line.ContainsKey("freed"));
        var game = World();
        var (_, item) = Storehouse(game);
        var inside = start["inside"].Split(',').Skip(1).Select(token => token.Split(':', '.')).ToList();
        var firstSlot = Number(inside[0][0]);
        var slots = inside.Select(token => Waits(game, item, Job.Of(Number(token[1])))).ToList();
        if (start["store"] != "-")
        {
            foreach (var pair in start["store"].Split('+').Select(entry => entry.Split('=')))
            {
                item.Add(TestCatalog.GoodOf(Number(pair[0]) + 1), Number(pair[1]));
            }
        }

        game.Map.Resource1Total = Number(start["res1"]);
        game.Players.Strength[0] = Number(start["p0"]["str=".Length..]);
        for (var level = 0; level < 5; level++)
        {
            game.Players.KnightsAt[0][level] = JobCount(start["jobs"], 22 + level);
        }

        var freed =
            down["freed"] == "-"
                ? []
                : down["freed"].Split(',').Select(token => Number(token.Split(':')[0]) - firstSlot).ToList();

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

        game.Storages.IsUsed(item.Slot).Should().BeFalse(because: $"{scenario}: the item is freed with its stock");
        game.Map.Resource1Total.Should()
            .Be(Number(down["res1"]), because: $"{scenario}: the total of resource 1 after the take-down");
        game.Players.Strength[0]
            .Should()
            .Be(Number(down["p0"]["str=".Length..]), because: $"{scenario}: the strength after the take-down");
        for (var level = 0; level < 5; level++)
        {
            game.Players.KnightsAt[0][level]
                .Should()
                .Be(
                    JobCount(down["jobs"], 22 + level),
                    because: $"{scenario}: the count of the level {level} knights after the take-down"
                );
        }
    }

    [TestMethod]
    public void TheKeeperLosesTheStorageJobAndGoesHome()
    {
        var game = World();
        var (building, _) = Storehouse(game);
        var keeper = building.Worker!.Value;
        game.Settlers[keeper].Job.Should().BeOfType<CastleSettler>(because: "the keeper runs the storage");

        game.Removal.RemoveBuildingAt(StoreX, StoreY).Should().BeTrue();

        game.Settlers[keeper].Job.Should().BeOfType<Carrier>();
        game.Settlers[keeper]
            .Activity.Should()
            .Match(activity => activity is ClaimsHomeNode || activity is SearchesHome);
    }

    // The three activities of a keeper with a good in his hands: at the door, on the step onto the flag, and on the flag.
    static Activity Carries(int state, int destination)
    {
        var lays = new PutsDownGood { Good = Good.Plank, Destination = destination };

        return state switch
        {
            0xb => new StepsOutWithGood { Good = Good.Plank, Destination = destination },
            5 => new WaitsOutStep { Then = lays },
            _ => lays,
        };
    }

    static (Good Good, int? Destination) Carried(Activity activity) =>
        activity switch
        {
            StepsOutWithGood steps => (steps.Good, steps.Destination),
            WaitsOutStep { Then: PutsDownGood lays } => (lays.Good, lays.Destination),
            PutsDownGood lays => (lays.Good, lays.Destination),
            _ => (Good.None, null),
        };

    [TestMethod]
    [DataRow(0xb)]
    [DataRow(5)]
    [DataRow(0xd)]
    public void TheGoodInTheKeepersHandsLosesOnlyTheDestinationThatIsReleased(int state)
    {
        var game = World();
        var (building, _) = Storehouse(game);
        var keeper = game.Settlers[building.Worker!.Value];
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, 17, 5).Should().BeTrue();
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, 19, 5).Should().BeTrue();
        keeper.Activity = Carries(state, game.Flags.SlotAt(18, 6));

        game.Removal.RemoveBuildingAt(19, 5).Should().BeTrue();
        Carried(keeper.Activity).Should().Be((Good.Plank, game.Flags.SlotAt(18, 6)), because: "another flag goes");

        game.Removal.RemoveBuildingAt(17, 5).Should().BeTrue();
        Carried(keeper.Activity).Should().Be((Good.Plank, null), because: "the keeper keeps the plank");
    }

    // The castle's keeper is the settler the player's word +0x16e names, and goes home by the castle's own branch (0x461e51).
    [TestMethod]
    [DataRow(0xb, false, DisplayName = "a storehouse, at the door")]
    [DataRow(5, false, DisplayName = "a storehouse, on the step")]
    [DataRow(0xd, false, DisplayName = "a storehouse, on the flag")]
    [DataRow(0xb, true, DisplayName = "the castle, at the door")]
    [DataRow(5, true, DisplayName = "the castle, on the step")]
    [DataRow(0xd, true, DisplayName = "the castle, on the flag")]
    public void AKeeperWithAGoodLosesItWithTheStorageAndItsSiteIsNotTold(int state, bool castle)
    {
        var game = World();
        var (building, _) = Storage(game, castle);
        var keeper = game.Settlers[castle ? game.Players.CastleSettler[0] : building.Worker!.Value];
        var site = Site(game, 18);
        keeper.Activity = Carries(state, site.Flag);

        GoesDown(game, building);

        keeper.Job.Should().BeOfType<Carrier>();
        keeper.Activity.Should().Match(activity => activity is ClaimsHomeNode || activity is SearchesHome);
        Carried(keeper.Activity).Good.Should().Be(Good.None);
        game.Flags[building.Flag].Places.Should().OnlyContain(place => place.IsEmpty, because: "nobody lays the good");
        (site.FillLow, site.FillHigh).Should().Be((2, 2), because: "the count of the site stays one too high");
    }

    [TestMethod]
    public void AStorehouseThatFallsWithItsLandIsTakenDownAsTheClickTakesItDown()
    {
        var game = World();
        var (building, item) = Storehouse(game);
        item.Add(Good.Log, 7);
        var site = Site(game, 18);
        item.FirstOutstanding = Bound(Good.Plank, site);
        var waiting = Waits(game, item, new Knight(1));
        game.Players.Strength[0] = 10;
        game.Players.KnightsAt[0][1] = 1;

        game.Removal.TakeDownLostNode(StoreX, StoreY);

        building.IsDemolishing.Should().BeTrue();
        game.Storages.OfBuilding(SlotOf(game, building)).Should().BeNull();
        game.Settlers[waiting].Activity.Should().BeOfType<ClaimsHomeNode>();
        game.Players.Strength[0].Should().Be(10, because: "a settler that escapes stays a knight");
        game.Players.KnightsAt[0][1].Should().Be(1);
        site.FillLow.Should().Be(1, because: "the plank of the slot is lost");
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
