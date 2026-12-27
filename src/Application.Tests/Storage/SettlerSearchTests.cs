using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Storage;

// The searches of the settlers over every storage of a player (docs/rules/storehouse.md, "The searches"): the worker, knight, and geologist
// requests (0x42be63), the carrier request (0x42b455), the walk home (0x45d09b), the entry into a storage, and the move of settlers without a job
// between storages. The tables are made up. The castle stands at 15,5 with its flag at 16,6 (slot 0); a row of flags at 18,6, 20,6, and 22,6 (slots 1
// to 3) joined by roads east. The second storage is an item anchored at the flag 22,6, marked as a storage's, unless a test stands a building there.
// The hut stands at 19,5, so its flag is 20,6: the castle is two flags west, the second storage one flag east. The values of the original's searches
// are in the recordings of src/Adapters.Tests/Storage/settler-searches.txt.
[TestClass]
public sealed class SettlerSearchTests
{
    const int HutX = 19;
    const int HutY = 5;
    const int HutFlag = 2;
    const int FarFlag = 3;

    static readonly WorkerRequest Woodcutters = new() { Job = new Woodcutter(), Tool = Good.None };
    static readonly WorkerRequest Foresters = new() { Job = Job.Of(8), Tool = ConstructionTables.ForesterTool };

