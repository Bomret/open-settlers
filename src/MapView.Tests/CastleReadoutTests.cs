using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The stand-in readout of the castle's log, plank, stone, and food counts in the play view (the engine does not draw the original's stock window).
// The tests against the basic set's and the install's start stock are in src/Launch.Tests/CastleReadoutTests.cs, since the map view cannot reach the
// Open Settlers source.
[TestClass]
public sealed class CastleReadoutTests
{
    [TestMethod]
    [DataRow(0, 0, 0, "Logs 0  Planks 0  Stones 0  Fish 0  Pigs 0  Meat 0  Grain 0  Flour 0  Bread 0")]
    [DataRow(1, 53, 28, "Logs 1  Planks 53  Stones 28  Fish 0  Pigs 0  Meat 0  Grain 0  Flour 0  Bread 0")]
    [DataRow(50000, 7, 50000, "Logs 50000  Planks 7  Stones 50000  Fish 0  Pigs 0  Meat 0  Grain 0  Flour 0  Bread 0")]
    public void TheReadoutNamesTheLogPlankAndStoneCounts(int logs, int planks, int stones, string expected)
    {
        CastleReadout.Text(logs, planks, stones, [0, 0, 0, 0, 0, 0]).Should().Be(expected);
    }

    [TestMethod]
    public void TheReadoutNamesEachFoodGoodBesideTheLogsPlanksAndStones()
    {
        CastleReadout
            .Text(4, 9, 2, [11, 12, 13, 14, 15, 16])
            .Should()
            .Be("Logs 4  Planks 9  Stones 2  Fish 11  Pigs 12  Meat 13  Grain 14  Flour 15  Bread 16");
    }

    [TestMethod]
    public void TheReadoutNamesTheKnightsInTheCastleAndTheSwordsAndShieldsInStock()
    {
        CastleReadout
            .Text(4, 9, 2, [0, 0, 0, 0, 0, 0], army: (3, 2, 1))
            .Should()
            .Be(
                "Logs 4  Planks 9  Stones 2  Fish 0  Pigs 0  Meat 0  Grain 0  Flour 0  Bread 0\nKnights 3  Swords 2  Shields 1"
            );
    }

    [TestMethod]
    public void TheKnightsInTheCastleAreThoseOfPlayerZeroAlone()
    {
        var game = GameFactory.Create(
            MadeProgram.Made(),
            MapGenerator.Generate(
                MadeProgram.Made(),
                new MapSeed
                {
                    W0 = 0x1234,
                    W1 = 0x5678,
                    W2 = 0x9ABC,
                },
                MapSize.Offered[0]
            )
        );
        game.StandKnight(15, 5, 0);
        game.StandKnight(15, 5, 1);

        CastleReadout
            .KnightsIn(game.Settlers)
            .Should()
            .Be(1, because: "player 1's waiting knight is no knight of the readout");
    }

    // A castle of `catalog` holding `count` of each of `held`.
    static CastleStock Holding(ContentCatalog catalog, IEnumerable<string> held, int count)
    {
        var stock = new CastleStock(catalog);
        stock.Place(
            new Castle
            {
                X = 1,
                Y = 1,
                Height = 1,
            },
            held.ToDictionary(name => new Good { Name = name }, _ => count)
        );

        return stock;
    }

    static IEnumerable<IReadOnlyDictionary<Good, byte>> StartGoodsOf(RuleTables tables) => tables.StartStock;

    [TestMethod]
    public void TheBarOfACatalogWithNoCodesAddsNoGoodTheStartStockLists()
    {
        var tables = MadeProgram.Made();
        var stock = Holding(tables.Catalog, TestCatalog.Names, 1);

        CastleReadout.AddedGoods(stock, StartGoodsOf(tables)).Should().BeEmpty();
    }

    [TestMethod]
    public void AGoodTheStartStockDoesNotListIsNamedByItsName()
    {
        var tables = MadeProgram.Made();
        var stock = Holding(TestCatalog.WithAiToken(), TestCatalog.Names, 1);
        stock.Add(TestCatalog.AiToken);

        CastleReadout.AddedGoods(stock, StartGoodsOf(tables)).ToArray().Should().Equal([("ai-token", 1)]);
    }

    [TestMethod]
    public void AGoodOnlyALaterStartStockRowNamesStaysOutOfTheBar()
    {
        var rows = MadeProgram
            .MadeStartStock()
            .Select(
                (row, at) =>
                    at == 1
                        ? (IReadOnlyDictionary<Good, byte>)row.Append(new(TestCatalog.AiToken, 3)).ToDictionary()
                        : row
            )
            .ToArray();
        var stock = Holding(TestCatalog.WithAiToken(), TestCatalog.Names, 1);
        stock.Add(TestCatalog.AiToken);

        CastleReadout.AddedGoods(stock, rows).Should().BeEmpty();
    }

    [TestMethod]
    public void TwoAddedGoodsAreNamedInTheOrderOfTheirNames()
    {
        var tables = MadeProgram.Made();
        var zeta = new Good { Name = "zeta" };
        var entry = TestCatalog.WithAiToken().Require(TestCatalog.AiToken);
        var catalog = new ContentCatalog([
            .. TestCatalog.WithAiToken().Goods,
            entry with
            {
                Name = zeta.Name,
                TransportRank = 101,
            },
        ]);
        var stock = Holding(catalog, TestCatalog.Names, 1);
        stock.Add(zeta);
        stock.Add(zeta);
        stock.Add(TestCatalog.AiToken);

        CastleReadout.AddedGoods(stock, StartGoodsOf(tables)).ToArray().Should().Equal([("ai-token", 1), ("zeta", 2)]);
    }
}
