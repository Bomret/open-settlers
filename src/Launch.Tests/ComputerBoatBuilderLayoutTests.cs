using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

// layouts/computer-boat-builder.jsonc: the computer player builds boat builders from its castle's stock, while it holds fewer than eight boats
// (play/computer-boat-builder.play checks the same in the game view).
[TestClass]
public sealed class ComputerBoatBuilderLayoutTests
{
    // The first boat reaches the castle of player 1 by tick 10484 on the basic set and by tick 110372 on the History Edition.
    const int BasicBound = 11000;
    const int HistoryEditionBound = 111000;

    // The stock of the layout's castle of player 1, which a test extends.
    const string Stock = "\"hammer\": 30";

    static Game Played(RuleTables tables, int ticks, string stock = Stock)
    {
        var path = Path.Combine(PythonTool.RepoRoot(), "layouts", "computer-boat-builder.jsonc");
        var game = ComputerOpponentLayoutTests.Started(
            tables,
            Layout.Read(File.ReadAllText(path).Replace(Stock, stock, System.StringComparison.Ordinal), path)
        );
        for (var tick = 0; tick < ticks; tick++)
        {
            game.Tick();
        }

        return game;
    }

    static Building[] BoatBuilders(Game game) =>
        [.. game.Buildings.Where(b => !b.IsFree && b.Player == 1 && b.Type == BuildingType.BoatBuilder)];

    static void AssertABoatReachesTheCastle(RuleTables tables, int bound)
    {
        var game = Played(tables, bound);

        var huts = BoatBuilders(game);
        huts.Should().NotBeEmpty(because: "the computer player places a boat builder");
        var hut = game.Buildings.ToList().IndexOf(huts[0]);
        game.History.EventsOf(game.History.BuildingId(hut))
            .Should()
            .Contain(
                e => e.Type == EventType.PlaceBuilding && e.Cause.Kind == Cause.PlacedKind,
                because: "it placed it by a command"
            );
        game.StorageOf(1).Count(Good.Boat).Should().BePositive(because: "its boat builder made a boat");
    }

    [TestMethod]
    public void TheComputerPlayerPlacesABoatBuilderThatMakesABoatOnTheBasicSet() =>
        AssertABoatReachesTheCastle(ComputerOpponentLayoutTests.Basic(), BasicBound);

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheComputerPlayerPlacesABoatBuilderThatMakesABoatOnTheHistoryEdition() =>
        AssertABoatReachesTheCastle(ComputerOpponentLayoutTests.HistoryEdition(), HistoryEditionBound);

    [TestMethod]
    public void WithEightBoatsInStockTheComputerPlayerAsksForNoBoatBuilder()
    {
        var game = Played(ComputerOpponentLayoutTests.Basic(), BasicBound, Stock + ", \"boat\": 8");

        BoatBuilders(game).Should().BeEmpty();
    }

    [TestMethod]
    public void OnASetWithoutTheBoatBuilderTheComputerPlayerPlaysOn()
    {
        var basic = ComputerOpponentLayoutTests.Basic();
        var tables = basic.WithCatalog(
            new ContentCatalog(
                basic.Catalog.Goods,
                basic.Catalog.Buildings.Where(entry => entry.Name != BuildingType.BoatBuilder.Name),
                basic.Catalog.Jobs
            )
        );

        var game = Played(tables, BasicBound);

        BoatBuilders(game).Should().BeEmpty();
        game.Buildings.Count(b => !b.IsFree && b.Player == 1 && !b.Constructing)
            .Should()
            .BeGreaterThan(3, because: "the computer player builds its other buildings");
    }
}
