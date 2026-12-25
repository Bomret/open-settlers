using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Storage;

// The storages' hand-out of goods to the requests of building sites (the phase routine 0x42965c, docs/rules/construction-materials.md):
// once in each phase cycle the order of the steps is drawn, and for each step a storage hands one good of its stock into a free
// outstanding slot, bound for the flag whose request of the step's class ranks highest, over the roads that hold a carrier. An emptying
// storage hands out with no destination. Flags, sites, and storages made by hand, with made-up tables; the program's order and ranks are
// in ConstructionMaterialsTests.
[TestClass]
public sealed class StorageDistributionTests
{
    const int East = 0;
    const int West = 3;
    const int Planks = 8;
    const int Stones = 10;

    sealed record Rig
    {
        public required BehaviourBench Bench { get; init; }

        public required StorageItem Castle { get; init; }

        public required StorageDistribution Distribution { get; init; }

        public required GoodsTransport Goods { get; init; }
    }

    // Flag 0 is the castle's; flags 1 and 2 are sites' flags on roads that hold a carrier (flag 2 beyond flag 1). The castle holds
    // the planks and stones given. A flagCount below 3 leaves out the last flags and their roads, and withCastle false leaves the
    // castle unplaced.
    static Rig Started(
        int planks,
        int stones,
        ushort draw = 2,
        bool carriers = true,
        RuleTables? tables = null,
        int[]? food = null,
        int flagCount = 3,
        bool withCastle = true
    )
    {
        var bench = new BehaviourBench(tables ?? ConstructionTables.Tables(), draw);
        for (var column = 0; column < flagCount; column++)
        {
            bench.Flags.Add(4 + 2 * column, 4);
        }

        if (flagCount > 1)
        {
            bench.Join(0, East, 1, West, carrier: carriers);
        }

        if (flagCount > 2)
        {
            bench.Join(1, East, 2, West, carrier: carriers);
        }

        var stock = new Dictionary<Good, int>
        {
            [TestCatalog.GoodOf(Planks)] = planks,
            [TestCatalog.GoodOf(Stones)] = stones,
        };
        for (var index = 0; index < (food?.Length ?? 0); index++)
        {
            stock[TestCatalog.GoodOf(FoodGoods[index])] = food![index];
        }

        var castle = new StorageItem(bench.Tables.Catalog);
        if (withCastle)
        {
            castle.Place(stock);
            // The bench's flag 0 stands for the castle's flag.
            castle.Anchor(0, 0);
        }

        var goods = new GoodsTransport(bench.Movement, bench.Flags, bench.Roads, bench.History, bench.Buildings);
        var distribution = new StorageDistribution(
            bench.Tables,
            [castle],
            bench.Flags,
            bench.Roads,
            bench.Buildings,
            bench.Settlers,
            bench.Draws,
            bench.History
        );

        return new Rig
        {
            Bench = bench,
            Castle = castle,
            Distribution = distribution,
            Goods = goods,
        };
    }

    static Building Site(Rig rig, int flag, byte plankRank, byte stoneRank = 0)
    {
        rig.Bench.Flags[flag].AskFor(RequestWord.First, ConstructionTables.PlankClass);
        rig.Bench.Flags[flag].RankRequest(RequestWord.First, plankRank);
        rig.Bench.Flags[flag].AskFor(RequestWord.Second, ConstructionTables.StoneClass);
        rig.Bench.Flags[flag].RankRequest(RequestWord.Second, stoneRank);
        var site = new Building(BuildingType.Woodcutter, 3 + 2 * flag, 3, flag, constructing: true)
        {
            Progress = 1,
            Site = new BuildingSite
            {
                Planks = 2,
                Stones = 0,
                TargetHeight = 1,
            },
        };
        rig.Bench.Buildings.Add(site);

        return site;
    }

