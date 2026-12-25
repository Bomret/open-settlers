using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Storage;

// The keeper of a storage (job 4), who carries the goods of the storage's outstanding slots out to its flag (docs/rules/storehouse.md, "The
// keeper"): states 12, 11, and 13, and the way back through the door. The castle stands at 15,5 with its flag at 16,6 (slot 0) on a flat map with
// made-up tables. Its keeper has slot 0. World() joins no road to the castle's flag, so a good stays where the keeper lays it. A test that needs
// a road builds it. The values of the original are in the recordings of src/Adapters.Tests/Storage/keeper-carry-out.txt.
[TestClass]
public sealed class StorageKeeperTests
{
    const int FlagX = 16;
    const int FlagY = 6;
    const int Bound = 1;

    static Game World(bool built = true, bool handsOutGoods = false)
    {
        var game = GameBench.Create(
            ConstructionTables.Tables(stepTime: 100),
            GameBench.Flat(),
            handsOutGoods: handsOutGoods,
            everyPassTurns: handsOutGoods
        );
        GameBench.Apply(game, CommandKind.PlaceCastle, 15, 5).Should().BeTrue();
        GameBench.Apply(game, CommandKind.PlaceFlag, 20, 6).Should().BeTrue();
        if (built)
        {
            RunUntil(game, () => Keeper(game).Activity is BuiltCastle);
        }

        return game;
    }

    static Settler Keeper(Game game) => game.Settlers[0];

    static WaitingGood Place(Game game, int place) => game.Flags[0].Places[place];

    static void RunUntil(Game game, Func<bool> done, int limit = 5000)
    {
        for (var tick = 0; tick < limit && !done(); tick++)
        {
            game.Tick();
        }

        done().Should().BeTrue(because: "the run reached the state the test waits for");
    }

    [TestMethod]
    public void TheKeeperCarriesTheGoodOfTheFirstSlotToTheFlagWithItsDestinationAndReturns()
    {
        var game = World();
        game.CastleStock.PutOutstanding(Good.Plank, Bound);
        game.CastleStock.PutOutstanding(Good.Stone, null);

        RunUntil(game, () => Keeper(game).Activity is not BuiltCastle);

        game.CastleStock.FirstOutstanding.Good.Should().Be(Good.Stone, because: "the second slot has moved up");
        game.CastleStock.SecondOutstanding.IsFree.Should().BeTrue();

        RunUntil(game, () => !Place(game, 0).IsEmpty);

        Place(game, 0).Good.Should().Be(Good.Plank);
        Place(game, 0).Destination.Should().Be(Bound);

        RunUntil(game, () => !Place(game, 1).IsEmpty);

        Place(game, 1).Good.Should().Be(Good.Stone, because: "he returned and carried the next good out");
        Place(game, 1).Destination.Should().BeNull();

        RunUntil(game, () => Keeper(game).Activity is BuiltCastle);

        (Keeper(game).X, Keeper(game).Y, Keeper(game).Timer).Should().Be((15, 5, 0x3f));
        game.OccupiedMovementSlots.Should().NotContain(held => held.Slot == 0, because: "no node holds him inside");
    }

    [TestMethod]
    public void TheKeeperWaitsInsideWhileASettlerIsLeavingTheStorage()
    {
        var game = World();
        game.CastleStock.LeavingCount = 1;
        game.CastleStock.PutOutstanding(Good.Plank, Bound);

        GameBench.Run(game, 500);

        Keeper(game).Activity.Should().BeOfType<BuiltCastle>();
        game.CastleStock.FirstOutstanding.Good.Should().Be(Good.Plank);

        game.CastleStock.LeavingCount = 0;
        RunUntil(game, () => !Place(game, 0).IsEmpty);
    }

    [TestMethod]
    public void TheKeeperWaitsAtTheDoorWhileTheFlagIsFullAndStepsOutOnceAPlaceIsFree()
    {
        var game = World();
        for (var place = 0; place < Flag.PlaceCount; place++)
        {
            Place(game, place).Lay(Good.Log, null, null);
        }

        game.CastleStock.PutOutstanding(Good.Plank, Bound);
        GameBench.Run(game, 500);

        Keeper(game).Activity.Should().Be(new StepsOutWithGood { Good = Good.Plank, Destination = Bound });
        (Keeper(game).X, Keeper(game).Y).Should().Be((15, 5));

        Place(game, 3).Clear();
        RunUntil(game, () => !Place(game, 3).IsEmpty);

        Place(game, 3).Good.Should().Be(Good.Plank);
        Place(game, 3).Destination.Should().Be(Bound);
    }

    [TestMethod]
    public void TheKeeperWaitsAtTheDoorWhileASettlerStandsOnTheFlagsNode()
    {
        var game = World();
        var knight = game.StandKnight(FlagX, FlagY, 0);
        game.CastleStock.PutOutstanding(Good.Plank, Bound);
        GameBench.Run(game, 500);

        Keeper(game).Activity.Should().BeOfType<StepsOutWithGood>();
        Place(game, 0).IsEmpty.Should().BeTrue();

        game.Movement.Occupant(game.Map.Index(FlagX, FlagY)).Should().Be(knight);
        game.Movement.Release(game.Map.Index(FlagX, FlagY));
        RunUntil(game, () => !Place(game, 0).IsEmpty);
    }

