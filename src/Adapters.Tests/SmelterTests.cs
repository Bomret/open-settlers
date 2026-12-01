using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The smelters' rules on made-up tables (no install), in the world of BakeryTests: a finished smelter at 14,8 with its flag at 15,9 (slot 4),
// which a road joins to the castle's flag at 16,6 (slot 0). The smelter worker is a settler without a job the castle makes the worker (the
// request names no tool). The values the original gives are in SmelterWalkTests.
[TestClass]
public sealed class SmelterTests
{
    const int SmelterX = 14;
    const int SmelterY = 8;
    const int CastleFlag = 0;
    const int SmelterFlag = 4;

    // The made-up rank the ore's request starts from: 0xff, a constant of the handlers.
    const byte OreRankBase = 0xff;

    internal static (Game Game, Building Smelter) World(
        BuildingType? kind = null,
        bool handsOutGoods = false,
        byte[]? goodKinds = null
    )
    {
        var type = kind ?? BuildingType.IronSmelter;
        var tables = ConstructionTables.Tables(
            distribution: ConstructionTables.MetalOrders(),
            largeBuildingClass: 5,
            goodKinds: goodKinds
        );
        var game = ConstructionWorld.Create(tables, handsOutGoods);
        ConstructionWorld.Do(game, CommandKind.PlaceFlag, 15, 9);
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]);
        Assert.IsTrue(Huts.PlaceAndTick(game, SmelterX, SmelterY, type), "the smelter stands");
        var smelter = game.Buildings.Single(building => building.Type == type);
        Assert.AreEqual(SmelterFlag, smelter.Flag, "the smelter's flag is the flag at 15,9");

        return (game, smelter);
    }

    // Runs until the worker waits inside, with the flag asking for coal and ore.
    static Settler WorkerInside(Game game)
    {
        ConstructionWorld.Run(game, 1500);

        return ConstructionWorld.OfJob(game, new SmelterWorker()).Single();
    }

    static Good MetalOf(BuildingType type) => type == BuildingType.IronSmelter ? Good.Iron : Good.Gold;

    static Request CoalRequest(Game game) => game.Flags[SmelterFlag].RequestOf(ConstructionTables.CoalClass.Word);

    static Request OreRequest(Game game, GoodClass ore) => game.Flags[SmelterFlag].RequestOf(ore.Word);

    static void Lay(Game game, params Good[] goods)
    {
        for (var place = 0; place < goods.Length; place++)
        {
            game.LayGood(CastleFlag, place, goods[place]);
        }
    }

    [TestMethod]
    public void TheIronSmelterWorkerWalksInAndAsksForCoalAndIronOreEachFromItsOwnRank()
    {
        var (game, smelter) = World();

        var worker = WorkerInside(game);

        Assert.AreEqual(0, ((Smelts)worker.Activity).Phase, "neither is on site: he waits");
        Assert.IsTrue(smelter.WorkerInside);
        Assert.AreEqual(ConstructionTables.CoalClass, CoalRequest(game).Asks, "the first word asks for coal");
        Assert.AreEqual(
            ConstructionTables.IronCoalRankBase,
            CoalRequest(game).Rank,
            "the coal starts from the player's rank for the iron smelter's coal"
        );
        Assert.AreEqual(
            ConstructionTables.IronOreClass,
            OreRequest(game, ConstructionTables.IronOreClass).Asks,
            "the second word asks for iron ore"
        );
        Assert.AreEqual(
            OreRankBase,
            OreRequest(game, ConstructionTables.IronOreClass).Rank,
            "the ore starts from 0xff"
        );
    }

    [TestMethod]
    public void TheGoldSmelterAsksForCoalFromItsOwnRankAndForGoldOre()
    {
        var (game, _) = World(BuildingType.GoldSmelter);

        WorkerInside(game);

        Assert.AreEqual(ConstructionTables.CoalClass, CoalRequest(game).Asks, "the first word asks for coal");
        Assert.AreEqual(
            ConstructionTables.GoldCoalRankBase,
            CoalRequest(game).Rank,
            "the coal starts from the player's rank for the gold smelter's coal"
        );
        Assert.AreEqual(
            ConstructionTables.GoldOreClass,
            OreRequest(game, ConstructionTables.GoldOreClass).Asks,
            "the second word asks for gold ore"
        );
    }

    [TestMethod]
    public void ACoalAndAnIronOreMakeOneIronThatReachesTheCastle()
    {
        var (game, smelter) = World();
        WorkerInside(game);
        var iron = game.CastleStock.Count(Good.Iron);
        var coal = game.CastleStock.Count(Good.Coal);
        var ore = game.CastleStock.Count(Good.IronOre);
        Lay(game, Good.Coal, Good.IronOre);

        ConstructionWorld.Run(game, 12000);

        Assert.AreEqual(iron + 1, game.CastleStock.Count(Good.Iron), "one coal and one ore made one iron");
        Assert.AreEqual(coal, game.CastleStock.Count(Good.Coal), "the coal went to the smelter, not to the stock");
        Assert.AreEqual(ore, game.CastleStock.Count(Good.IronOre), "so did the ore");
        Assert.AreEqual(0, smelter.FillLow, "no coal stays counted");
        Assert.AreEqual(0, smelter.FillHigh, "no ore stays counted");
        Assert.IsFalse(smelter.AtWork, "the smelter is no longer at work");
    }

    [TestMethod]
    public void ACoalAndAGoldOreMakeOneGoldInTheGoldSmelter()
    {
        var (game, _) = World(BuildingType.GoldSmelter);
        WorkerInside(game);
        var gold = game.CastleStock.Count(Good.Gold);
        var iron = game.CastleStock.Count(Good.Iron);
        Lay(game, Good.Coal, Good.GoldOre);

        ConstructionWorld.Run(game, 12000);

        Assert.AreEqual(gold + 1, game.CastleStock.Count(Good.Gold), "one coal and one gold ore made one gold");
        Assert.AreEqual(iron, game.CastleStock.Count(Good.Iron), "and no iron");
    }

    [TestMethod]
    public void TheIronSmelterTakesNoGoldOreAndTheGoldSmelterNoIronOre()
    {
        var (iron, ironSmelter) = World();
        WorkerInside(iron);
        Lay(iron, Good.GoldOre);
        var (gold, goldSmelter) = World(BuildingType.GoldSmelter);
        WorkerInside(gold);
        Lay(gold, Good.IronOre);

        ConstructionWorld.Run(iron, 3000);
        ConstructionWorld.Run(gold, 3000);

        Assert.AreEqual(0, ironSmelter.FillHigh, "the iron smelter asks for no gold ore");
        Assert.AreEqual(0, goldSmelter.FillHigh, "the gold smelter asks for no iron ore");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WithOnlyCoalTheSmelterHoldsItAndDoesNotWork(bool gold)
    {
        var type = gold ? BuildingType.GoldSmelter : BuildingType.IronSmelter;
        var metal = MetalOf(type);
        var (game, smelter) = World(type);
        var worker = WorkerInside(game);
        var made = game.CastleStock.Count(metal);
        Lay(game, Good.Coal);

        ConstructionWorld.Run(game, 6000);

        Assert.AreEqual(0x10, smelter.FillLow, "the coal is on site");
        Assert.AreEqual(0, smelter.FillHigh, "no ore");
        Assert.AreEqual(0, ((Smelts)worker.Activity).Phase, "he waits");
        Assert.IsFalse(smelter.AtWork);
        Assert.AreEqual(made, game.CastleStock.Count(metal), "no metal");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WithOnlyOreTheSmelterHoldsItAndDoesNotWork(bool gold)
    {
        var type = gold ? BuildingType.GoldSmelter : BuildingType.IronSmelter;
        var metal = MetalOf(type);
        var ore = type == BuildingType.IronSmelter ? Good.IronOre : Good.GoldOre;
        var (game, smelter) = World(type);
        var worker = WorkerInside(game);
        var made = game.CastleStock.Count(metal);
        Lay(game, ore);

        ConstructionWorld.Run(game, 6000);

        Assert.AreEqual(0, smelter.FillLow, "no coal");
        Assert.AreEqual(0x10, smelter.FillHigh, "the ore is on site");
        Assert.AreEqual(0, ((Smelts)worker.Activity).Phase, "he waits");
        Assert.IsFalse(smelter.AtWork);
        Assert.AreEqual(made, game.CastleStock.Count(metal), "no metal");
    }

    [TestMethod]
    public void EachInputIsCountedInTheFillByteItsCatalogEntryNamesWhateverItsPosition()
    {
        // Coal counts in the high byte and iron ore in the low byte: the reverse of the original's table.
        var kinds = new byte[TestCatalog.Slots];
        kinds[TestCatalog.CodeOf(Good.Coal)] = 1;
        kinds[TestCatalog.CodeOf(Good.IronOre)] = 0;
        var (game, smelter) = World(goodKinds: kinds);
        WorkerInside(game);
        smelter.SetFill(FillCounter.High, 2);
        smelter.SetFill(FillCounter.Low, 1);

        ConstructionWorld.Run(game, 60);

        Assert.AreEqual(
            ConstructionTables.IronCoalRankBase >> 2,
            CoalRequest(game).Rank,
            "the coal rank falls by the two coals of the high byte"
        );
        Assert.AreEqual(
            OreRankBase >> 1,
            OreRequest(game, ConstructionTables.IronOreClass).Rank,
            "the ore rank falls by the one ore of the low byte"
        );
    }

    [TestMethod]
    public void TheWorkStartsWithBothInputsOnSiteAndTakesOneUnitFromEachFillByteWhenTheKindsAreSwapped()
    {
        // Coal counts in the high byte and iron ore in the low byte: the reverse of the original's table. A Work that took by position
        // instead of by catalog entry would end in the same state, since one unit comes off each byte either way, so this test does not
        // show the position: the rank test above does. It shows that the work starts and takes one unit from each byte.
        var kinds = new byte[TestCatalog.Slots];
        kinds[TestCatalog.CodeOf(Good.Coal)] = 1;
        kinds[TestCatalog.CodeOf(Good.IronOre)] = 0;
        var (game, smelter) = World(goodKinds: kinds);
        var worker = WorkerInside(game);
        smelter.SetFill(FillCounter.High, 0x20);
        smelter.SetFill(FillCounter.Low, 0x10);

        ConstructionWorld.Run(game, 60);

        Assert.AreEqual(1, ((Smelts)worker.Activity).Phase, "he starts the work with both inputs on site");
        Assert.AreEqual(
            (0x10, 0),
            (smelter.FillHigh, smelter.FillLow),
            "one coal came off the high byte and one ore off the low byte"
        );
    }

    [TestMethod]
    public void TheWorkerWorksWithTheNodeHeldAndIsDrawnUntilTheCountRunsOutThenLetsGoAndStepsOutWithTheIron()
    {
        var (game, smelter) = World();
        var worker = WorkerInside(game);
        Lay(game, Good.Coal, Good.IronOre);
        var seen = new List<(int Phase, bool AtWork, bool Drawn)>();
        var counts = new List<int>();
        var carriedOut = false;
        for (var tick = 0; tick < 12000 && seen.Count < 4; tick++)
        {
            game.Tick();
            if (worker.Activity is Smelts smelts)
            {
                if (seen.Count == 0 || seen[^1].Phase != smelts.Phase)
                {
                    seen.Add((smelts.Phase, smelter.AtWork, smelts.IsDrawn));
                }

                if (smelts.Phase == 1 && counts.LastOrDefault() != smelts.Remaining)
                {
                    counts.Add(smelts.Remaining);
                }
            }

            carriedOut |=
                worker.Activity is WaitsOutStep { Then: PutsDownGood { Good: var good } } && good == Good.Iron;
        }

        CollectionAssert.AreEqual(
            new[] { 0, 1, 2, 0 },
            seen.Select(step => step.Phase).ToArray(),
            "waits, works, the last stretch, waits again"
        );
        CollectionAssert.AreEqual(
            new[] { false, true, true, false },
            seen.Select(step => step.AtWork).ToArray(),
            "the building is marked until the end"
        );
        CollectionAssert.AreEqual(
            new[] { false, true, false, false },
            seen.Select(step => step.Drawn).ToArray(),
            "he is drawn only while the node is held"
        );
        Assert.AreEqual(0x14, counts[0], "the count starts at 0x14");
        Assert.IsTrue(
            counts.Zip(counts.Skip(1)).All(pair => pair.First == pair.Second + 1),
            "and falls by one each stretch"
        );
        Assert.IsTrue(carriedOut, "he carried the iron out between the last stretch and the wait");
    }

    [TestMethod]
    public void TheCountsOfCoalAndOreAreKeptApartAndEachRankFallsByItsOwnGoods()
    {
        var (game, smelter) = World();
        WorkerInside(game);
        Lay(game, Good.Coal, Good.Coal, Good.Coal, Good.IronOre);

        ConstructionWorld.Run(game, 80);

        Assert.AreEqual(3, (smelter.FillLow >> 4) + (smelter.FillLow & 0xf), "three coals are counted in the low byte");
        Assert.AreEqual(1, (smelter.FillHigh >> 4) + (smelter.FillHigh & 0xf), "one ore is counted in the high byte");
        Assert.AreEqual(
            ConstructionTables.IronCoalRankBase >> 3,
            CoalRequest(game).Rank,
            "the coal rank falls by three"
        );
        Assert.AreEqual(
            OreRankBase >> 1,
            OreRequest(game, ConstructionTables.IronOreClass).Rank,
            "the ore rank falls by one"
        );
    }

    [TestMethod]
    public void WhereTheSmelterHoldsEightCoalsItsCoalRequestRanksZeroAndTheOreRankStays()
    {
        var (game, _) = World();
        WorkerInside(game);
        for (var place = 0; place < 8; place++)
        {
            game.LayGood(1, place, Good.Coal);
        }

        ConstructionWorld.Run(game, 120);

        Assert.AreEqual(0, CoalRequest(game).Rank, "eight coals fill the store");
        Assert.AreEqual(OreRankBase, OreRequest(game, ConstructionTables.IronOreClass).Rank, "no ore is held");
    }

    [TestMethod]
    public void TheCoalRankFollowsThePlayersSettingOfEachSmelterApart()
    {
        var (game, _) = World();
        WorkerInside(game);
        var step = 20;
        Assert.IsTrue(game.Settings.TrySet(DistributionSetting.IronSmelterCoal, step));

        ConstructionWorld.Run(game, 60);

        Assert.AreEqual(
            (byte)(DistributionSetting.WordOfStep(step) >> 8),
            CoalRequest(game).Rank,
            "the next requests follow the changed setting"
        );
        Assert.AreEqual(
            ConstructionTables.GoldCoalRankBase << 8,
            game.Settings.Word(DistributionSetting.GoldSmelterCoal),
            "the gold smelter's setting is its own"
        );
    }

    [TestMethod]
    public void TheGoldSmelterCoalRankFollowsItsOwnSettingAndNotTheIronSmelters()
    {
        var (game, _) = World(BuildingType.GoldSmelter);
        WorkerInside(game);
        Assert.IsTrue(game.Settings.TrySet(DistributionSetting.IronSmelterCoal, 3));
        Assert.IsTrue(game.Settings.TrySet(DistributionSetting.GoldSmelterCoal, 30));

        ConstructionWorld.Run(game, 60);

        Assert.AreEqual((byte)(DistributionSetting.WordOfStep(30) >> 8), CoalRequest(game).Rank);
    }

    [TestMethod]
    public void RemovingTheSmelterTakesBackWhatIsOnItsWayAndKeepsWhatItHeldAsTheOriginalsRemovalDoes()
    {
        var (game, smelter) = World();
        WorkerInside(game);
        Lay(game, Good.Coal);
        ConstructionWorld.Run(game, 800);
        Assert.AreEqual(0x10, smelter.FillLow, "the coal is on site");
        game.LayGood(CastleFlag, 1, Good.IronOre);
        ConstructionWorld.Run(game, 20);
        Assert.AreEqual(1, smelter.FillHigh, "the ore is on its way");

        ConstructionWorld.Do(game, CommandKind.RemoveBuilding, SmelterX, SmelterY);

        Assert.IsTrue(smelter.IsDemolishing, "the smelter is taken down");
        Assert.AreEqual(0, smelter.FillLow, "the coal it held is not counted again");
        Assert.AreEqual(0, smelter.FillHigh, "no ore stays counted as on its way");
    }
}