    [TestMethod]
    public void TheCastleHandsAPlankToTheSiteThatAsksAndItsCountFalls()
    {
        var rig = Started(planks: 5, stones: 0);
        var site = Site(rig, 1, 0x3e);

        rig.Distribution.Run();

        rig.Castle.Planks.Should().Be(4);
        rig.Castle.FirstOutstanding.Should()
            .Be(
                new OutstandingSlot { Good = TestCatalog.GoodOf(Planks), Destination = 1 },
                because: "the plank waits in the first slot, bound for the site's flag"
            );
        rig.Castle.SecondOutstanding.IsFree.Should().BeTrue();
        rig.Bench.Flags[0].FirstEmptyPlace().Should().Be(0, because: "the keeper has not carried it out yet");
        site.FillLow.Should().Be(1, because: "and counted on its way to the site");
        ((int)rig.Bench.Flags[1].RequestOf(RequestWord.First).Rank)
            .Should()
            .Be(0, because: "the request that was served keeps no rank");
    }

    [TestMethod]
    public void AStorageServesTwoRequestsIntoItsSlotsAndNoThirdUntilTheSecondSlotIsFree()
    {
        var rig = Started(planks: 5, stones: 0);
        Site(rig, 1, 0x1e);
        Site(rig, 2, 0x3e);
        rig.Distribution.Run();
        rig.Bench.Draws.Enqueue(2);
        rig.Distribution.Run();

        rig.Castle.FirstOutstanding.Destination.Should().Be(2);
        rig.Castle.SecondOutstanding.Should()
            .Be(new OutstandingSlot { Good = TestCatalog.GoodOf(Planks), Destination = 1 });

        rig.Bench.Flags[2].RankRequest(RequestWord.First, 0x3e);
        rig.Bench.Draws.Enqueue(2);
        rig.Distribution.Run();

        rig.Castle.Planks.Should().Be(3, because: "a storage with both slots taken is not listed");
        ((int)rig.Bench.Flags[2].RequestOf(RequestWord.First).Rank).Should().Be(0x3e, because: "the request stands");

        rig.Castle.SecondOutstanding = default;
        rig.Bench.Draws.Enqueue(2);
        rig.Distribution.Run();

        rig.Castle.Planks.Should().Be(2);
        rig.Castle.SecondOutstanding.Destination.Should().Be(2);
    }

    // The direct path of the hand-out (0x42a250): it reads the settler the served building names as its worker and not the storage's keeper, and it writes the
    // constant 0x3c as the word of the destination, which is the engine's flag slot 59. A building with no worker names none (the original's word 0,
    // its dummy settler).
    [TestMethod]
    [DataRow(true, 0, true)]
    [DataRow(true, 1, false)]
    [DataRow(false, 0, false)]
    public void AKeeperTheServedBuildingNamesAsItsWorkerTakesTheGoodAtOnceWhileNoSettlerIsLeaving(
        bool named,
        int leaving,
        bool taken
    )
    {
        var rig = Started(planks: 5, stones: 0);
        var keeper = new Settler(new CastleSettler(), 0, 3, 3, 0, new BuiltCastle());
        rig.Bench.Settlers[0].Activity = new BuiltCastle();
        var site = Site(rig, 1, 0x3e);
        site.Worker = named ? rig.Bench.Settlers.Add(keeper) : null;
        rig.Castle.LeavingCount = leaving;

        rig.Distribution.Run();

        var plank = TestCatalog.GoodOf(Planks);
        rig.Castle.FirstOutstanding.Should()
            .Be(
                taken ? new OutstandingSlot { Good = Good.None } : new OutstandingSlot { Good = plank, Destination = 1 }
            );
        keeper
            .Activity.Should()
            .Be(taken ? new StepsOutWithGood { Good = plank, Destination = 59 } : new BuiltCastle());
        rig.Bench.Settlers[0].Activity.Should().Be(new BuiltCastle());
    }

    [TestMethod]
    public void TheDirectPathTakesTheSettlerOfTheSlot0WhereTheServedBuildingNamesHim()
    {
        var rig = Started(planks: 5, stones: 0);
        rig.Bench.Settlers[0].Activity = new BuiltCastle();
        Site(rig, 1, 0x3e).Worker = 0;

        rig.Distribution.Run();

        rig.Bench.Settlers[0]
            .Activity.Should()
            .Be(new StepsOutWithGood { Good = TestCatalog.GoodOf(Planks), Destination = 59 });
    }

