using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The castle's goods (docs/rules/castle.md, docs/rules/construction-materials.md): the stock is keyed by the entries of the content
// catalog, with a place for every good of it that starts at 0 (ADR 0020).
[TestClass]
public sealed class CastleStockTests
{
    static readonly ContentCatalog Catalog = TestCatalog.WithAiToken();

    static readonly Castle Where = new()
    {
        X = 1,
        Y = 1,
        Height = 1,
    };

    [TestMethod]
    public void TheFoodCountsAreTheSixFoodGoodsInTheOrderOfTheFoodReadout()
    {
        var castle = Stocked((1, 11), (2, 12), (3, 13), (4, 14), (5, 15), (6, 16), (7, 17));

        castle.FoodCounts.ToArray().Should().Equal([11, 12, 13, 14, 15, 16]);
        new CastleStock(Catalog).FoodCounts.ToArray().Should().Equal([0, 0, 0, 0, 0, 0]);
        castle.Count(Good.Grain).Should().Be(14);
    }

    static CastleStock Stocked(params (int Good, int Count)[] counts)
    {
        var castle = new CastleStock(Catalog);
        castle.Place(Where, counts.ToDictionary(entry => TestCatalog.GoodOf(entry.Good), entry => entry.Count));

        return castle;
    }

    [TestMethod]
    public void ALogIsCountedByItsName()
    {
        var castle = Stocked();

        castle.Add(Good.Log);

        castle.Count(Good.Log).Should().Be(1);
        castle.Logs.Should().Be(1);
        castle.Planks.Should().Be(0);
    }

    [TestMethod]
    public void PlanksAndStonesAreCountedByTheirNames()
    {
        var castle = Stocked((8, 53), (10, 28));

        castle.Planks.Should().Be(53);
        castle.Stones.Should().Be(28);
        castle.Count(new Good { Name = "plank" }).Should().Be(53);
    }

    [TestMethod]
    public void TakingAGoodLowersItsCountAndTakesNothingFromAnEmptyEntry()
    {
        var castle = Stocked((8, 1));

        castle.Take(Good.Plank).Should().BeTrue();
        castle.Planks.Should().Be(0);
        castle.Take(Good.Plank).Should().BeFalse(because: "no plank is left to take");
        castle.Planks.Should().Be(0);
    }

    [TestMethod]
    public void AnAdditionAtTheCapLeavesTheCountAt50000()
    {
        var castle = Stocked((8, 50000));

        castle.Add(Good.Plank);

        castle.Planks.Should().Be(50000);
    }

    [TestMethod]
    public void AdditionsFrom49999PastTheCapStopAt50000()
    {
        var castle = Stocked((8, 49999));

        castle.Add(Good.Plank);
        castle.Planks.Should().Be(50000);
        castle.Add(Good.Plank);
        castle.Planks.Should().Be(50000);
    }

    [TestMethod]
    public void EveryGoodOfTheCatalogHasAPlaceThatStartsAtZero()
    {
        var castle = Stocked();

        castle.Stock.Count.Should().Be(Catalog.Goods.Length);
        foreach (var entry in Catalog.Goods)
        {
            castle.Count(new Good { Name = entry.Name }).Should().Be(0, because: entry.Name);
        }
    }

    [TestMethod]
    public void AGoodWithNoOriginalCodeIsCountedAddedTakenAndCappedByItsName()
    {
        var castle = Stocked();

        castle.Add(TestCatalog.AiToken);
        castle.Add(TestCatalog.AiToken);

        castle.Count(TestCatalog.AiToken).Should().Be(2);
        castle.Take(TestCatalog.AiToken).Should().BeTrue();
        castle.Count(TestCatalog.AiToken).Should().Be(1);
        castle.Count(Good.Log).Should().Be(0, because: "no other good moved");

        var full = new CastleStock(Catalog);
        full.Place(Where, new Dictionary<Good, int> { [TestCatalog.AiToken] = 50000 });
        full.Add(TestCatalog.AiToken);
        full.Count(TestCatalog.AiToken).Should().Be(50000);
    }

    [TestMethod]
    public void AGoodTheCatalogLacksStopsEveryOperationNamingIt()
    {
        var castle = Stocked();
        var lacking = new Good { Name = "unobtainium" };

        foreach (
            var action in new Action[]
            {
                () => castle.Count(lacking),
                () => castle.Add(lacking),
                () => castle.Take(lacking),
            }
        )
        {
            var error = FluentActions.Invoking(action).Should().ThrowExactly<InvalidOperationException>().Which;
            error.Message.Should().Contain("unobtainium");
        }
    }

    [TestMethod]
    public void AStartStockThatNamesAGoodTheCatalogLacksStopsTheCastle()
    {
        var castle = new CastleStock(Catalog);

        var error = FluentActions
            .Invoking(() => castle.Place(Where, new Dictionary<Good, int> { [new Good { Name = "unobtainium" }] = 1 }))
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which;

        error.Message.Should().Contain("unobtainium");
    }

    [TestMethod]
    public void NoGoodHasNoCountAndAddsNothing()
    {
        var castle = Stocked((1, 5));

        castle.Add(Good.None);

        castle.Count(Good.None).Should().Be(0);
        castle.Take(Good.None).Should().BeFalse();
    }
}
