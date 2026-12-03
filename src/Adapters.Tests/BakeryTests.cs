using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The bakery's rules on made-up tables (no install), in the world of MillTests: a finished bakery at 14,8 with its flag at 15,9 (slot 4),
// which a road joins to the castle's flag at 16,6 (slot 0). The baker is a settler without a job the castle makes the baker (the request
// names no tool). The values the original gives are in BakerWalkTests.
[TestClass]
public sealed class BakeryTests
{
    const int BakeryX = 14;
    const int BakeryY = 8;
    const int CastleFlag = 0;
    const int BakeryFlag = 4;

    // The made-up rank the original's handler starts the flour request from: 0xff, a constant of the handler.
    const byte RankBase = 0xff;

    internal static (Game Game, Building Bakery) World(
        bool handsOutGoods = false,
        bool flourOrder = false,
        byte[]? kinds = null
    )
    {
        var tables = ConstructionTables.Tables(
            distribution: flourOrder ? ConstructionTables.FlourOrders() : null,
            goodKinds: kinds
        );
        var game = ConstructionWorld.Create(tables, handsOutGoods);
        ConstructionWorld.Do(game, CommandKind.PlaceFlag, 15, 9);
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]);
        Huts.PlaceAndTick(game, BakeryX, BakeryY, BuildingType.Baker).Should().BeTrue(because: "the bakery stands");
        var bakery = game.Buildings.Single(building => building.Type == BuildingType.Baker);
        bakery.Flag.Should().Be(BakeryFlag, because: "the bakery's flag is the flag at 15,9");

        return (game, bakery);
    }

    // Runs until the baker waits inside, with the flag asking for flour.
    internal static Settler BakerInside(Game game)
    {
        ConstructionWorld.Run(game, 1500);

        return ConstructionWorld.OfJob(game, new Baker()).Single();
    }

    static Request FlourRequest(Game game) => game.Flags[BakeryFlag].RequestOf(ConstructionTables.FlourClass.Word);

    [TestMethod]
    public void TheBakerWalksInAsksForFlourAndWaitsWhereNoFlourIsOnSite()
    {
        var (game, bakery) = World();

        var baker = BakerInside(game);

        ((Bakes)baker.Activity).Phase.Should().Be(0, because: "no flour is on site: he waits");
        bakery.WorkerInside.Should().BeTrue();
        FlourRequest(game).Asks.Should().Be(ConstructionTables.FlourClass, because: "the flag asks for flour");
        FlourRequest(game)
            .Rank.Should()
            .Be(RankBase, because: "the request starts from 0xff: the bakery holds no flour");
        game.Flags[BakeryFlag]
            .RequestOf(RequestWord.Second)
            .Asks.Should()
            .BeNull(because: "and asks for nothing in the other word");
    }

    [TestMethod]
    public void AFlourAtTheCastleGoesToTheBakeryAndIsBakedIntoOneBreadThatReachesTheCastle()
    {
        var (game, bakery) = World();
        BakerInside(game);
        var flour = game.CastleStock.Count(Good.Flour);
        var bread = game.CastleStock.Count(Good.Bread);
        game.LayGood(CastleFlag, 0, Good.Flour);

        ConstructionWorld.Run(game, 12000);

        game.CastleStock.Count(Good.Flour)
            .Should()
            .Be(flour, because: "the flour went to the bakery, not to the castle's stock");
        game.CastleStock.Count(Good.Bread).Should().Be(bread + 1, because: "one flour made one bread");
        bakery.FillLow.Should().Be(0, because: "no flour stays counted, on site or on the way");
        bakery.AtWork.Should().BeFalse(because: "the bakery is no longer at work");
    }

    [TestMethod]
    public void TheBakerBakesInTwoStretchesTheSecondOneWithTheNodeFreeAndTheBuildingMarkedAtWork()
    {
        var (game, bakery) = World();
        var baker = BakerInside(game);
        game.LayGood(CastleFlag, 0, Good.Flour);
        var phases = new System.Collections.Generic.List<int>();
        var marked = new System.Collections.Generic.List<bool>();
        var carriedOut = false;
        for (var tick = 0; tick < 12000 && phases.Count < 4; tick++)
        {
            game.Tick();
            if (baker.Activity is Bakes bakes && (phases.Count == 0 || phases[^1] != bakes.Phase))
            {
                phases.Add(bakes.Phase);
                marked.Add(bakery.AtWork);
            }

            carriedOut |=
                baker.Activity is WaitsOutStep { Then: PutsDownGood { Good: var good } } && good == Good.Bread;
        }

        phases.Should().Equal(new[] { 0, 1, 2, 0 }, because: "waiting, baking, pausing, waiting for flour again");
        marked
            .Should()
            .Equal(new[] { false, false, true, false }, because: "the building is marked as working in the pause only");
        carriedOut.Should().BeTrue(because: "he carried the bread out between the pause and the wait");
    }

    [TestMethod]
    public void WhereTheBakeryHoldsSevenFloursTheEighthIsTheLastItTakesAndTheNextGoesToTheCastle()
    {
        var (game, bakery) = World();
        BakerInside(game);
        for (var place = 0; place < 8; place++)
        {
            game.LayGood(1, place, Good.Flour);
        }

        ConstructionWorld.Run(game, 80);

        ((bakery.FillLow >> 4) + (bakery.FillLow & 0xf))
            .Should()
            .Be(8, because: "eight are served to the bakery, whose rank 0xff is then shifted to 0");
        ((int)FlourRequest(game).Rank)
            .Should()
            .Be(0, because: "eight flours on the way fill the store: the request ranks 0");
        game.LayGood(CastleFlag, 0, Good.Flour);
        var flour = game.CastleStock.Count(Good.Flour);

        ConstructionWorld.Run(game, 8000);

        game.CastleStock.Count(Good.Flour)
            .Should()
            .Be(flour + 1, because: "the flour that no request takes goes to the castle");
    }

    [TestMethod]
    public void AFlourThatLosesItsRoadIsCountedBackInTheByteItWasCountedIn()
    {
        // The made-up kind table sends the flour to the high byte where its request word counts the low one: the byte a flour is counted
        // in on its way and the byte it is counted back from agree whichever table says it.
        var kinds = new byte[TestCatalog.Slots];
        kinds[TestCatalog.CodeOf(Good.Flour)] = 1;
        var (game, bakery) = World(kinds: kinds);
        BakerInside(game);
        game.LayGood(1, 0, Good.Flour);
        for (var tick = 0; tick < 100 && bakery.FillLow + bakery.FillHigh == 0; tick++)
        {
            game.Tick();
        }

        (bakery.FillLow + bakery.FillHigh).Should().Be(1, because: "the flour on its way is counted once");

        ConstructionWorld.Do(game, CommandKind.RemoveFlag, 18, 6);

        bakery.FillLow.Should().Be(0, because: "no flour stays counted as on its way in the low byte");
        bakery.FillHigh.Should().Be(0, because: "and none was counted back out of the high byte");
    }

    [TestMethod]
    public void WithNoFlourTheBakeryMakesNoBreadAndTheBakerWaits()
    {
        var (game, bakery) = World();
        var baker = BakerInside(game);
        var bread = game.CastleStock.Count(Good.Bread);

        ConstructionWorld.Run(game, 4000);

        game.CastleStock.Count(Good.Bread).Should().Be(bread, because: "no bread without flour");
        ((Bakes)baker.Activity).Phase.Should().Be(0, because: "he still waits for flour");
        bakery.AtWork.Should().BeFalse();
        bakery.FillLow.Should().Be(0);
    }

    [TestMethod]
    public void FlourInTheCastlesStockIsHandedOutToTheAskingBakeryAndBakedIntoBreadThatReachesTheCastle()
    {
        var (game, bakery) = World(handsOutGoods: true, flourOrder: true);
        while (game.CastleStock.Take(Good.Flour)) { }

        game.CastleStock.Add(Good.Flour);
        var bread = game.CastleStock.Count(Good.Bread);
        BakerInside(game);

        ConstructionWorld.Run(game, 14000);

        game.CastleStock.Count(Good.Flour).Should().Be(0, because: "the castle handed its flour out");
        game.CastleStock.Count(Good.Bread)
            .Should()
            .Be(bread + 1, because: "the bakery made one bread of it and the castle holds it");
        bakery.FillLow.Should().Be(0, because: "no flour stays counted on its way or on site");
    }

    [TestMethod]
    public void WithNoFlourInTheStockTheCastleHandsNothingOutAndTheGameKeepsRunning()
    {
        var (game, bakery) = World(handsOutGoods: true, flourOrder: true);
        while (game.CastleStock.Take(Good.Flour)) { }

        var baker = BakerInside(game);
        ConstructionWorld.Run(game, 4000);

        ((Bakes)baker.Activity).Phase.Should().Be(0, because: "the baker waits for flour");
        bakery.FillLow.Should().Be(0, because: "nothing was counted on its way");
        FlourRequest(game).Rank.Should().Be(RankBase, because: "the request keeps asking at the start rank");
    }

    // Lays a stone on every empty place of the bakery's flag and returns how many it laid.
    static int FillFlag(Game game)
    {
        var laid = 0;
        for (var place = 0; place < game.Flags[BakeryFlag].Places.Count; place++)
        {
            if (game.Flags[BakeryFlag].Places[place].IsEmpty)
            {
                game.LayGood(BakeryFlag, place, Good.Stone);
                laid++;
            }
        }

        return laid;
    }

    [TestMethod]
    public void WhereTheFlagIsFullTheBreadWaitsInTheDoorAndIsLaidOnceAPlaceFreesWithoutLosingAGood()
    {
        var (game, _) = World();
        var baker = BakerInside(game);
        var stones = game.CastleStock.Count(Good.Stone);
        var bread = game.CastleStock.Count(Good.Bread);
        game.LayGood(CastleFlag, 0, Good.Flour);
        var laid = 0;
        var tick = 0;
        while (baker.Activity is not StepsOutWithGood && tick++ < 12000)
        {
            laid += FillFlag(game);
            game.Tick();
        }

        baker.Activity.Should().BeAssignableTo<StepsOutWithGood>(because: "the bread is out of the bakery");
        baker.Frame.Should().Be(0x52, because: "the flag has no free place: he waits in the door");
        game.Flags[BakeryFlag]
            .Places.All(place => place.Good == Good.Stone)
            .Should()
            .BeTrue(because: "no bread lies on the full flag");

        for (var i = 0; i < 12000 && baker.Activity is StepsOutWithGood; i++)
        {
            game.Tick();
        }

        baker.Activity.Should().NotBeAssignableTo<StepsOutWithGood>(because: "a place freed and he stepped out");
        ConstructionWorld.Run(game, 3000);
        (game.CastleStock.Count(Good.Stone) - stones)
            .Should()
            .Be(laid, because: "every good laid on the flag reached the castle");
        game.CastleStock.Count(Good.Bread).Should().Be(bread + 1, because: "and so did the bread");
    }
}