    [TestMethod]
    public void AnEmptyingCastlePutsTheGoodOfTheHighestEvacuationRankInItsSlotsWithNoDestination()
    {
        var rig = Started(planks: 5, stones: 1);
        rig.Castle.GoodsSwitch = SwitchMode.EmptyOut;
        Site(rig, 1, 0x3e);

        rig.Distribution.Run();

        rig.Castle.FirstOutstanding.Should()
            .Be(
                new OutstandingSlot { Good = TestCatalog.GoodOf(Stones), Destination = null },
                because: "the stone ranks above the plank in the made-up order (10 over 8), and no site is served from an emptying storage"
            );
        rig.Castle.SecondOutstanding.Should()
            .Be(
                new OutstandingSlot { Good = TestCatalog.GoodOf(Planks), Destination = null },
                because: "the plank follows at the next step, when no stone is left"
            );
        rig.Bench.Flags[0].FirstEmptyPlace().Should().Be(0, because: "the keeper has not carried a good out yet");
    }

    [TestMethod]
    public void AnEmptyingStorageWithBothSlotsTakenTakesNoGoodFromItsStock()
    {
        var rig = Started(planks: 5, stones: 0);
        rig.Castle.GoodsSwitch = SwitchMode.EmptyOut;
        rig.Distribution.Run();
        rig.Bench.Draws.Enqueue(2);
        rig.Distribution.Run();

        rig.Castle.Planks.Should().Be(3, because: "the first run fills both slots, and the second finds them taken");

        rig.Castle.TakeOutstanding();
        rig.Bench.Draws.Enqueue(2);
        rig.Distribution.Run();

        rig.Castle.Planks.Should().Be(2, because: "one slot is free again");
    }

    [TestMethod]
    public void AGoodsSwitchOfRefuseLeavesTheStorageServingItsSites()
    {
        var rig = Started(planks: 5, stones: 0);
        rig.Castle.GoodsSwitch = SwitchMode.Refuse;
        Site(rig, 1, 0x3e);

        rig.Distribution.Run();

        rig.Castle.Planks.Should().Be(4);
        rig.Castle.FirstOutstanding.Destination.Should().Be(1);
    }

    // The chain of flags 0 to 3: the castle's flag 0 and a storehouse's flag 3 at its ends, a site on each flag between them. The castle holds
    // the planks and stones given, the storehouse those given for it.
    static (Rig Rig, StorageItem Storehouse, StorageDistribution Both) WithStorehouse(
        int storehousePlanks,
        int castlePlanks = 5,
        byte nearRank = 0x3e,
        byte farRank = 0x3e
    )
    {
        var rig = Started(planks: castlePlanks, stones: 0, flagCount: 3);
        rig.Bench.Flags.Add(10, 4);
        rig.Bench.Join(2, East, 3, West, carrier: true);
        var storehouse = new StorageItem(rig.Bench.Tables.Catalog);
        storehouse.Place(new Dictionary<Good, int> { [TestCatalog.GoodOf(Planks)] = storehousePlanks });
        storehouse.Anchor(1, 3);
        Site(rig, 1, nearRank);
        Site(rig, 2, farRank);
        var both = new StorageDistribution(
            rig.Bench.Tables,
            [rig.Castle, storehouse],
            rig.Bench.Flags,
            rig.Bench.Roads,
            rig.Bench.Buildings,
            rig.Bench.Settlers,
            rig.Bench.Draws,
            rig.Bench.History
        );

        return (rig, storehouse, both);
    }

    [TestMethod]
    public void EachStorageServesTheSiteItsOwnSearchReachedFirstAndTheLastListedHandsOutFirst()
    {
        var (rig, storehouse, both) = WithStorehouse(storehousePlanks: 5);

        both.Run();

        rig.Bench.History.Events.All.Where(e => e.Type == EventType.Handout)
            .Select(e => e.Thing)
            .Should()
            .Equal(
                [rig.Bench.History.FlagId(3), rig.Bench.History.FlagId(0)],
                because: "one plank each, from the storehouse (listed last) and then from the castle"
            );
        rig.Castle.Planks.Should().Be(4);
        storehouse.Planks.Should().Be(4);
        rig.Castle.FirstOutstanding.Destination.Should().Be(1, because: "the castle reaches the site on flag 1 first");
        storehouse
            .FirstOutstanding.Should()
            .Be(
                new OutstandingSlot { Good = TestCatalog.GoodOf(Planks), Destination = 2 },
                because: "the storehouse reaches the site on flag 2 first"
            );
    }

