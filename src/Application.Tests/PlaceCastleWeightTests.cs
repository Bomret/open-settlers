using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The weight the castle's placement adds to the player's counter (+0x116) is the weight of the castle's entry in the content catalog, so a
// content set that states another weight for its castle rules the counter.
[TestClass]
public sealed class PlaceCastleWeightTests
{
    [TestMethod]
    public void ThePlacementAddsTheWeightOfTheCatalogsCastleEntry()
    {
        var tables = ConstructionTables.Tables();
        var castle = tables.Catalog.Require(BuildingType.Castle);
        var catalog = new ContentCatalog(
            tables.Catalog.Goods,
            tables.Catalog.Buildings.Select(entry => entry.Name == castle.Name ? entry with { Weight = 7 } : entry),
            tables.Catalog.Jobs
        );
        var game = GameBench.Create(tables.WithCatalog(catalog), GameBench.Flat());

        GameBench.Do(game, CommandKind.PlaceCastle, 15, 5);

        game.Players.Weight[0].Should().Be(7u);
    }
}
