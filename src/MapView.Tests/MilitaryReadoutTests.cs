using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The readout of a military building and of the castle: the enemy distance they hold, and the knights a military building wants at
// that distance (docs/rules/military-buildings.md, "The request for a knight"). The room tables are the test catalog's made-up ones.
[TestClass]
public sealed class MilitaryReadoutTests
{
    static MilitarySettings Settings(int line, int occupation) =>
        new(new Dictionary<MilitarySetting, int> { [MilitarySetting.Occupation(line)] = occupation });

    [TestMethod]
    [DataRow(0, 0, 1)]
    [DataRow(2, 3, 2)]
    [DataRow(3, 4, 3)]
    public void AMilitaryBuildingNamesItsEnemyDistanceAndTheKnightsItWantsAtThatDistance(
        int distance,
        int occupation,
        int wanted
    )
    {
        var hut = new Building(BuildingType.GuardHut, 4, 4, 0) { EnemyDistance = distance };

        var values = Thing.Of(hut, TestCatalog.Default, Settings(distance, occupation)).Values;

        values.Should().Contain(("distance", distance.ToString())).And.Contain(("wanted", wanted.ToString()));
    }

    [TestMethod]
    public void TheCastleNamesItsEnemyDistanceAndWantsNoKnights()
    {
        var castle = new Building(BuildingType.Castle, 4, 4, 0) { EnemyDistance = 2 };

        var values = Thing.Of(castle, TestCatalog.Default, Settings(2, 3)).Values;

        values.Should().Contain(("distance", "2"));
        values.Should().NotContain(value => value.Item1 == "wanted");
    }

    [TestMethod]
    public void ABuildingThatIsNoMilitaryBuildingNamesNeitherDistanceNorWantedKnights()
    {
        var farm = new Building(BuildingType.Farm, 4, 4, 0);

        var values = Thing.Of(farm, TestCatalog.Default, Settings(0, 1)).Values;

        values.Should().NotContain(value => value.Item1 == "distance" || value.Item1 == "wanted");
    }

    // The gold nibbles are byte 9 of the building: the high nibble holds the gold inside, the low nibble the gold on its way.
    [TestMethod]
    public void AMilitaryBuildingNamesTheGoldItHoldsAndTheGoldOnItsWay()
    {
        var hut = new Building(BuildingType.GuardHut, 4, 4, 0) { FillHigh = 0x21 };

        var values = Thing.Of(hut, TestCatalog.Default, Settings(0, 1)).Values;

        values.Should().Contain(("gold", "2")).And.Contain(("gold-coming", "1"));
    }

    [TestMethod]
    public void ABuildingThatIsNoMilitaryBuildingNamesNoGold()
    {
        var farm = new Building(BuildingType.Farm, 4, 4, 0) { FillHigh = 0x21 };

        var values = Thing.Of(farm, TestCatalog.Default, Settings(0, 1)).Values;

        values.Should().NotContain(value => value.Item1 == "gold" || value.Item1 == "gold-coming");
    }
}