    [TestMethod]
    public void AStorageWithNoStockOfTheGoodIsNotListedAndTheCastleServesTheFarSiteOfTheHigherRank()
    {
        var (rig, storehouse, both) = WithStorehouse(storehousePlanks: 0, nearRank: 0x20, farRank: 0xe0);

        both.Run();

        storehouse.Planks.Should().Be(0);
        rig.Castle.Planks.Should().Be(4, because: "the castle alone serves, one plank for the step");
        rig.Castle.FirstOutstanding.Destination.Should()
            .Be(2, because: "the near rank 0x20 has grown to 0x29 by the second level, below the far rank 0xe0");
    }

    [TestMethod]
    public void TheFirstSearchToReachAFlagLabelsItSoTheStorehouseFindsNoSiteTheCastleReachedFirst()
    {
        // The only site that asks (rank above 15) is on flag 1: one flag from the castle's, two from the storehouse's. The castle's search
        // marks flag 1 at the first level, so the storehouse's search, which marks flag 2, finds no request.
        var (rig, storehouse, both) = WithStorehouse(storehousePlanks: 5, farRank: 0);

        both.Run();

        rig.Castle.Planks.Should().Be(4);
        storehouse.Planks.Should().Be(5, because: "the storehouse's search has no request to find");
        rig.Bench.History.Events.All.Count(e => e.Type == EventType.Handout).Should().Be(1);
    }

    // The food step of the program's orders hands out the one of the food goods 1, 3, and 6 that the castle holds most of.
    static readonly int[] FoodGoods = [1, 3, 6];

    [TestMethod]
    public void TwoStoragesHandOutInOnePassWithOneDrawStepByStepAcrossBoth()
    {
        // Player 0's castle serves the site on flag 1; player 1's castle, on flag 2 with its own road to flag 3, serves the site on flag 3.
        var rig = Started(planks: 5, stones: 5, flagCount: 2);
        rig.Bench.Flags.Add(4, 10, 1);
        rig.Bench.Flags.Add(6, 10, 1);
        rig.Bench.Join(2, East, 3, West, carrier: true);
        var second = new StorageItem(rig.Bench.Tables.Catalog, 1);
        second.Place(new Dictionary<Good, int> { [TestCatalog.GoodOf(Planks)] = 5, [TestCatalog.GoodOf(Stones)] = 5 });
        second.Anchor(1, 2);
        Site(rig, 1, 0x3e, 0x3e);
        Site(rig, 3, 0x3e, 0x3e);
        var distribution = new StorageDistribution(
            rig.Bench.Tables,
            [rig.Castle, second],
            rig.Bench.Flags,
            rig.Bench.Roads,
            rig.Bench.Buildings,
            rig.Bench.Settlers,
            rig.Bench.Draws,
            rig.Bench.History
        );

        distribution.Run();

        rig.Bench.Draws.Taken.Should().Be(1, because: "one draw picks the order for the pass");
        rig.Bench.History.Events.All.Where(e => e.Type == EventType.Handout)
            .Select(e => e.Thing)
            .Should()
            .Equal(
                [
                    rig.Bench.History.FlagId(2),
                    rig.Bench.History.FlagId(0),
                    rig.Bench.History.FlagId(2),
                    rig.Bench.History.FlagId(0),
                ],
                because: "each step goes through both storages, the higher player's first, before the next step starts"
            );
        foreach (var (castle, site) in new[] { (rig.Castle, 1), (second, 3) })
        {
            castle.Planks.Should().Be(4);
            castle.Count(TestCatalog.GoodOf(Stones)).Should().Be(4);
            castle
                .FirstOutstanding.Should()
                .Be(
                    new OutstandingSlot { Good = TestCatalog.GoodOf(Planks), Destination = site },
                    because: "the plank step is first"
                );
            castle
                .SecondOutstanding.Should()
                .Be(new OutstandingSlot { Good = TestCatalog.GoodOf(Stones), Destination = site });
        }
    }

