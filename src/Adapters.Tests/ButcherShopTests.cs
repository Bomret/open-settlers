using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The butcher's rules on made-up tables (no install), in the world of MillTests: a finished butcher's shop at 14,8 with its flag at 15,9
// (slot 4), which a road joins to the castle's flag at 16,6 (slot 0). The butcher is a settler without a job the castle makes the butcher
// (the made-up request names no tool). The values the original gives are in ButcherTests.
[TestClass]
public sealed class ButcherShopTests
{
    const int ShopX = 14;
    const int ShopY = 8;
    const int CastleFlag = 0;
    const int ShopFlag = 4;

    internal static (Game Game, Building Shop) World(bool handsOutGoods = false, bool pigOrder = false)
    {
        var tables = ConstructionTables.Tables(distribution: pigOrder ? ConstructionTables.PigOrders() : null);
        var game = ConstructionWorld.Create(tables, handsOutGoods);
        ConstructionWorld.Do(game, CommandKind.PlaceFlag, 15, 9);
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]);
        Huts.PlaceAndTick(game, ShopX, ShopY, BuildingType.Butcher)
            .Should()
            .BeTrue(because: "the butcher's shop stands");
        var shop = game.Buildings.Single(building => building.Type == BuildingType.Butcher);
        shop.Flag.Should().Be(ShopFlag, because: "the shop's flag is the flag at 15,9");

        return (game, shop);
    }

    // Runs until the butcher waits inside, with the flag asking for pigs.
    internal static Settler ButcherInside(Game game)
    {
        ConstructionWorld.Run(game, 1500);

        return ConstructionWorld.OfJob(game, new Butcher()).Single();
    }

    static Request PigRequest(Game game) => game.Flags[ShopFlag].RequestOf(ConstructionTables.PigClass.Word);

    [TestMethod]
    public void TheButcherWalksInAsksForPigsAtTheFullRankAndWaitsWhereNoPigIsOnSite()
    {
        var (game, shop) = World();

        var butcher = ButcherInside(game);

        ((Butchers)butcher.Activity).Working.Should().BeFalse(because: "no pig is on site: he waits");
        shop.WorkerInside.Should().BeTrue();
        PigRequest(game).Asks.Should().Be(ConstructionTables.PigClass, because: "the flag asks for pigs");
        ((int)PigRequest(game).Rank).Should().Be(0xff, because: "the shop holds no pig: the rank is 0xff");
        game.Flags[ShopFlag]
            .RequestOf(RequestWord.Second)
            .Asks.Should()
            .BeNull(because: "and the other word asks for nothing");
    }

    [TestMethod]
    public void APigAtTheCastleGoesToTheShopAndOnePigMakesOneMeatThatReachesTheCastle()
    {
        var (game, shop) = World();
        ButcherInside(game);
        var pigs = game.CastleStock.Count(Good.Pig);
        var meat = game.CastleStock.Count(Good.Meat);
        game.LayGood(CastleFlag, 0, Good.Pig);

        ConstructionWorld.Run(game, 12000);

        game.CastleStock.Count(Good.Pig)
            .Should()
            .Be(pigs, because: "the pig went to the shop, not to the castle's stock");
        game.CastleStock.Count(Good.Meat).Should().Be(meat + 1, because: "one pig made one meat");
        shop.FillLow.Should().Be(0, because: "no pig stays counted, on site or on the way");
    }

    [TestMethod]
    public void TheRankHalvesWithEachPigTheShopHoldsAndTheNinthPigGoesToTheCastle()
    {
        var (game, shop) = World();
        ButcherInside(game);
        for (var place = 0; place < 8; place++)
        {
            game.LayGood(1, place, Good.Pig);
        }

        game.LayGood(2, 0, Good.Pig);

        ConstructionWorld.Run(game, 100);

        ((shop.FillLow >> 4) + (shop.FillLow & 0xf)).Should().Be(8, because: "eight are served to the shop");
        ((int)PigRequest(game).Rank)
            .Should()
            .Be(0, because: "eight pigs held make the request rank 0: the flag stops asking");
        var pigs = game.CastleStock.Count(Good.Pig);

        ConstructionWorld.Run(game, 9000);

        game.CastleStock.Count(Good.Pig).Should().Be(pigs + 1, because: "the pig no request takes goes to the castle");
    }

    [TestMethod]
    public void WithNoPigTheShopMakesNoMeatAndTheButcherWaits()
    {
        var (game, shop) = World();
        var butcher = ButcherInside(game);
        var meat = game.CastleStock.Count(Good.Meat);

        ConstructionWorld.Run(game, 4000);

        game.CastleStock.Count(Good.Meat).Should().Be(meat, because: "no meat without a pig");
        ((Butchers)butcher.Activity).Working.Should().BeFalse(because: "he still waits for a pig");
        shop.FillLow.Should().Be(0);
    }

    [TestMethod]
    public void APigInTheCastlesStockIsHandedOutToTheAskingShopAndMadeIntoMeatThatReachesTheCastle()
    {
        var (game, shop) = World(handsOutGoods: true, pigOrder: true);
        while (game.CastleStock.Take(Good.Pig)) { }

        game.CastleStock.Add(Good.Pig);
        var meat = game.CastleStock.Count(Good.Meat);
        ButcherInside(game);

        ConstructionWorld.Run(game, 14000);

        game.CastleStock.Count(Good.Pig).Should().Be(0, because: "the castle handed its pig out");
        game.CastleStock.Count(Good.Meat).Should().Be(meat + 1, because: "the shop made one meat of it");
        shop.FillLow.Should().Be(0, because: "no pig stays counted on its way or on site");
    }

    [TestMethod]
    public void WhereTheFlagIsFullTheMeatWaitsInTheDoorAndIsLaidOnceAPlaceFreesWithoutLosingAGood()
    {
        var (game, _) = World();
        var butcher = ButcherInside(game);
        var stones = game.CastleStock.Count(Good.Stone);
        var meat = game.CastleStock.Count(Good.Meat);
        game.LayGood(CastleFlag, 0, Good.Pig);
        var laid = 0;
        var tick = 0;
        while (butcher.Activity is not StepsOutWithGood && tick++ < 12000)
        {
            for (var place = 0; place < game.Flags[ShopFlag].Places.Count; place++)
            {
                if (game.Flags[ShopFlag].Places[place].IsEmpty)
                {
                    game.LayGood(ShopFlag, place, Good.Stone);
                    laid++;
                }
            }

            game.Tick();
        }

        butcher.Activity.Should().BeAssignableTo<StepsOutWithGood>(because: "the meat is out of the shop");
        butcher.Frame.Should().Be(0x52, because: "the flag has no free place: he waits in the door");

        for (var i = 0; i < 12000 && butcher.Activity is StepsOutWithGood; i++)
        {
            game.Tick();
        }

        butcher.Activity.Should().NotBeAssignableTo<StepsOutWithGood>(because: "a place freed and he stepped out");
        ConstructionWorld.Run(game, 3000);
        (game.CastleStock.Count(Good.Stone) - stones)
            .Should()
            .Be(laid, because: "every good laid on the flag reached the castle");
        game.CastleStock.Count(Good.Meat).Should().Be(meat + 1, because: "and so did the meat");
    }
}