    // The world: the castle with the settlers given (its 20 first where null), the flags, and the roads; the road to the flag 22,6 only where joined.
    static Game World(bool joined = true, IReadOnlyList<Job>? settlers = null)
    {
        var game = GameBench.Create(ConstructionTables.Tables(stepTime: 100), GameBench.Flat());
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 15,
                Y = 5,
                Settlers = settlers,
            }
        );
        game.ApplyCommands();
        foreach (var x in new[] { 18, 20, 22 })
        {
            GameBench.Apply(game, CommandKind.PlaceFlag, x, 6).Should().BeTrue();
        }

        GameBench.Apply(game, CommandKind.BuildRoad, 16, 6, [0, 0]).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, 18, 6, [0, 0]).Should().BeTrue();
        if (joined)
        {
            GameBench.Apply(game, CommandKind.BuildRoad, 20, 6, [0, 0]).Should().BeTrue();
        }

        // The roads' carriers have left the castle by now.
        GameBench.Run(game, 600);

        // The castle item's word +0x40 counts the settlers without a job the castle starts with (the supply of settlers writes it at the placement).
        game.CastleStock.JoblessCount = (ushort)(settlers?.Count(job => job is Jobless) ?? 5);

        return game;
    }

    // A second storage at the flag 22,6: an item of the table anchored to the flag, whose flag a keeper marked.
    static StorageItem SecondStorage(Game game)
    {
        var item = game.Storages.Allocate(0);
        item.Anchor(90, FarFlag);
        game.Flags[FarFlag].IsStorage = true;

        return item;
    }

    // A settler of the job that waits in the storage's list (it takes its turn in state 1 and enters the list).
    static int Wait(Game game, StorageItem storage, Job job, int x = 15, int y = 5)
    {
        var slot = ((SettlerTable)game.Settlers).Add(
            new Settler(job, 0, x, y, 0, new WaitsInCastle { Storage = storage.Slot })
        );
        if (job is Jobless)
        {
            // A settler without a job counts in its storage's word +0x40 where he entered it.
            storage.JoblessCount++;
        }

        for (var tick = 0; tick < 200 && storage.Waiting(job) != slot; tick++)
        {
            game.Tick();
        }

        storage.Waiting(job).Should().Be(slot, because: "the settler entered the storage's list");

        return slot;
    }

    static Building Hut(Game game)
    {
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, HutX, HutY).Should().BeTrue();

        return game.Buildings.Single(building => building.Type == BuildingType.Woodcutter);
    }

    static int SlotOf(Game game, Job job) =>
        Enumerable.Range(1, game.Settlers.Count - 1).First(slot => game.Settlers[slot].Job == job);

    // The first castle's keeper has the settler slot 0. After the castle's fall he is a carrier and can wait in another storage.
    static void FormerKeeperWaits(Game game, StorageItem storage)
    {
        var former = game.Settlers[0];
        former.TakeUp(new Carrier());
        former.Activity = new WaitsInCastle { Storage = storage.Slot };
        GameBench.Run(game, 200);
    }

    [TestMethod]
    public void ARoadRequestTakesTheSettlerOfTheSlot0FromTheStorageHeWaitsIn()
    {
        var game = World();
        var second = SecondStorage(game);
        FormerKeeperWaits(game, second);

        GameBench.Apply(game, CommandKind.PlaceFlag, 22, 8).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, 22, 6, [2, 2]).Should().BeTrue();
        // The flag pass asks for the road's carrier within its cycle.
        GameBench.Run(game, 100);

        game.Settlers[0].Activity.Should().NotBeOfType<WaitsInCastle>(because: "the slot 0 is a settler as any other");
    }

    [TestMethod]
    public void TheSettlerOfTheSlot0DoesNotEraseTheEntryOfAnotherWaitingSettlerOfHisJob()
    {
        var game = World();
        var second = SecondStorage(game);
        var other = Wait(game, second, new Carrier());
        FormerKeeperWaits(game, second);
        GameBench.Apply(game, CommandKind.PlaceFlag, 22, 8).Should().BeTrue();
        GameBench.Apply(game, CommandKind.PlaceFlag, 22, 4).Should().BeTrue();

        GameBench.Apply(game, CommandKind.BuildRoad, 22, 6, [2, 2]).Should().BeTrue();
        GameBench.Run(game, 40);
        GameBench.Apply(game, CommandKind.BuildRoad, 22, 6, [5, 5]).Should().BeTrue();
        GameBench.Run(game, 100);

        new[] { game.Settlers[0].Activity, game.Settlers[other].Activity }
            .Should()
            .AllSatisfy(activity => activity.Should().NotBeOfType<WaitsInCastle>(), because: "both waited for a road");
    }

    [TestMethod]
    public void TheSettlerOfTheSlot0IsFoundWhereNoListNamesHim()
    {
        var game = World();
        var second = SecondStorage(game);
        FormerKeeperWaits(game, second);
        second.ClearWaiting(new Carrier());
        game.Roster.ClearWaiting(0, new Carrier());

        game.Roster.CastleSettler(0, new Carrier()).Should().Be(0);
    }

    [TestMethod]
    public void AWorkerRequestTakesTheSettlerOfTheSlot0()
    {
        var game = World();
        var second = SecondStorage(game);
        var former = game.Settlers[0];
        former.TakeUp(new Woodcutter());
        former.Activity = new WaitsInCastle { Storage = second.Slot };
        GameBench.Run(game, 200);
        var hut = Hut(game);

        game.Roster.RequestWorker(hut, Woodcutters).Should().BeTrue();

        former.Activity.Should().BeOfType<Leaving>();
        second.LeavingCount.Should().Be(1);
    }

    [TestMethod]
    public void AWorkerRequestTakesTheSettlerFromTheNearestStorageThatHoldsOneAndNotFromTheCastle()
    {
        var game = World();
        var second = SecondStorage(game);
        var near = Wait(game, second, new Woodcutter());
        var hut = Hut(game);

        game.Roster.RequestWorker(hut, Woodcutters).Should().BeTrue();

        hut.Asked.Should().Be(near, because: "the second storage is one flag from the hut, the castle two");
        second.LeavingCount.Should().Be(1);
        game.CastleStock.LeavingCount.Should().Be(0);
        game.CastleStock.Waiting(new Woodcutter()).Should().NotBeNull(because: "the castle keeps its woodcutter");
        second.Waiting(new Woodcutter()).Should().BeNull();
    }

    [TestMethod]
    [DataRow(SwitchMode.Refuse)]
    [DataRow(SwitchMode.EmptyOut)]
    public void AWorkerRequestTakesTheSettlerOfTheNearestStorageWhateverItsSettlersSwitch(SwitchMode mode)
    {
        var game = World();
        var second = SecondStorage(game);
        var near = Wait(game, second, new Woodcutter());
        second.SetSettlersSwitch(mode, game.Flags[FarFlag]);
        var hut = Hut(game);

        game.Roster.RequestWorker(hut, Woodcutters).Should().BeTrue();

        hut.Asked.Should().Be(near, because: "a request finds a storage by its mark, which no switch clears");
        second.LeavingCount.Should().Be(1);
    }

    // The request of a storage for a settler without a job (the tail, 0x42be63 with the job 21): the castle asks, the second storage holds more than 4
    // jobless settlers.
    [TestMethod]
    [DataRow(SwitchMode.Refuse)]
    [DataRow(SwitchMode.EmptyOut)]
    public void AJoblessRequestTakesASettlerFromAStorageWhateverItsSettlersSwitch(SwitchMode mode)
    {
        var game = World(settlers: [new Woodcutter()]);
        var second = SecondStorage(game);
        Wait(game, second, new Jobless());
        second.JoblessCount = 5;
        second.SetSettlersSwitch(mode, game.Flags[FarFlag]);

        game.Roster.RequestJobless(game.Buildings[0]).Should().BeTrue();

        second.LeavingCount.Should().Be(1);
    }

    [TestMethod]
    [DataRow(SwitchMode.Refuse)]
    [DataRow(SwitchMode.EmptyOut)]
    public void AKnightRequestTakesTheKnightOfAStorageWhateverItsSettlersSwitch(SwitchMode mode)
    {
        var game = World();
        var second = SecondStorage(game);
        var near = Wait(game, second, new Knight(Knight.LastLevel));
        var hut = Hut(game);
        second.SetSettlersSwitch(mode, game.Flags[FarFlag]);

        game.Roster.RequestKnight(hut).Should().BeTrue();

        game.Settlers[near].Activity.Should().BeOfType<Leaving>();
    }

    [TestMethod]
    [DataRow(SwitchMode.Refuse)]
    [DataRow(SwitchMode.EmptyOut)]
    public void AGeologistRequestTakesTheGeologistOfAStorageWhateverItsSettlersSwitch(SwitchMode mode)
    {
        var game = World();
        var second = SecondStorage(game);
        var near = Wait(game, second, new Geologist());
        second.SetSettlersSwitch(mode, game.Flags[FarFlag]);

        game.Roster.RequestGeologist(HutFlag, new WorkerRequest { Job = new Geologist(), Tool = Good.None })
            .Should()
            .Be(near);
    }

    [TestMethod]
    [DataRow(SwitchMode.Refuse)]
    [DataRow(SwitchMode.EmptyOut)]
    public void ACarrierRequestTakesTheCarrierOfAStorageWhateverItsSettlersSwitch(SwitchMode mode)
    {
        var game = World();
        var second = SecondStorage(game);
        var near = Wait(game, second, new Carrier());
        second.SetSettlersSwitch(mode, game.Flags[FarFlag]);
        ICastleRoster roster = game.Roster;

        roster.TakeCarrier(HutFlag, FarFlag, layout: false).Should().Be((near, 1));
    }

    [TestMethod]
    [DataRow(SwitchMode.Refuse)]
    [DataRow(SwitchMode.EmptyOut)]
    public void AKeeperRequestTakesTheCarrierOfAStorageWhateverItsSettlersSwitch(SwitchMode mode)
    {
        var game = World();
        var second = SecondStorage(game);
        var near = Wait(game, second, new Carrier());
        second.SetSettlersSwitch(mode, game.Flags[FarFlag]);
        game.PlaceFinishedBuilding(BuildingType.Storehouse, HutX, HutY).Should().BeTrue();
        var storehouse = game.Buildings.Single(building => building.Type == BuildingType.Storehouse);

        game.Roster.RequestWorker(storehouse, CastleRoster.KeeperRequest).Should().BeTrue();

        storehouse.Asked.Should().Be(near);
    }

    [TestMethod]
    [DataRow(SwitchMode.Refuse)]
    [DataRow(SwitchMode.EmptyOut)]
    public void ALayoutsRoadReachesAStorageWhateverItsSettlersSwitch(SwitchMode mode)
    {
        var game = World(joined: false);
        var second = SecondStorage(game);
        second.SetSettlersSwitch(mode, game.Flags[FarFlag]);
        ICastleRoster roster = game.Roster;

        // No road joins the flag 22,6 to the castle's, so the search from it reaches the second storage alone.
        roster.ReachesStorage(FarFlag, FarFlag).Should().BeTrue();
    }

    [TestMethod]
    public void AnEmptyingStorageARequestMeetsSendsEachSettlerOutOnceAndCountsNoneLeavingInTheEnd()
    {
        var game = World();
        var storehouse = Storehouse(game);
        var second = game.Storages.OfFlag(storehouse.Flag)!;
        var waiting = Enumerable.Range(0, 5).Select(_ => Wait(game, second, new Woodcutter(), 21, 5)).ToList();
        second.SetSettlersSwitch(SwitchMode.EmptyOut, game.Flags[storehouse.Flag]);
        var hut = Hut(game);
        game.Roster.RequestWorker(hut, Woodcutters).Should().BeTrue();
        waiting.Should().Contain(hut.Asked!.Value, because: "the request takes a settler of the emptying storage");

        var lefts = waiting.ToDictionary(slot => slot, _ => 0);
        var waited = waiting.ToDictionary(slot => slot, _ => true);
        for (var tick = 0; tick < 3000; tick++)
        {
            game.Tick();
            foreach (var slot in waiting)
            {
                var waits = game.Settlers[slot].Activity is WaitsInCastle inside && inside.Storage == second.Slot;
                lefts[slot] += waited[slot] && !waits ? 1 : 0;
                waited[slot] = waits;
            }
        }

        (second.LeavingCount, lefts.Values.ToList())
            .Should()
            .BeEquivalentTo((0, new List<int> { 1, 1, 1, 1, 1 }), because: "the request took one, the storage four");
    }

    // The branch of state 1 runs on into the step of state 15 (0x438eeb into 0x43dd4a), so a free door lets the settler out in that turn.
    [TestMethod]
    public void AnEmptiedSettlerStepsOutOfAFreeDoorInTheTurnHeLeaves()
    {
        var game = World();
        var storehouse = Storehouse(game);
        var second = game.Storages.OfFlag(storehouse.Flag)!;
        var slot = Wait(game, second, new Woodcutter(), 21, 5);
        second.SetSettlersSwitch(SwitchMode.EmptyOut, game.Flags[storehouse.Flag]);

        for (var tick = 0; tick < 400 && game.Settlers[slot].Activity is WaitsInCastle; tick++)
        {
            game.Tick();
        }

        game.Settlers[slot].Activity.Should().BeOfType<WaitsOutStep>();
    }

    // A storage item whose flag no keeper has marked: a storehouse before its keeper arrives, and after its take-down.
    [TestMethod]
    public void AWorkerRequestPassesAStorehouseWithoutItsKeeper()
    {
        var game = World();
        var second = SecondStorage(game);
        Wait(game, second, new Woodcutter());
        game.Flags[FarFlag].IsStorage = false;
        var hut = Hut(game);
        var castles = game.CastleStock.Waiting(new Woodcutter());

        game.Roster.RequestWorker(hut, Woodcutters).Should().BeTrue();

        hut.Asked.Should().Be(castles);
    }

    [TestMethod]
    public void AWorkerRequestPassesAStorehouseThatIsTakenDown()
    {
        var game = World();
        var storehouse = Storehouse(game);
        Wait(game, game.Storages.OfFlag(storehouse.Flag)!, new Woodcutter());
        game.Removal.TakeDown(storehouse);
        var hut = Hut(game);
        var castles = game.CastleStock.Waiting(new Woodcutter());

        game.Roster.RequestWorker(hut, Woodcutters).Should().BeTrue();

        hut.Asked.Should().Be(castles);
    }

    [TestMethod]
    [DataRow(SwitchMode.Refuse)]
    [DataRow(SwitchMode.EmptyOut)]
    public void ThePickOfAStorageToWalkToPassesARefusingOrEmptyingOneBy(SwitchMode mode)
    {
        var game = World();
        var second = SecondStorage(game);
        second.SetSettlersSwitch(mode, game.Flags[FarFlag]);

        new StorageSearch(game.Flags, game.Network, game.Storages).Pick(HutFlag).Should().Be(0);
    }

    [TestMethod]
    public void AWorkerRequestTakesTheCastlesSettlerWhereTheNearerStorageHoldsNone()
    {
        var game = World();
        var second = SecondStorage(game);
        var hut = Hut(game);
        var castles = game.CastleStock.Waiting(new Woodcutter());

        game.Roster.RequestWorker(hut, Woodcutters).Should().BeTrue();

        hut.Asked.Should().Be(castles);
        game.CastleStock.LeavingCount.Should().Be(1);
        second.LeavingCount.Should().Be(0);
    }

    [TestMethod]
    public void AWorkerRequestPassesAStorageNoRoadReaches()
    {
        var game = World(joined: false);
        var second = SecondStorage(game);
        Wait(game, second, new Woodcutter());
        var hut = Hut(game);
        var castles = game.CastleStock.Waiting(new Woodcutter());

        game.Roster.RequestWorker(hut, Woodcutters).Should().BeTrue();

        hut.Asked.Should().Be(castles, because: "no road leads from the hut to the second storage");
        second.LeavingCount.Should().Be(0);
    }

    [TestMethod]
    public void AStorageThatMakesTheSettlerGivesWayToAStorageThatHoldsHimWithinTheGenerationsTheSearchGoesOn()
    {
        var game = World();
        var second = SecondStorage(game);
        Wait(game, second, new Jobless());
        second.Place(new Dictionary<Good, int> { [ConstructionTables.ForesterTool] = 1 });
        var hut = Hut(game);
        game.Roster.ClearWaiting(0, new Jobless());
        var forester = Wait(game, game.CastleStock, Job.Of(8));

        game.Roster.RequestWorker(hut, Foresters).Should().BeTrue();

        hut.Asked.Should()
            .Be(
                forester,
                because: "the castle lies one generation beyond the second storage, which could only make him"
            );
        second.Waiting(new Jobless()).Should().NotBeNull(because: "the second storage kept its settler without a job");
        second.Count(ConstructionTables.ForesterTool).Should().Be(1);
    }

    [TestMethod]
    public void AStorageThatMakesTheSettlerMakesHimWhereNoStorageHoldsHimAndGivesHisToolNotTheCastles()
    {
        var game = World();
        var second = SecondStorage(game);
        var jobless = Wait(game, second, new Jobless());
        second.Place(new Dictionary<Good, int> { [ConstructionTables.ForesterTool] = 1 });
        var castlesTools = game.CastleStock.Count(ConstructionTables.ForesterTool);
        var hut = Hut(game);

        game.Roster.RequestWorker(hut, Foresters).Should().BeTrue();

        hut.Asked.Should().Be(jobless);
        game.Settlers[jobless].Job.Should().Be(Job.Of(8));
        second
            .Count(ConstructionTables.ForesterTool)
            .Should()
            .Be(0, because: "his tool came from the storage that made him");
        game.CastleStock.Count(ConstructionTables.ForesterTool).Should().Be(castlesTools);
    }

    [TestMethod]
    public void AStorageWithNoToolDoesNotMakeTheSettlerAndTheCastleDoes()
    {
        var game = World();
        var second = SecondStorage(game);
        var near = Wait(game, second, new Jobless());
        var castlesTools = game.CastleStock.Count(ConstructionTables.ForesterTool);
        var hut = Hut(game);

        game.Roster.RequestWorker(hut, Foresters).Should().BeTrue();

        game.Settlers[near].Job.Should().Be(new Jobless(), because: "the second storage holds no tool");
        game.CastleStock.Count(ConstructionTables.ForesterTool).Should().Be(castlesTools - 1);
        game.CastleStock.LeavingCount.Should().Be(1);
    }

    [TestMethod]
    public void ARequestFindsNoSettlerWhereNoStorageHoldsOneOrCanMakeOne()
    {
        var game = World();
        var second = SecondStorage(game);
        while (game.CastleStock.Take(ConstructionTables.ForesterTool)) { }

        var hut = Hut(game);

        game.Roster.RequestWorker(hut, Foresters).Should().BeFalse();

        game.CastleStock.LeavingCount.Should().Be(0);
        second.LeavingCount.Should().Be(0);
        hut.WorkerOnTheWay.Should().BeFalse();
    }

    [TestMethod]
    public void AStorageThatMakesTheSettlerBeyondTheGenerationsTheSearchGoesOnForBeatsTheStorageThatHoldsHim()
    {
        // A snake of flags from the castle's: east along the row 6, south at 22, west along the row 8, south at 16. The hut's flag 16,10 ends it; the
        // maker stands at the flag before it, the castle 8 flags before the hut's flag and 7 generations beyond the maker.
        var game = GameBench.Create(ConstructionTables.Tables(stepTime: 100), GameBench.Flat());
        GameBench.Apply(game, CommandKind.PlaceCastle, 15, 5).Should().BeTrue();
        foreach (var (x, y) in new[] { (18, 6), (20, 6), (22, 6), (22, 8), (20, 8), (18, 8), (16, 8), (16, 10) })
        {
            GameBench.Apply(game, CommandKind.PlaceFlag, x, y).Should().BeTrue();
        }

        foreach (
            var (x, y, way) in new (int X, int Y, int[] Way)[]
            {
                (16, 6, [0, 0]),
                (18, 6, [0, 0]),
                (20, 6, [0, 0]),
                (22, 6, [2, 2]),
                (22, 8, [3, 3]),
                (20, 8, [3, 3]),
                (18, 8, [3, 3]),
                (16, 8, [2, 2]),
            }
        )
        {
            GameBench.Apply(game, CommandKind.BuildRoad, x, y, way).Should().BeTrue();
        }

        GameBench.Run(game, 20);
        var maker = game.Storages.Allocate(0);
        var makerFlag = game.Flags.SlotAt(16, 8);
        maker.Anchor(90, makerFlag);
        game.Flags[makerFlag].IsStorage = true;
        var jobless = Wait(game, maker, new Jobless());
        maker.Place(new Dictionary<Good, int> { [ConstructionTables.ForesterTool] = 1 });
        game.Roster.ClearWaiting(0, new Jobless());
        var forester = Wait(game, game.CastleStock, Job.Of(8));
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, 15, 9).Should().BeTrue();
        var hut = game.Buildings.Single(building => building.Type == BuildingType.Woodcutter);

        game.Roster.RequestWorker(hut, Foresters).Should().BeTrue();

        hut.Asked.Should()
            .Be(jobless, because: "the castle lies 7 generations beyond the maker, past the 7 the search goes on for");
        game.Settlers[forester].Activity.Should().BeOfType<WaitsInCastle>();
    }

    [TestMethod]
    public void AKnightRequestTakesTheKnightOfTheNearestStorageThatHoldsOne()
    {
        var game = World();
        var second = SecondStorage(game);
        var near = Wait(game, second, new Knight(Knight.LastLevel));
        var hut = Hut(game);

        game.Roster.RequestKnight(hut).Should().BeTrue();

        game.Settlers[near]
            .Activity.Should()
            .BeOfType<Leaving>(because: "the second storage is nearer than the castle, which holds knights too");
        second.LeavingCount.Should().Be(1);
        game.CastleStock.LeavingCount.Should().Be(0);
        hut.KnightsComing.Should().Be(1);
    }

    [TestMethod]
    public void AKnightRequestMakesAKnightOfTheNearestStorageWithASettlerWithoutAJobASwordAndAShieldWhereNoneHoldsOne()
    {
        var game = World(settlers: [new Jobless(), new Woodcutter()]);
        while (game.CastleStock.Take(Good.Sword)) { }

        var second = SecondStorage(game);
        var jobless = Wait(game, second, new Jobless());
        second.Place(new Dictionary<Good, int> { [Good.Sword] = 1, [Good.Shield] = 1 });
        var hut = Hut(game);

        game.Roster.RequestKnight(hut).Should().BeTrue();

        game.Settlers[jobless].Job.Should().Be(new Knight(0));
        second.Count(Good.Sword).Should().Be(0);
        second.Count(Good.Shield).Should().Be(0);
        second.JoblessCount.Should().Be(0, because: "the request took the settler without a job");
    }

    [TestMethod]
    public void AGeologistRequestTakesTheGeologistOfTheNearestStorageThatHoldsOne()
    {
        var game = World();
        var second = SecondStorage(game);
        var near = Wait(game, second, new Geologist());

        game.Roster.RequestGeologist(HutFlag, new WorkerRequest { Job = new Geologist(), Tool = Good.None })
            .Should()
            .Be(near);

        second.LeavingCount.Should().Be(1);
        game.CastleStock.LeavingCount.Should().Be(0);
    }

    [TestMethod]
    public void ACarrierRequestTakesTheCarrierOfTheNearestStorageThatHoldsOneFromTheEndItWasReachedFrom()
    {
        var game = World();
        var second = SecondStorage(game);
        var near = Wait(game, second, new Carrier());
        var castles = Wait(game, game.CastleStock, new Carrier());
        ICastleRoster roster = game.Roster;

        // The road from the flag 20,6 east to the flag 22,6: the second storage's flag is the road's far end.
        var taken = roster.TakeCarrier(HutFlag, FarFlag, layout: false);

        taken.Should().Be((near, 1));
        second.LeavingCount.Should().Be(1);
        game.CastleStock.Waiting(new Carrier()).Should().Be(castles);
    }

    [TestMethod]
    public void ACarrierRequestMakesACarrierOfASettlerWithoutAJobOfTheNearestStorageThatHoldsNoCarrier()
    {
        var game = World();
        var second = SecondStorage(game);
        var jobless = Wait(game, second, new Jobless());
        ICastleRoster roster = game.Roster;

        var taken = roster.TakeCarrier(HutFlag, FarFlag, layout: false);

        taken.Should().Be((jobless, 1));
        second.JoblessCount.Should().Be(0);
    }

    [TestMethod]
    public void ACarrierRequestForALoopRoadAtTheStoragesFlagTakesTheFarEnd()
    {
        var game = World();
        ICastleRoster roster = game.Roster;

        // 0x42b455 marks the road's own flag 0 and then the far flag 0xff; a loop has the one flag at both ends, so the later mark stands.
        var taken = roster.TakeCarrier(0, 0, layout: false);

        taken.Should().NotBeNull();
        taken!.Value.End.Should().Be(1);
    }

    [TestMethod]
    public void ACarrierRequestAtTheCastlesEndReachesTheCastleFromTheRoadsOwnFlag()
    {
        var game = World();
        var castles = game.CastleStock.Waiting(new Jobless());
        ICastleRoster roster = game.Roster;

        // The road from the flag 18,6 east to the flag 20,6: the castle is two flags west of the road's own flag.
        var taken = roster.TakeCarrier(1, HutFlag, layout: false);

        taken.Should().NotBeNull();
        taken!.Value.End.Should().Be(0);
        game.CastleStock.LeavingCount.Should().Be(1);
        castles.Should().NotBe(0);
    }

    [TestMethod]
    public void ASettlerWithoutAJobIsMovedFromAStorageThatHoldsMoreThanFourToAStorageThatRequestsOne()
    {
        var game = World(settlers: [new Woodcutter()]);
        var second = SecondStorage(game);
        var jobless = Wait(game, game.CastleStock, new Jobless());
        game.CastleStock.JoblessCount = 5;
        var asking = game.Buildings.Count;
        game.PlaceFinishedBuilding(BuildingType.Storehouse, 21, 5).Should().BeTrue();
        var storehouse = game.Buildings[asking];
        game.Flags[game.Buildings[asking].Flag].IsStorage = true;
        second.Anchor(asking, storehouse.Flag);
        storehouse.AtWork = true;

        game.Roster.RequestJobless(storehouse).Should().BeTrue();

        game.CastleStock.JoblessCount.Should().Be(4);
        game.CastleStock.LeavingCount.Should().Be(1);
        game.Settlers[jobless].Activity.Should().BeOfType<Leaving>();
        game.Settlers[jobless].Activity.GoingTo.Should().Be(new ToStorage { Target = storehouse.Flag });
    }

    [TestMethod]
    public void AStorageThatHoldsFourOrFewerSettlersWithoutAJobGivesNoneToAnotherStoragesRequest()
    {
        var game = World(settlers: [new Woodcutter()]);
        SecondStorage(game);
        Wait(game, game.CastleStock, new Jobless());
        game.CastleStock.JoblessCount = 4;
        var asking = game.Buildings.Count;
        game.PlaceFinishedBuilding(BuildingType.Storehouse, 21, 5).Should().BeTrue();

        game.Roster.RequestJobless(game.Buildings[asking]).Should().BeFalse();

        game.CastleStock.JoblessCount.Should().Be(4);
        game.CastleStock.LeavingCount.Should().Be(0);
    }

    [TestMethod]
    [DataRow(2, true)]
    [DataRow(3, false)]
    public void AnEmptyingSettlersSwitchLetsASettlerLeaveOnlyWhileFewerThanThreeAreLeaving(int leaving, bool leaves)
    {
        var game = World(settlers: [new Woodcutter()]);
        var second = SecondStorage(game);
        var slot = ((SettlerTable)game.Settlers).Add(
            new Settler(new Woodcutter(), 0, 15, 5, 0, new WaitsInCastle { Storage = second.Slot })
        );
        second.SettlersSwitch = SwitchMode.EmptyOut;
        second.LeavingCount = leaving;

        var left = false;
        for (var tick = 0; tick < 400 && !left; tick++)
        {
            game.Tick();
            left = game.Settlers[slot].Activity is not WaitsInCastle;
        }

        left.Should().Be(leaves);
    }

    [TestMethod]
    public void ASettlerThatWasEmptiedOutWandersEightToFifteenNodesAwayThenWalksHome()
    {
        var game = World(settlers: [new Woodcutter()]);
        var second = SecondStorage(game);
        var slot = ((SettlerTable)game.Settlers).Add(
            new Settler(new Woodcutter(), 0, 15, 5, 0, new WaitsInCastle { Storage = second.Slot })
        );
        second.SettlersSwitch = SwitchMode.EmptyOut;

        Wanders(game, slot).Should().BeTrue(because: "the leaving settler reaches state 0x49 after its step out");
        var settler = game.Settlers[slot];
        var trip = ((WalksFree)settler.Activity).Trip;
        Math.Abs(trip.Remaining.East).Should().BeInRange(8, 15);
        Math.Abs(trip.Remaining.South).Should().BeInRange(8, 15);
        trip.Purpose.Should().BeOfType<Home>();
    }

    static bool Wanders(Game game, int slot)
    {
        for (var tick = 0; tick < 400; tick++)
        {
            game.Tick();
            if (game.Settlers[slot].Activity is WalksFree)
            {
                return true;
            }
        }

        return false;
    }

    [TestMethod]
    public void ARefusingSettlersSwitchKeepsTheNewSettlersAndWalkersOutButEmptiesNone()
    {
        var game = World(settlers: [new Woodcutter()]);
        var second = SecondStorage(game);
        var slot = ((SettlerTable)game.Settlers).Add(
            new Settler(new Woodcutter(), 0, 15, 5, 0, new WaitsInCastle { Storage = second.Slot })
        );
        second.SettlersSwitch = SwitchMode.Refuse;

        GameBench.Run(game, 5);

        game.Settlers[slot].Activity.Should().BeOfType<WaitsInCastle>();
        second.LeavingCount.Should().Be(0);
    }

    // A finished storehouse at 21,5 whose flag is the flag 22,6 the roads join, run until its keeper has marked the flag as a storage's.
    static Building Storehouse(Game game)
    {
        game.PlaceFinishedBuilding(BuildingType.Storehouse, 21, 5).Should().BeTrue();
        var building = game.Buildings.Single(candidate => candidate.Type == BuildingType.Storehouse);
        for (var tick = 0; tick < 3000 && !game.Flags[building.Flag].IsStorage; tick++)
        {
            game.Tick();
        }

        game.Flags[building.Flag].IsStorage.Should().BeTrue(because: "the keeper arrived");

        return building;
    }

    // The woodcutter of a hut at 19,5 whose work ends: the hut is taken down, and he walks home from its flag 20,6.
    static int WorkerSentHome(Game game)
    {
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, HutX, HutY).Should().BeTrue();
        game.StandWorkerInFinishedHut(BuildingType.Woodcutter, HutX, HutY).Should().BeNull();
        var hut = game.Buildings.Single(building => building.Type == BuildingType.Woodcutter);
        var worker = hut.Worker!.Value;
        game.Removal.RemoveBuildingAt(HutX, HutY).Should().BeTrue();

        return worker;
    }

    static StorageItem? WaitsIn(Game game, int slot) =>
        game.Settlers[slot].Activity is WaitsInCastle waits ? game.Storages[waits.Storage] : null;

    static void RunUntilWaiting(Game game, int slot)
    {
        for (var tick = 0; tick < 6000 && game.Settlers[slot].Activity is not WaitsInCastle; tick++)
        {
            game.Tick();
        }
    }

    [TestMethod]
    public void ASettlerWhoseWorkEndsWalksToTheNearestStorageAndWaitsInItsList()
    {
        var game = World();
        var storehouse = Storehouse(game);
        var item = game.Storages.OfFlag(storehouse.Flag)!;
        var worker = WorkerSentHome(game);

        RunUntilWaiting(game, worker);

        WaitsIn(game, worker)
            .Should()
            .BeSameAs(item, because: "the storehouse is one flag from the hut's flag, the castle two");
        for (var tick = 0; tick < 200 && item.Waiting(new Woodcutter()) is null; tick++)
        {
            game.Tick();
        }

        item.Waiting(new Woodcutter()).Should().Be(worker);
    }

    // The settler walks home from the hut's flag and has left it: the pick it made there is the one it keeps (0x45d09b stores it in the target word).
    static void RunUntilItHasLeftTheHutsFlag(Game game, int slot)
    {
        var settler = game.Settlers[slot];
        for (
            var tick = 0;
            tick < 6000 && !(settler.Activity.GoingTo is ToStorage && (settler.X, settler.Y) != (20, 6));
            tick++
        )
        {
            game.Tick();
        }

        settler.Activity.GoingTo.Should().BeOfType<ToStorage>(because: "the settler walks the roads home");
    }

    [TestMethod]
    public void ASettlerWalkingHomeKeepsItsPickWhereANearerStorageAppearsOnTheWay()
    {
        var game = World();
        var worker = WorkerSentHome(game);
        RunUntilItHasLeftTheHutsFlag(game, worker);

        // The flag 18,6 (slot 1) is the next flag on the way and becomes a storage's: a pick there would take it, the original keeps the castle.
        var nearer = game.Storages.Allocate(0);
        nearer.Anchor(90, 1);
        game.Flags[1].IsStorage = true;
        RunUntilWaiting(game, worker);

        WaitsIn(game, worker)
            .Should()
            .BeSameAs(game.CastleStock, because: "the pick at the hut's flag stands to the end of the walk");
    }

    [TestMethod]
    public void ASettlerWhoseStorageBurnedOnTheWayIsSentHomeAgainAndWalksToTheCastle()
    {
        var game = World();
        var storehouse = Storehouse(game);
        var worker = WorkerSentHome(game);
        RunUntilItHasLeftTheHutsFlag(game, worker);
        game.Settlers[worker]
            .Activity.GoingTo!.Flag.Should()
            .Be(storehouse.Flag, because: "the storehouse is the pick");

        game.Removal.TakeDown(storehouse);
        RunUntilWaiting(game, worker);

        WaitsIn(game, worker)
            .Should()
            .BeSameAs(game.CastleStock, because: "the flag of the burned storehouse is no storage's any more");
    }

    [TestMethod]
    public void ASettlerSentToAStorehouseThatIsTakenDownOnTheWayIsSentHomeAndEndsInAnotherStoragesList()
    {
        var game = World(settlers: [new Woodcutter(), .. Enumerable.Repeat<Job>(new Jobless(), 12)]);
        var storehouse = Storehouse(game);
        var walking = 0;
        for (var tick = 0; tick < 6000 && walking <= 0; tick++)
        {
            game.Tick();
            walking = Enumerable
                .Range(1, game.Settlers.Count - 1)
                .FirstOrDefault(slot =>
                    game.Settlers[slot] is { Job: Jobless } settler
                    && settler.Activity.GoingTo is ToStorage { Target: { } target }
                    && target == storehouse.Flag
                    && settler.Activity is Walks
                );
        }

        walking.Should().NotBe(0, because: "a settler without a job walks to the storehouse that asks for one");
        var item = game.Storages.OfFlag(storehouse.Flag)!;
        game.Removal.TakeDown(storehouse);
        // The building burns out before he reaches its flag: the flag stays, with no building at its door.
        storehouse.BurnLeft = 0;
        RunUntilWaiting(game, walking);

        WaitsIn(game, walking).Should().NotBeNull().And.NotBeSameAs(item);
    }

    [TestMethod]
    public void ASettlerWithoutAJobWalksFromTheCastleToAStorehouseThatRequestsOneAndIsCountedThere()
    {
        var game = World(settlers: [new Woodcutter(), .. Enumerable.Repeat<Job>(new Jobless(), 12)]);
        var castleBefore = game.CastleStock.JoblessCount;
        var storehouse = Storehouse(game);
        var item = game.Storages.OfFlag(storehouse.Flag)!;

        for (var tick = 0; tick < 6000 && item.JoblessCount == 0; tick++)
        {
            game.Tick();
        }

        item.JoblessCount.Should().Be(1, because: "a settler without a job entered the storehouse");
        for (var tick = 0; tick < 200 && item.Waiting(new Jobless()) is null; tick++)
        {
            game.Tick();
        }

        item.Waiting(new Jobless()).Should().NotBeNull();
        game.CastleStock.JoblessCount.Should()
            .Be((ushort)(castleBefore - 1 - 1), because: "the keeper was made of one, and one moved");
    }

    [TestMethod]
    public void TheComputersFlagSearchStopsAtAStorehousesFlagBeforeTheCastlesAndSetsTheModeOfAStorage()
    {
        var game = World();
        SecondStorage(game);
        GameBench.Apply(game, CommandKind.PlaceFlag, 22, 8).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, 22, 6, [2, 2]).Should().BeTrue();
        GameBench.Run(game, 600);
        var roads = new ComputerRoads(game.Tables, game.Map, game.Buildings, game.Network, game.Flags);

        // The predicate of GameFactory: a flag a keeper marked whose item stands.
        var settings = roads.ConnectFlag(
            0,
            22,
            8,
            slot => game.Flags[slot].IsStorage && game.Storages.OfFlag(slot) is not null,
            _ => false
        )!;

        (settings.Mode, settings.Threshold, settings.Limit)
            .Should()
            .Be((-2, 100, 20), because: "the storehouse's flag, three layers from the start, is a storage's");
        settings
            .Stamped.Should()
            .NotContain(
                (16, 6),
                because: "the search ends at the third layer, before the castle's flag, four flags away"
            );
    }

    [TestMethod]
    public void ALayoutMakesTheSettlerWithoutAJobOfAnotherStorageWithThatStoragesToolAndCountsHimOffThere()
    {
        var game = World(settlers: [new Woodcutter()]);
        while (game.CastleStock.Take(ConstructionTables.ForesterTool)) { }

        var second = SecondStorage(game);
        var jobless = Wait(game, second, new Jobless());
        second.Place(new Dictionary<Good, int> { [ConstructionTables.ForesterTool] = 1 });
        game.PlaceFinishedBuilding(BuildingType.Forester, HutX, HutY).Should().BeTrue();

        game.StandWorkerInFinishedHut(BuildingType.Forester, HutX, HutY)
            .Should()
            .BeNull(because: "the second storage holds the tool and the settler without a job");

        game.Settlers[jobless].Job.Should().Be(Job.Of(8));
        second
            .Count(ConstructionTables.ForesterTool)
            .Should()
            .Be(0, because: "the tool comes from the storage the settler waited in");
        second.JoblessCount.Should().Be(0);
        game.CastleStock.JoblessCount.Should()
            .Be(0, because: "the castle's count is not lowered for a settler of another storage");
    }

    [TestMethod]
    public void ALayoutMakesTheWorkerInTheStorageWhoseSettlerWithoutAJobAndStockBothQualify()
    {
        var game = World(settlers: [new Woodcutter()]);
        while (game.CastleStock.Take(ConstructionTables.ForesterTool)) { }

        var castleJobless = Wait(game, game.CastleStock, new Jobless());
        var second = SecondStorage(game);
        var jobless = Wait(game, second, new Jobless());
        second.Place(new Dictionary<Good, int> { [ConstructionTables.ForesterTool] = 1 });
        game.PlaceFinishedBuilding(BuildingType.Forester, HutX, HutY).Should().BeTrue();

        game.StandWorkerInFinishedHut(BuildingType.Forester, HutX, HutY)
            .Should()
            .BeNull(
                because: "the second storage holds a settler without a job and the tool, though the castle's settler has none"
            );

        game.Settlers[jobless].Job.Should().Be(Job.Of(8));
        game.Settlers[castleJobless].Job.Should().BeOfType<Jobless>(because: "the castle holds no tool for him");
        second.JoblessCount.Should().Be(0);
        game.CastleStock.JoblessCount.Should().Be(1);
    }
}