    [TestMethod]
    public void AFoodStepHandsOutTheFoodGoodTheCastleHoldsMostOf()
    {
        var food = new GoodClass { Class = 7, Word = RequestWord.First };
        var tables = MadeProgram.MadeTables(
            distribution:
            [
                [new DistributionStep { Class = food, Goods = [.. FoodGoods.Select(TestCatalog.GoodOf)] }],
                [],
                [],
            ]
        );
        var rig = Started(planks: 0, stones: 0, tables: tables, food: [2, 5, 3]);
        rig.Bench.Flags[1].AskFor(RequestWord.First, food);
        rig.Bench.Flags[1].RankRequest(RequestWord.First, 0x3e);

        rig.Distribution.Run();

        rig.Castle.FirstOutstanding.Good.Should()
            .Be(TestCatalog.GoodOf(3), because: "the good 3, of which the castle holds 5, is handed out");
        rig.Castle.Count(TestCatalog.GoodOf(3)).Should().Be(4, because: "its count fell by one");
        rig.Castle.Count(TestCatalog.GoodOf(1)).Should().Be(2, because: "the other foods stay");
        rig.Castle.Count(TestCatalog.GoodOf(6)).Should().Be(3, because: "the other foods stay");
    }

    // Among equal counts the pick keeps the step's own order, whatever the goods' names or codes order: the step lists meat, fish,
    // bread, so the meat goes (the names would say bread, the codes fish).
    [TestMethod]
    public void AFoodStepWithEqualCountsHandsOutTheFirstGoodOfItsOwnOrder()
    {
        var food = new GoodClass { Class = 7, Word = RequestWord.First };
        var tables = MadeProgram.MadeTables(
            distribution:
            [
                [new DistributionStep { Class = food, Goods = [Good.Meat, Good.Fish, Good.Bread] }],
                [],
                [],
            ]
        );
        var rig = Started(planks: 0, stones: 0, tables: tables, food: [4, 4, 4]);
        rig.Bench.Flags[1].AskFor(RequestWord.First, food);
        rig.Bench.Flags[1].RankRequest(RequestWord.First, 0x3e);

        rig.Distribution.Run();

        rig.Castle.FirstOutstanding.Good.Should().Be(Good.Meat);
        rig.Castle.Count(Good.Meat).Should().Be(3);
        rig.Castle.Count(Good.Fish).Should().Be(4);
        rig.Castle.Count(Good.Bread).Should().Be(4);
    }

    [TestMethod]
    public void WithNoPlankInStockTheRequestStands()
    {
        var rig = Started(planks: 0, stones: 0);
        var site = Site(rig, 1, 0x3e);

        rig.Distribution.Run();

        site.FillLow.Should().Be(0);
        ((int)rig.Bench.Flags[1].RequestOf(RequestWord.First).Rank)
            .Should()
            .Be(0x3e, because: "the request is still asked");
        rig.Castle.FirstOutstanding.IsFree.Should().BeTrue();
    }

    [TestMethod]
    public void ThePlankThatLaterReachesStorageGoesOutToTheStandingRequest()
    {
        var rig = Started(planks: 0, stones: 0);
        var site = Site(rig, 1, 0x3e);
        rig.Distribution.Run();
        site.FillLow.Should().Be(0);

        rig.Castle.Add(Good.Plank);
        rig.Bench.Draws.Enqueue(2);
        rig.Distribution.Run();

        site.FillLow.Should().Be(1);
        rig.Castle.Planks.Should().Be(0);
    }

    [TestMethod]
    public void OfTwoSitesTheHigherRankIsServedFirstAndTheNextCycleServesTheOther()
    {
        var rig = Started(planks: 5, stones: 0);
        var near = Site(rig, 1, 0x1e);
        var far = Site(rig, 2, 0x3e);

        rig.Distribution.Run();

        far.FillLow.Should().Be(1, because: "the higher rank is served though it is farther (0x1e grows to 0x26 only)");
        near.FillLow.Should().Be(0);

        rig.Bench.Draws.Enqueue(2);
        rig.Distribution.Run();

        near.FillLow.Should().Be(1, because: "the request of the nearer site, the only one left, is served next");
        rig.Castle.Planks.Should().Be(3);
    }

