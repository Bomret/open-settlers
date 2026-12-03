using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The mill's rules on made-up tables (no install), in the world of SawmillTests: a finished mill at 14,8 with its flag at 15,9 (slot 4),
// which a road joins to the castle's flag at 16,6 (slot 0). The miller is a settler without a job the castle makes the miller (the request
// names no tool). The values the original gives are in MillerTests.
[TestClass]
public sealed class MillTests
{
    const int MillX = 14;
    const int MillY = 8;
    const int CastleFlag = 0;
    const int MillFlag = 4;

    internal static (Game Game, Building Mill) World(
        bool handsOutGoods = false,
        bool grainOrder = false,
        byte[]? kinds = null
    )
    {
        var tables = ConstructionTables.Tables(
            distribution: grainOrder ? ConstructionTables.GrainOrders() : null,
            goodKinds: kinds
        );
        var game = ConstructionWorld.Create(tables, handsOutGoods);
        ConstructionWorld.Do(game, CommandKind.PlaceFlag, 15, 9);
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]);
        Huts.PlaceAndTick(game, MillX, MillY, BuildingType.Mill).Should().BeTrue(because: "the mill stands");
        var mill = game.Buildings.Single(building => building.Type == BuildingType.Mill);
        mill.Flag.Should().Be(MillFlag, because: "the mill's flag is the flag at 15,9");

        return (game, mill);
    }

    // Runs until the miller waits inside, with the flag asking for grain.
    internal static Settler MillerInside(Game game)
    {
        ConstructionWorld.Run(game, 1500);

        return ConstructionWorld.OfJob(game, new Miller()).Single();
    }

    static Request GrainRequest(Game game) => game.Flags[MillFlag].RequestOf(ConstructionTables.GrainClass.Word);

    [TestMethod]
    public void TheMillerWalksInAsksForGrainAndWaitsWhereNoGrainIsOnSite()
    {
        var (game, mill) = World();

        var miller = MillerInside(game);

        ((Grinds)miller.Activity).Phase.Should().Be(0, because: "no grain is on site: he waits");
        mill.WorkerInside.Should().BeTrue();
        GrainRequest(game).Asks.Should().Be(ConstructionTables.GrainClass, because: "the flag asks for grain");
        GrainRequest(game)
            .Rank.Should()
            .Be(
                ConstructionTables.MillRankBase,
                because: "the request starts from the player's rank: the mill holds no grain"
            );
        game.Flags[MillFlag]
            .RequestOf(RequestWord.Second)
            .Asks.Should()
            .BeNull(because: "and asks for nothing in the other word");
    }

    [TestMethod]
    public void AGrainAtTheCastleGoesToTheMillAndIsGroundIntoOneFlourThatReachesTheCastle()
    {
        var (game, mill) = World();
        MillerInside(game);
        var grain = game.CastleStock.Count(Good.Grain);
        var flour = game.CastleStock.Count(Good.Flour);
        game.LayGood(CastleFlag, 0, Good.Grain);

        ConstructionWorld.Run(game, 12000);

        game.CastleStock.Count(Good.Grain)
            .Should()
            .Be(grain, because: "the grain went to the mill, not to the castle's stock");
        game.CastleStock.Count(Good.Flour).Should().Be(flour + 1, because: "one grain made one flour");
        mill.FillLow.Should().Be(0, because: "no grain stays counted, on site or on the way");
        mill.AtWork.Should().BeFalse(because: "the mill is no longer at work");
    }

    [TestMethod]
    public void WhereTheMillHoldsSixGrainsTheNextGrainGoesToTheCastle()
    {
        var (game, mill) = World();
        MillerInside(game);
        for (var place = 0; place < 7; place++)
        {
            game.LayGood(1, place, Good.Grain);
        }

        ConstructionWorld.Run(game, 80);

        ((mill.FillLow >> 4) + (mill.FillLow & 0xf))
            .Should()
            .Be(6, because: "six are served to the mill, whose rank 0x3f is then shifted to 0");
        ((int)GrainRequest(game).Rank)
            .Should()
            .Be(0, because: "six grains on the way fill the store: the request ranks 0");
        var grain = game.CastleStock.Count(Good.Grain);

        ConstructionWorld.Run(game, 8000);

        game.CastleStock.Count(Good.Grain)
            .Should()
            .Be(grain + 1, because: "the grain that no request takes goes to the castle");
    }

    [TestMethod]
    public void AGrainThatLosesItsRoadIsCountedBackInTheByteItWasCountedIn()
    {
        // The made-up kind table sends the grain to the high byte where its request word counts the low one: the byte a grain is counted
        // in on its way and the byte it is counted back from agree whichever table says it.
        var kinds = new byte[TestCatalog.Slots];
        kinds[TestCatalog.CodeOf(Good.Grain)] = 1;
        var (game, mill) = World(kinds: kinds);
        MillerInside(game);
        game.LayGood(1, 0, Good.Grain);
        for (var tick = 0; tick < 100 && mill.FillLow + mill.FillHigh == 0; tick++)
        {
            game.Tick();
        }

        (mill.FillLow + mill.FillHigh).Should().Be(1, because: "the grain on its way is counted once");

        ConstructionWorld.Do(game, CommandKind.RemoveFlag, 18, 6);

        mill.FillLow.Should().Be(0, because: "no grain stays counted as on its way in the low byte");
        mill.FillHigh.Should().Be(0, because: "and none was counted back out of the high byte");
    }

    [TestMethod]
    public void WithNoGrainTheMillMakesNoFlourAndTheMillerWaits()
    {
        var (game, mill) = World();
        var miller = MillerInside(game);
        var flour = game.CastleStock.Count(Good.Flour);

        ConstructionWorld.Run(game, 4000);

        game.CastleStock.Count(Good.Flour).Should().Be(flour, because: "no flour without grain");
        ((Grinds)miller.Activity).Phase.Should().Be(0, because: "he still waits for grain");
        mill.AtWork.Should().BeFalse();
        mill.FillLow.Should().Be(0);
    }

    [TestMethod]
    public void GrainInTheCastlesStockIsHandedOutToTheAskingMillAndGroundIntoFlourThatReachesTheCastle()
    {
        var (game, mill) = World(handsOutGoods: true, grainOrder: true);
        while (game.CastleStock.Take(Good.Grain)) { }

        game.CastleStock.Add(Good.Grain);
        var flour = game.CastleStock.Count(Good.Flour);
        MillerInside(game);

        ConstructionWorld.Run(game, 14000);

        game.CastleStock.Count(Good.Grain).Should().Be(0, because: "the castle handed its grain out");
        game.CastleStock.Count(Good.Flour)
            .Should()
            .Be(flour + 1, because: "the mill made one flour of it and the castle holds it");
        mill.FillLow.Should().Be(0, because: "no grain stays counted on its way or on site");
    }

    [TestMethod]
    public void WithNoGrainInTheStockTheCastleHandsNothingOutAndTheGameKeepsRunning()
    {
        var (game, mill) = World(handsOutGoods: true, grainOrder: true);
        while (game.CastleStock.Take(Good.Grain)) { }

        var miller = MillerInside(game);
        ConstructionWorld.Run(game, 4000);

        ((Grinds)miller.Activity).Phase.Should().Be(0, because: "the miller waits for grain");
        mill.FillLow.Should().Be(0, because: "nothing was counted on its way");
        GrainRequest(game)
            .Rank.Should()
            .Be(ConstructionTables.MillRankBase, because: "the request keeps asking at the start rank");
    }

    // Lays a stone on every empty place of the mill's flag and returns how many it laid.
    static int FillFlag(Game game)
    {
        var laid = 0;
        for (var place = 0; place < game.Flags[MillFlag].Places.Count; place++)
        {
            if (game.Flags[MillFlag].Places[place].IsEmpty)
            {
                game.LayGood(MillFlag, place, Good.Stone);
                laid++;
            }
        }

        return laid;
    }

    [TestMethod]
    public void WhereTheFlagIsFullTheFlourWaitsInTheDoorAndIsLaidOnceAPlaceFreesWithoutLosingAGood()
    {
        var (game, _) = World();
        var miller = MillerInside(game);
        var stones = game.CastleStock.Count(Good.Stone);
        var flour = game.CastleStock.Count(Good.Flour);
        game.LayGood(CastleFlag, 0, Good.Grain);
        var laid = 0;
        var tick = 0;
        while (miller.Activity is not StepsOutWithGood && tick++ < 12000)
        {
            laid += FillFlag(game);
            game.Tick();
        }

        miller.Activity.Should().BeAssignableTo<StepsOutWithGood>(because: "the flour is out of the mill");
        miller.Frame.Should().Be(0x52, because: "the flag has no free place: he waits in the door");
        game.Flags[MillFlag]
            .Places.All(place => place.Good == Good.Stone)
            .Should()
            .BeTrue(because: "no flour lies on the full flag");

        for (var i = 0; i < 12000 && miller.Activity is StepsOutWithGood; i++)
        {
            game.Tick();
        }

        miller.Activity.Should().NotBeAssignableTo<StepsOutWithGood>(because: "a place freed and he stepped out");
        ConstructionWorld.Run(game, 3000);
        (game.CastleStock.Count(Good.Stone) - stones)
            .Should()
            .Be(laid, because: "every good laid on the flag reached the castle");
        game.CastleStock.Count(Good.Flour).Should().Be(flour + 1, because: "and so did the flour");
    }
}
