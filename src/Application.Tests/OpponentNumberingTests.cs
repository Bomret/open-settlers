using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The computer opponent selects building types and goods by their stable names and counts them under the numbers the original's statistics use
// (INV-0014, ADR 0024). A catalog with no original code, as the basic set's, gives the same statistics as one that has them.
[TestClass]
public sealed class OpponentNumberingTests
{
    // The catalog of the made-up game with no original code on any entry.
    static ContentCatalog Codeless() =>
        new(
            TestCatalog.Of().Goods.Select(good => good with { OriginalCode = null }),
            TestCatalog.Of().Buildings.Select(type => type with { OriginalCode = null }),
            TestCatalog.Of().Jobs.Select(job => job with { OriginalCode = null })
        );

    [TestMethod]
    public void EveryTypeOfTheOriginalHasTheNumberTheOriginalGivesIt()
    {
        foreach (var type in TestCatalog.Of().Buildings)
        {
            OpponentNumbering
                .Original.OfBuilding(new BuildingType { Name = type.Name })
                .Should()
                .Be(type.OriginalCode, because: type.Name);
        }
    }

    [TestMethod]
    public void EveryGoodOfTheOriginalHasTheNumberTheOriginalGivesIt()
    {
        foreach (var good in TestCatalog.Of().Goods)
        {
            OpponentNumbering.Original.OfGood(good.Name).Should().Be(good.OriginalCode, because: good.Name);
        }
    }

    [TestMethod]
    public void ATypeAndAGoodTheOriginalLacksHaveNoNumber()
    {
        OpponentNumbering.Original.OfBuilding(new BuildingType { Name = "charcoal-burner" }).Should().BeNull();
        OpponentNumbering.Original.OfBuilding(BuildingType.None).Should().BeNull();
        OpponentNumbering.Original.OfGood("ai-token").Should().BeNull();
    }

    [TestMethod]
    public void TheMilitaryTypesAreTheGuardHutTheWatchtowerTheLargeCastleAndTheCastle()
    {
        TestCatalog
            .Of()
            .Buildings.Where(type => OpponentNumbering.Original.IsMilitary(new BuildingType { Name = type.Name }))
            .Select(type => type.Name)
            .Should()
            .BeEquivalentTo(["guard-hut", "watchtower", "large-castle", "castle"]);
    }

    static (Census Census, OpponentFields Fields) Counted(
        ContentCatalog catalog,
        IEnumerable<Building> buildings,
        int plank
    )
    {
        var players = ComputerExecutorTests.Blocks([(1, 0)]);
        var table = new BuildingTable();
        foreach (var building in buildings)
        {
            table.Add(building);
        }

        var storages = new StorageTable(catalog);
        storages
            .Of(1)
            .Place(
                new Castle
                {
                    X = 3,
                    Y = 3,
                    Height = 1,
                },
                new Dictionary<Good, int> { [Good.Plank] = plank }
            );
        var census = new Census(players, table, new SettlerTable { Capacity = 8 }, storages, catalog);
        census.Run(1);

        return (census, players.FieldsOf(1)!);
    }

    [TestMethod]
    public void TheCensusSumsTheStockOfAGoodByItsNumberWhereTheCatalogHasNoCode()
    {
        var (_, fields) = Counted(Codeless(), [], plank: 12);

        fields.Stock[7].Should().Be(12, because: "the plank is the original's good 8, the word 7");
    }

    [TestMethod]
    public void TheCensusCountsABuildingByTheNumberOfItsTypeWhereTheCatalogHasNoCode()
    {
        var mine = new Building(BuildingType.GraniteMine, 0, 0, 0, constructing: false) { Player = 1, FillLow = 3 };

        var (_, fields) = Counted(Codeless(), [mine], plank: 0);

        fields
            .Ratios[1]
            .Should()
            .Be(12288, because: "the granite mine is the original's type 5: 3 of 16 in category 1");
    }

    [TestMethod]
    public void TheCensusCountsABuildingOfATypeTheOriginalLacksNowhere()
    {
        var own = new BuildingEntry
        {
            Name = "charcoal-burner",
            TieRank = 99,
            Size = BuildingSize.None,
            Needs = new BuildingNeeds { Planks = 0, Stones = 0 },
            StandingDoor = 0,
            ConstructingDoor = 0,
            EarlyBlowStep = 0,
            LateBlowStep = 0,
            SecondFigure = false,
            IsStorage = false,
        };
        var catalog = new ContentCatalog(Codeless().Goods, [.. Codeless().Buildings, own], Codeless().Jobs);
        var burner = new Building(new BuildingType { Name = own.Name }, 0, 0, 0, constructing: false)
        {
            Player = 1,
            FillLow = 3,
        };

        var (_, fields) = Counted(catalog, [burner], plank: 0);

        fields
            .Ratios.Should()
            .OnlyContain(ratio => ratio == ushort.MaxValue, because: "no category has a weight (0 of 0)");
    }
}
