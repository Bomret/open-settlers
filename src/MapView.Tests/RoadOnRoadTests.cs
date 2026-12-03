using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// A road drawn with the Road button that ends on a node of another road is refused (docs/rules/roads.md):
// road mode does not hold view flag bit 3, so the click step refuses a road node as the error sound. The game is
// the one of RoadSplitGameTests: the castle at 15,5 with its flag at 16,6, a flag at 20,6, and a road east between them whose nodes
// 17,6 to 19,6 hold no flag. A flag at 18,8 starts the roads drawn toward them.
[TestClass]
public sealed class RoadOnRoadTests
{
    static Game Started()
    {
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x9ABC,
            },
            MapSize.Offered[0]
        );
        var game = GameFactory.Create(MadeProgram.RemovalTables(), map);
        Apply(
            game,
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 15,
                Y = 5,
            }
        );
        Apply(
            game,
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 20,
                Y = 6,
            }
        );
        Apply(
            game,
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 18,
                Y = 8,
            }
        );
        Apply(
            game,
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = 16,
                Y = 6,
                Directions = [0, 0, 0, 0],
            }
        );
        game.Network.Roads.Count.Should().Be(1, because: "the east road is built");

        return game;
    }

    static void Apply(Game game, Command command)
    {
        game.Enqueue(command);
        game.Tick();
    }

    // From 18,8 north to 18,7, then north onto 18,6, a node of the east road.
    static readonly int[] OntoTheRoad = [5, 5];

    [TestMethod]
    public void ARoadWhoseLastStepLandsOnTheNodeOfAnotherRoadIsRefused()
    {
        var game = Started();

        game.RoadPlanner.Check(18, 8, [5]).Should().Be(RoadStatus.Open);
        game.RoadPlanner.Check(18, 8, OntoTheRoad).Should().Be(RoadStatus.Refused);
    }

    [TestMethod]
    public void ARefusedRoadOnARoadLeavesTheOtherRoadAndTheMapAsTheyWere()
    {
        var game = Started();
        var roads = TestMaps.Roads(game.Map);
        var road = game.Network.Roads.Single();

        Apply(
            game,
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = 18,
                Y = 8,
                Directions = OntoTheRoad,
            }
        );

        game.Network.Roads.Count.Should().Be(1);
        game.Network.Roads.Single().Should().Be(road);
        TestMaps.Roads(game.Map).Should().Equal(roads);
        game.History.Events.All.Any(e => e.Type == EventType.SplitRoads).Should().BeFalse(because: "no split");
    }

    [TestMethod]
    public void TheClickThatLandsOnTheRoadIsIgnoredAndTheRoadBeingDrawnStays()
    {
        var game = Started();
        var drawing = new RoadDrawing(game);
        drawing.Click(18, 8);
        drawing.Click(18, 7);

        drawing.Click(18, 6).Should().BeNull();

        drawing.Nodes.ToArray().Should().Equal([(18, 8), (18, 7)]);
        game.Network.Roads.Count.Should().Be(1);
    }

    [TestMethod]
    public void ATakenBackStepNextToTheOtherRoadLeavesTheOtherRoadFlagsAndEventsAsTheyWere()
    {
        var game = Started();
        var roads = TestMaps.Roads(game.Map);
        var road = game.Network.Roads.Single();
        var events = game.History.Events.All.Count();
        var drawing = new RoadDrawing(game);
        drawing.Click(18, 8);
        drawing.Click(18, 7);
        drawing.Click(18, 6);

        drawing.Click(18, 8).Should().BeNull();

        drawing.Nodes.ToArray().Should().Equal([(18, 8)]);
        AssertUnchanged(game, road, roads, events);
    }

    [TestMethod]
    public void ACancelledRoadNextToTheOtherRoadLeavesTheOtherRoadFlagsAndEventsAsTheyWere()
    {
        var game = Started();
        var roads = TestMaps.Roads(game.Map);
        var road = game.Network.Roads.Single();
        var events = game.History.Events.All.Count();
        var drawing = new RoadDrawing(game);
        drawing.Click(18, 8);
        drawing.Click(18, 7);
        drawing.Click(18, 6);

        drawing.Cancel();

        drawing.Active.Should().BeFalse();
        AssertUnchanged(game, road, roads, events);
    }

    static void AssertUnchanged(Game game, Road road, RoadSet[] roads, int events)
    {
        game.Network.Roads.Count.Should().Be(1);
        game.Network.Roads.Single().Should().Be(road);
        TestMaps.Roads(game.Map).Should().Equal(roads);
        game.History.Events.All.Count().Should().Be(events);
    }

    [TestMethod]
    public void ARoadOntoItsOwnEarlierNodeOrAcrossAnotherRoadStaysRefused()
    {
        var game = Started();

        // From 18,8 north, east, south: the next step north-west lands on the road's own earlier node 18,7.
        game.RoadPlanner.Check(18, 8, [5, 0, 2]).Should().Be(RoadStatus.Open);
        game.RoadPlanner.Check(18, 8, [5, 0, 2, 4]).Should().Be(RoadStatus.Refused, because: "its own earlier node");
        game.RoadPlanner.Check(18, 8, [5, 5, 5]).Should().Be(RoadStatus.Refused, because: "across the east road");
    }
}