    [TestMethod]
    public void TheDrawPicksTheOrderOfTheStepsAndSoWhichGoodTakesTheFirstSlot()
    {
        var planksFirst = Started(planks: 5, stones: 5, draw: 2);
        Site(planksFirst, 1, 0x3e, 0x3e);
        planksFirst.Distribution.Run();

        planksFirst.Castle.FirstOutstanding.Good.Should().Be(TestCatalog.GoodOf(Planks));
        planksFirst.Castle.SecondOutstanding.Good.Should().Be(TestCatalog.GoodOf(Stones));

        var stonesFirst = Started(planks: 5, stones: 5, draw: 0);
        Site(stonesFirst, 1, 0x3e, 0x3e);
        stonesFirst.Distribution.Run();

        stonesFirst.Castle.FirstOutstanding.Good.Should().Be(TestCatalog.GoodOf(Stones));
        stonesFirst.Castle.SecondOutstanding.Good.Should().Be(TestCatalog.GoodOf(Planks));
    }

    [TestMethod]
    public void ARequestOverRoadsWithNoCarrierIsNotReachedUntilACarrierComes()
    {
        var rig = Started(planks: 5, stones: 0, carriers: false);
        var site = Site(rig, 1, 0x3e);

        rig.Distribution.Run();

        rig.Castle.Planks.Should().Be(5);
        site.FillLow.Should().Be(0);

        // A carrier on the road makes the request reachable: the next cycle serves it.
        rig.Bench.Flags[0].Side(East).HoldCarrier();
        rig.Bench.Flags[1].Side(West).HoldCarrier();
        rig.Bench.Draws.Enqueue(2);
        rig.Distribution.Run();

        rig.Castle.Planks.Should().Be(4);
        site.FillLow.Should().Be(1);
    }

    [TestMethod]
    public void ARequestOfRankSixteenOrBelowIsNotServed()
    {
        var rig = Started(planks: 5, stones: 0);
        var site = Site(rig, 1, 0x0e);

        rig.Distribution.Run();

        rig.Castle.Planks.Should().Be(5);
        site.FillLow.Should().Be(0);
    }

    [TestMethod]
    public void TheDrawIsTakenInEveryCycleWhetherOrNotAnythingIsAsked()
    {
        var rig = Started(planks: 0, stones: 0);

        rig.Distribution.Run();

        rig.Bench.Draws.Taken.Should().Be(1);
    }

    // ----- The draw comes before each guard (INV-0002), so every run takes one (F30) -----

    [TestMethod]
    public void WithNoCastleTheRunDrawsOnceAndHandsNothingOut()
    {
        var rig = Started(planks: 0, stones: 0, flagCount: 2, withCastle: false);
        Site(rig, 1, 0x3e);

        rig.Distribution.Run();

        (
            ((int, bool, int))(
                (
                    rig.Bench.Draws.Taken,
                    rig.Bench.Flags[0].Places[0].IsEmpty,
                    (int)rig.Bench.Flags[1].RequestOf(RequestWord.First).Rank
                )
            )
        )
            .Should()
            .Be((1, true, 0x3e));
    }

    [TestMethod]
    public void WithNoFlagsTheRunDrawsOnceAndTheStockStays()
    {
        var rig = Started(planks: 5, stones: 0, flagCount: 0);

        rig.Distribution.Run();

        (((int, int))((rig.Bench.Draws.Taken, rig.Castle.Planks))).Should().Be((1, 5));
    }

    [TestMethod]
    public void WithNoEmptyPlaceOnTheCastlesFlagTheRequestIsServedIntoTheSlotAllTheSame()
    {
        var rig = Started(planks: 5, stones: 0);
        Site(rig, 1, 0x3e);
        for (var place = 0; place < Flag.PlaceCount; place++)
        {
            rig.Goods.LayGood(0, place, TestCatalog.GoodOf(1));
        }

        rig.Distribution.Run();

        rig.Castle.Planks.Should().Be(4);
        rig.Castle.FirstOutstanding.Destination.Should().Be(1);
    }
}