    [TestMethod]
    public void ACastleUnderConstructionHoldsTwoGoodsUntilItsKeeperTakesHisPlace()
    {
        var game = World(built: false);
        game.CastleStock.PutOutstanding(Good.Plank, Bound);
        game.CastleStock.PutOutstanding(Good.Stone, null);
        GameBench.Run(game, 20);

        Keeper(game).Activity.Should().BeOfType<BuildsCastle>();
        game.CastleStock.FirstOutstanding.Good.Should().Be(Good.Plank);

        RunUntil(game, () => !Place(game, 1).IsEmpty);

        Place(game, 0).Good.Should().Be(Good.Plank);
        Place(game, 1).Good.Should().Be(Good.Stone);
    }

    [TestMethod]
    public void NobodyLeavesACastleUnderConstructionWhoseSettlerHoldsItsNode()
    {
        var game = World(built: false);
        GameBench.Apply(game, CommandKind.BuildRoad, FlagX, FlagY, [0, 0, 0, 0]).Should().BeTrue();

        RunUntil(game, () => game.CastleStock.LeavingCount == 1);
        RunUntil(game, () => Keeper(game).Activity is BuiltCastle);

        game.Settlers.Should()
            .OnlyContain(settler => settler.X == 15 && settler.Y == 5, because: "the road's carrier waits at the door");

        RunUntil(game, () => game.CastleStock.LeavingCount == 0);
        game.Settlers.Should().ContainSingle(settler => settler.X == FlagX && settler.Y == FlagY);
    }

    [TestMethod]
    public void AStorehouseHoldsTwoGoodsUntilItsKeeperArrivesAndCarriesBothOut()
    {
        var game = World();
        GameBench.Apply(game, CommandKind.BuildRoad, FlagX, FlagY, [0, 0, 0, 0]).Should().BeTrue();
        game.PlaceFinishedBuilding(BuildingType.Storehouse, 19, 5).Should().BeTrue();
        RunUntil(game, () => game.Storages.Count == 2);
        var storehouse = game.Storages[1];
        storehouse.PutOutstanding(Good.Plank, 0);
        storehouse.PutOutstanding(Good.Stone, 0);
        var building = game.Buildings[storehouse.BuildingSlot];
        int Laid() =>
            game.History.Events.All.Count(e =>
                e.Type == EventType.PutGood && e.Thing == game.History.FlagId(building.Flag)
            );

        RunUntil(game, () => building.WorkerInside, 20000);

        storehouse.SecondOutstanding.Good.Should().Be(Good.Stone, because: "no keeper has carried a good out yet");

        RunUntil(game, () => Laid() == 2);

        storehouse.FirstOutstanding.IsFree.Should().BeTrue();
        game.Settlers[building.Worker!.Value].Job.Should().Be(new CastleSettler());
        building.WorkerInside.Should().BeTrue();
        storehouse.LeavingCount.Should().Be(0);
    }

    // The hand-out fills the slots from the requests of three flags, and nothing but the keeper's arrival frees one for the third plank.
    [TestMethod]
    public void RequestsFillAStorehouseWithNoKeeperAndNoThirdGoodLeavesUntilHeArrives()
    {
        var game = World(handsOutGoods: true);
        GameBench.Apply(game, CommandKind.BuildRoad, FlagX, FlagY, [0, 0, 0, 0]).Should().BeTrue();
        GameBench.Apply(game, CommandKind.PlaceFlag, 20, 8).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, 20, 6, [2, 2]).Should().BeTrue();
        GameBench.Apply(game, CommandKind.PlaceFlag, 20, 4).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, 20, 6, [5, 5]).Should().BeTrue();
        GameBench.Apply(game, CommandKind.PlaceFlag, 20, 10).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, 20, 8, [2, 2]).Should().BeTrue();
        GameBench.Run(game, 3000);
        game.PlaceFinishedBuilding(BuildingType.Storehouse, 19, 5).Should().BeTrue();
        RunUntil(game, () => game.Storages.Count == 2);
        var storehouse = game.Storages[1];
        var building = game.Buildings[storehouse.BuildingSlot];
        storehouse.Add(Good.Plank, 5);
        // The castle serves nothing: both of its slots are taken, and its keeper waits while a settler is leaving.
        game.CastleStock.LeavingCount++;
        game.CastleStock.PutOutstanding(Good.Stone, null);
        game.CastleStock.PutOutstanding(Good.Stone, null);
        foreach (var y in new[] { 4, 8, 10 })
        {
            var flag = game.Flags.Single(candidate => candidate.X == 20 && candidate.Y == y);
            flag.AskFor(RequestWord.First, ConstructionTables.PlankClass);
            flag.RankRequest(RequestWord.First, 0x3e);
        }

        int HandedOut() =>
            game.History.Events.All.Count(e =>
                e.Type == EventType.Handout && e.Thing == game.History.FlagId(building.Flag)
            );

        RunUntil(game, () => !storehouse.SecondOutstanding.IsFree);
        building.WorkerInside.Should().BeFalse(because: "the keeper is still on his way");
        for (var tick = 0; tick < 5000 && !building.WorkerInside; tick++)
        {
            (storehouse.Planks, HandedOut())
                .Should()
                .Be((3, 2), because: "both slots are taken, so no third good leaves");
            game.Tick();
        }

        building.WorkerInside.Should().BeTrue(because: "the keeper arrives");
        RunUntil(game, () => HandedOut() == 3);
    }
}
