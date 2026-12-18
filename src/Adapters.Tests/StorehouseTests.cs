using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// A storehouse from its site to its keeper, on made-up tables with the castle's hand-out on (docs/rules/storehouse.md): the site at 14,8
// with its flag at 15,9 (slot 4), which a road joins to the castle's flag. The needs, 3 planks and 2 stones, and their order are made-up
// values here. The values of the original's handler are in the recordings of storehouse-stands.txt, which StorehouseStandsTests replays.
[TestClass]
public sealed class StorehouseTests
{
    const int SiteX = 14;
    const int SiteY = 8;
    const int Planks = 3;
    const int Stones = 2;

    static Game World(
        bool site = true,
        int slots = int.MaxValue,
        System.Collections.Generic.IReadOnlyList<Job>? castleSettlers = null
    )
    {
        var needs = ConstructionTables.Needs();
        needs[2 * TestCatalog.CodeOf(BuildingType.Storehouse)] = Planks;
        needs[2 * TestCatalog.CodeOf(BuildingType.Storehouse) + 1] = Stones;
        var order = ConstructionTables.MaterialOrder();
        order[TestCatalog.CodeOf(BuildingType.Storehouse)] = 0x000c;
        var game = ConstructionWorld.Create(
            ConstructionTables.Tables(needs: needs, materialOrder: order),
            handsOutGoods: true,
            castleSettlers: castleSettlers
        );
        game.Storages.Limit = slots;
        game.CastleStock.Add(ConstructionTables.DiggerTool);
        for (var count = 0; count < 5; count++)
        {
            game.CastleStock.Add(Good.Plank);
            game.CastleStock.Add(Good.Stone);
        }

        ConstructionWorld.Do(game, CommandKind.PlaceFlag, 15, 9);
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]);
        if (site)
        {
            ConstructionWorld.Site(game, BuildingType.Storehouse, SiteX, SiteY);
        }

        return game;
    }

    static Building Storehouse(Game game) => game.Buildings.Single(b => b.Type == BuildingType.Storehouse);

    static void RunUntil(Game game, System.Func<bool> done, int limit = 60000)
    {
        for (var tick = 0; tick < limit && !done(); tick++)
        {
            game.Tick();
        }

        var site = game.Buildings.FirstOrDefault(b => b.Type == BuildingType.Storehouse);
        done()
            .Should()
            .BeTrue(
                because: $"the run reached the state the test waits for: items {game.Storages.Count}, constructing {site?.Constructing}, "
                    + $"progress {site?.Progress}, inside {site?.WorkerInside}, onTheWay {site?.WorkerOnTheWay}, atWork {site?.AtWork}, planksLeft {site?.Site?.Planks}, stonesLeft {site?.Site?.Stones}, fill {site?.FillLow}, "
                    + $"castle planks {game.CastleStock.Planks} stones {game.CastleStock.Stones}, tick {game.TickCount}"
            );
    }

    [TestMethod]
    public void AStorehouseSiteIsBuiltFromPlanksAndStonesThenItsKeeperArrivesAndItBecomesAStorage()
    {
        var game = World();
        var building = Storehouse(game);
        var planks = game.CastleStock.Planks;
        var stones = game.CastleStock.Stones;

        RunUntil(game, () => game.Flags[building.Flag].IsStorage);

        building.Constructing.Should().BeFalse(because: "the storehouse is built");
        game.CastleStock.Planks.Should().Be(planks - Planks, because: "the site took its planks");
        game.CastleStock.Stones.Should().Be(stones - Stones, because: "and its stones");
        var item = game.Storages[1];
        item.Player.Should().Be(0);
        item.BuildingSlot.Should().Be(1, because: "the item holds the building's slot");
        item.FlagSlot.Should().Be(building.Flag, because: "and the flag's");
        var keeper = game.Settlers[building.Worker];
        keeper.Job.Should().Be(new CastleSettler(), because: "the keeper becomes the storage's goods settler");
        keeper.Activity.Should().BeOfType<BuiltCastle>(because: "in the state 12");
        keeper.Timer.Should().Be(0x3f);
        building.WorkerInside.Should().BeTrue();
    }

    [TestMethod]
    public void AStorehouseWithNoFreeItemStaysABuildingWithNoStorageAndAsksForNoKeeper()
    {
        var game = World(slots: 1);
        var building = Storehouse(game);

        RunUntil(game, () => !building.Constructing);
        ConstructionWorld.Run(game, 3000);

        game.Storages.Count.Should().Be(1, because: "the table holds the castle only");
        building.AtWork.Should().BeFalse(because: "the building has no item");
        building.WorkerOnTheWay.Should().BeFalse(because: "no keeper is asked for");
        building.WorkerInside.Should().BeFalse();
        game.Flags[building.Flag].IsStorage.Should().BeFalse();
    }

    [TestMethod]
    public void ASettlerThatWalksInWhileTheStorehouseWaitsForItsKeeperDoesNotBecomeTheKeeper()
    {
        var game = World(site: false);
        game.PlaceFinishedBuilding(BuildingType.Storehouse, SiteX, SiteY).Should().BeTrue();
        var building = Storehouse(game);
        var flag = game.Flags[building.Flag];
        RunUntil(game, () => building.AtWork);
        building.WorkerOnTheWay.Should().BeFalse(because: "the first turn took the item and asks for no keeper yet");
        var slot = game.Settlers.Select((settler, at) => (settler, at)).First(x => x.settler.Job is Jobless).at;
        var walker = game.Settlers[slot];
        walker.TakeUp(new Carrier());
        walker.X = flag.X;
        walker.Y = flag.Y;
        walker.Activity = new Walks
        {
            Errand = new ToBuilding { At = building.Flag },
            Heading = new Heading { Value = 0 },
        };
        walker.Timer = 0;

        var inside = false;
        for (var tick = 0; tick < 30 && !inside; tick++)
        {
            game.Tick();
            inside = walker.X == building.X && walker.Y == building.Y;
        }

        inside.Should().BeTrue(because: "the settler passed the door");
        ConstructionWorld.Run(game, 300);

        building.WorkerInside.Should().BeFalse(because: "the settler was not asked for");
        building.WorkerOnTheWay.Should().BeTrue(because: "the storehouse still waits for the keeper it asked for");
        building.Worker.Should().NotBe(slot);
        game.Flags[building.Flag].IsStorage.Should().BeFalse();
        walker.Job.Should().Be(new Carrier(), because: "the walker is no goods settler of the storehouse");
    }

    [TestMethod]
    public void ASettlerThatWalksInWhileTheKeeperIsOnTheWayDoesNotTakeHisPlace()
    {
        var game = World(site: false);
        game.PlaceFinishedBuilding(BuildingType.Storehouse, SiteX, SiteY).Should().BeTrue();
        var building = Storehouse(game);
        var flag = game.Flags[building.Flag];
        RunUntil(game, () => building.WorkerOnTheWay);
        var keeperSlot = game
            .Settlers.Select((settler, at) => (settler, at))
            .Single(x => x.settler.Activity.GoingTo is ToBuilding { At: var at } && at == building.Flag)
            .at;
        var slot = game.Settlers.Select((settler, at) => (settler, at)).First(x => x.settler.Job is Jobless).at;
        var walker = game.Settlers[slot];
        walker.TakeUp(new Carrier());
        walker.X = flag.X;
        walker.Y = flag.Y;
        walker.Activity = new Walks
        {
            Errand = new ToBuilding { At = building.Flag },
            Heading = new Heading { Value = 0 },
        };
        walker.Timer = 0;

        var inside = false;
        for (var tick = 0; tick < 30 && !inside; tick++)
        {
            game.Tick();
            inside = walker.X == building.X && walker.Y == building.Y;
        }

        inside.Should().BeTrue(because: "the settler passed the door while the keeper walks");
        building.Worker.Should().NotBe(slot, because: "the settler is no worker of the storehouse");
        building.WorkerOnTheWay.Should().BeTrue(because: "the keeper is still on his way");
        game.Settlers[keeperSlot].Activity.GoingTo.Should().BeOfType<ToBuilding>();

        // The walker holds the door node (its start routine does nothing for him); he stands elsewhere now, and the storehouse's tail frees the node.
        walker.X = SiteX + 4;
        walker.Activity = new WaitsInCastle { Storage = 0 };

        RunUntil(game, () => game.Flags[building.Flag].IsStorage);

        building.Worker.Should().Be(keeperSlot, because: "the settler the storehouse asked for becomes its keeper");
        game.Settlers[keeperSlot].Job.Should().Be(new CastleSettler());
        walker.Job.Should().Be(new Carrier(), because: "the walker is no goods settler of the storehouse");
    }

    [TestMethod]
    public void TheFirstTurnTakesTheItemAndEndsBeforeTheTailWhichTheNextTurnRuns()
    {
        var game = World(site: false);
        game.PlaceFinishedBuilding(BuildingType.Storehouse, SiteX, SiteY).Should().BeTrue();
        var building = Storehouse(game);
        // A knight that waits in the castle holds the building's node in the settler table and stands elsewhere.
        var stranger = game.StandKnight(SiteX, SiteY, 0);
        game.Settlers[stranger].X = SiteX + 4;
        bool Held() => game.OccupiedMovementSlots.Any(held => held.Slot == stranger);

        RunUntil(game, () => building.AtWork);

        Held().Should().BeTrue(because: "the first turn ends before the tail (0x42ed85), which clears the node's link");

        ConstructionWorld.Run(game, 200);

        Held()
            .Should()
            .BeFalse(because: "the next turn runs the tail, which clears the link of a settler that stands elsewhere");
    }

    [TestMethod]
    public void AGoodHandedIntoAStorehouseWithItsKeeperIsStockedInTheStorehousesItemAndNotTheCastles()
    {
        var game = World(site: false);
        game.PlaceFinishedBuilding(BuildingType.Storehouse, SiteX, SiteY).Should().BeTrue();
        var building = Storehouse(game);
        RunUntil(game, () => game.Flags[building.Flag].IsStorage);
        var castle = game.Storages[0];
        var logs = castle.Count(Good.Log);

        game.LayGood(game.Buildings[0].Flag, 0, Good.Log, destination: building.Flag);

        ConstructionWorld.Run(game, 3000);

        game.Storages[1].Count(Good.Log).Should().Be(1, because: "the storehouse's item counts the log");
        castle.Count(Good.Log).Should().Be(logs, because: "the castle's item does not count the log");
    }

    [TestMethod]
    public void TheStorehousesTailAddsTheGoldOfItsItemToThePlayersSumOfCastleGold()
    {
        var game = World(site: false);
        game.PlaceFinishedBuilding(BuildingType.Storehouse, SiteX, SiteY).Should().BeTrue();
        var building = Storehouse(game);
        RunUntil(game, () => game.Flags[building.Flag].IsStorage);
        game.Players.CastleGold[0] = 0;
        ConstructionWorld.Run(game, 200);
        var castleAlone = game.Players.CastleGold[0];

        game.Storages[1].Add(Good.Gold, 3);
        game.Players.CastleGold[0] = 0;
        ConstructionWorld.Run(game, 200);

        game.Players.CastleGold[0]
            .Should()
            .BeGreaterThan(castleAlone, because: "the storehouse's turn ends in the tail that adds its gold");
    }

    static System.Collections.Generic.List<int> CountdownOver(Game game, int ticks)
    {
        var seen = new System.Collections.Generic.List<int>();
        for (var tick = 0; tick < ticks; tick++)
        {
            game.Tick();
            if (seen.Count == 0 || seen[^1] != game.Players.JoblessCountdown[0])
            {
                seen.Add(game.Players.JoblessCountdown[0]);
            }
        }

        return seen;
    }

    // The tail (0x42edb9) counts the countdown down only where the item holds no settler without a job (the word +0x40).
    [TestMethod]
    public void TheTailCountsTheJoblessRequestDownAndStartsItAgainAtFiveWhereTheItemHoldsNoSettlerWithoutAJob()
    {
        var game = World(site: false, castleSettlers: ConstructionWorld.CastleJobsWithout(new Jobless()));
        game.Storages[0].JoblessCount.Should().Be(0, because: "the castle holds no settler without a job");

        var seen = CountdownOver(game, 400);

        seen.Should().Contain(0).And.Contain(PlayerBlocks.JoblessCountdownStart);
        for (var i = 1; i < seen.Count; i++)
        {
            seen[i].Should().Be(seen[i - 1] == 0 ? PlayerBlocks.JoblessCountdownStart : seen[i - 1] - 1);
        }
    }

    // The tail's countdown runs only where the item's byte 1 has neither empty-out bit (0x42ede2: the mask 0x0a).
    [TestMethod]
    [DataRow(StorageSwitch.Goods)]
    [DataRow(StorageSwitch.Settlers)]
    public void TheTailLeavesTheCountdownAloneForAnEmptyingStorage(StorageSwitch which)
    {
        var game = World(site: false, castleSettlers: ConstructionWorld.CastleJobsWithout(new Jobless()));
        if (which == StorageSwitch.Goods)
        {
            game.Storages[0].GoodsSwitch = SwitchMode.EmptyOut;
        }
        else
        {
            game.Storages[0].SettlersSwitch = SwitchMode.EmptyOut;
        }

        CountdownOver(game, 400).Should().Equal([0]);
    }

    [TestMethod]
    [DataRow(StorageSwitch.Goods)]
    [DataRow(StorageSwitch.Settlers)]
    public void TheTailCountsDownForARefusingStorage(StorageSwitch which)
    {
        var game = World(site: false, castleSettlers: ConstructionWorld.CastleJobsWithout(new Jobless()));
        if (which == StorageSwitch.Goods)
        {
            game.Storages[0].GoodsSwitch = SwitchMode.Refuse;
        }
        else
        {
            game.Storages[0].SettlersSwitch = SwitchMode.Refuse;
        }

        CountdownOver(game, 400).Should().Contain(PlayerBlocks.JoblessCountdownStart);
    }

    [TestMethod]
    public void TheTailKeepsTheCountdownWhileTheItemHoldsASettlerWithoutAJob()
    {
        var game = World(site: false);
        game.Storages[0]
            .JoblessCount.Should()
            .BePositive(because: "the castle's first settlers include some without a job");

        var seen = CountdownOver(game, 400);

        seen.Should()
            .Equal(
                [0],
                because: "the countdown is 0 at the start, and the tail leaves it while a settler without a job waits"
            );
    }

    const string Layout = """
        "castle": {"x": 10, "y": 10},
        "flags": [{"x": 14, "y": 11}],
        "roads": [{"x": 11, "y": 11, "directions": [0, 0, 0]}],
        """;

    static (Game Game, string? Problem) Applied(string buildings)
    {
        var read = OpenSettlers.Simulation.Layout.Read(LayoutText.Text(extra: "\n" + Layout + buildings), "test.jsonc");
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        var game = GameFactory.Create(ConstructionTables.Tables(), read.Layout!.BuildMap());

        return (game, read.Layout.Apply(game));
    }

    [TestMethod]
    public void ALayoutStandsAFinishedStorehouseWithItsKeeperWalkedInFromTheCastle()
    {
        var (game, problem) = Applied(""" "buildings": [{"type": "storehouse", "x": 13, "y": 10}] """);

        problem.Should().BeNull();
        var building = Storehouse(game);
        building.Constructing.Should().BeFalse(because: "a layout's building stands finished");
        building.WorkerInside.Should().BeTrue(because: "the keeper has walked in");
        building.WorkerOnTheWay.Should().BeFalse();
        var keeper = game.Settlers[building.Worker];
        keeper
            .Job.Should()
            .Be(new Carrier(), because: "he is the carrier the castle gave until his start routine runs");

        ConstructionWorld.Run(game, 600);

        game.Storages.Count.Should().Be(2, because: "the building's first turn took its item");
        game.Flags[building.Flag].IsStorage.Should().BeTrue(because: "the keeper's start marked the flag");
        game.Settlers[building.Worker].Job.Should().Be(new CastleSettler());
    }

    [TestMethod]
    public void AStorehouseEntryOnANodeThePlacementRefusesFailsWithTheEntryNamedAndNoChange()
    {
        var (game, problem) = Applied(""" "buildings": [{"type": "storehouse", "x": 10, "y": 10}] """);

        problem.Should().StartWith("test.jsonc: buildings[0]: the node is no site for a building");
        game.Buildings.Count(b => b.Type == BuildingType.Storehouse).Should().Be(0);
    }
}
