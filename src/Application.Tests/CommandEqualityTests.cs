using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// Two commands are equal exactly when their fields are, the road directions element by element (Command).
[TestClass]
public sealed class CommandEqualityTests
{
    static Command Road(int[]? directions) =>
        new()
        {
            Tick = 3,
            Player = 0,
            Kind = CommandKind.BuildRoad,
            X = 5,
            Y = 6,
            Directions = directions,
        };

    [TestMethod]
    public void CommandsWithTheSameFieldsAreEqualWithEqualHashes()
    {
        var one = new Command
        {
            Tick = 3,
            Player = 0,
            Kind = CommandKind.PlaceBuilding,
            X = 5,
            Y = 6,
            Directions = null,
            Building = BuildingType.Woodcutter,
        };
        var other = new Command
        {
            Tick = 3,
            Player = 0,
            Kind = CommandKind.PlaceBuilding,
            X = 5,
            Y = 6,
            Directions = null,
            Building = BuildingType.Woodcutter,
        };

        other.Should().Be(one);
        other.GetHashCode().Should().Be(one.GetHashCode());
    }

    [TestMethod]
    public void NullAndEmptyRoadDirectionsAreEqualWithEqualHashes()
    {
        Road([]).Should().Be(Road(null));
        Road([]).GetHashCode().Should().Be(Road(null).GetHashCode());
    }

    [TestMethod]
    public void DirectionsListedInAnotherOrderAreUnequal()
    {
        Road([1, 0]).Should().NotBe(Road([0, 1]));
    }

    [TestMethod]
    public void EqualDirectionsInSeparateListsAreEqualWithEqualHashes()
    {
        Road([0, 1]).Should().Be(Road([0, 1]));
        Road([0, 1]).GetHashCode().Should().Be(Road([0, 1]).GetHashCode());
    }

    [TestMethod]
    public void ADifferentBuildingMakesCommandsUnequal()
    {
        var woodcutter = new Command
        {
            Tick = 3,
            Player = 0,
            Kind = CommandKind.PlaceBuilding,
            X = 5,
            Y = 6,
            Directions = null,
            Building = BuildingType.Woodcutter,
        };
        var forester = new Command
        {
            Tick = 3,
            Player = 0,
            Kind = CommandKind.PlaceBuilding,
            X = 5,
            Y = 6,
            Directions = null,
            Building = BuildingType.Forester,
        };

        forester.Should().NotBe(woodcutter);
        (woodcutter with { Building = null }).Should().NotBe(woodcutter);
    }

    [TestMethod]
    public void ADifferentTickPlayerKindOrTileMakesCommandsUnequal()
    {
        var command = Road([0]);

        (command with { Tick = 4 }).Should().NotBe(command);
        (command with { Player = 1 }).Should().NotBe(command);
        (command with { Kind = CommandKind.PlaceFlag }).Should().NotBe(command);
        (command with { X = 6 }).Should().NotBe(command);
        (command with { Y = 7 }).Should().NotBe(command);
    }
}
