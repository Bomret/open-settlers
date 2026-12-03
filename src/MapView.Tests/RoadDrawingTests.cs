using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The stand-in interface draws a road a step at a time and sends one BuildRoad command when it reaches a flag. The
// game is the one of RoadWorld.TwoFlags: the castle's flag at 16,6 and a second flag at 18,6.
[TestClass]
public sealed class RoadDrawingTests
{
    [TestMethod]
    public void AClickOnAFlagStartsARoadAndTheClicksOnTheNextNodesTakeItStepByStep()
    {
        var game = RoadWorld.TwoFlags();
        var drawing = new RoadDrawing(game);

        drawing.Click(16, 6).Should().BeNull();
        drawing.Active.Should().BeTrue();
        drawing.Click(17, 6).Should().BeNull();

        drawing.Nodes.ToArray().Should().Equal([(16, 6), (17, 6)]);
        game.Network.Roads.Count.Should().Be(0);
    }

    [TestMethod]
    public void TheStepThatReachesAFlagEndsTheDrawingAndHandsBackTheCommandThatBuildsTheRoad()
    {
        var game = RoadWorld.TwoFlags();
        var drawing = new RoadDrawing(game);
        drawing.Click(16, 6);
        drawing.Click(17, 6);

        var command = drawing.Click(18, 6);

        command.Should().NotBeNull();
        command.Value.Kind.Should().Be(CommandKind.BuildRoad);
        command.Value.Directions!.ToArray().Should().Equal([0, 0]);
        drawing.Active.Should().BeFalse();
        game.Enqueue(command.Value);
        game.Tick();
        game.Network.Roads.Count.Should().Be(1);
    }

    [TestMethod]
    public void AClickOnTheNodeBeforeTheEndTakesTheLastStepBack()
    {
        var game = RoadWorld.TwoFlags();
        var drawing = new RoadDrawing(game);
        drawing.Click(16, 6);
        drawing.Click(17, 6);

        drawing.Click(16, 6).Should().BeNull();

        drawing.Nodes.ToArray().Should().Equal([(16, 6)]);
    }

    [TestMethod]
    public void ARefusedStepAndAClickAwayFromTheEndChangeNothing()
    {
        var game = RoadWorld.TwoFlags();
        var drawing = new RoadDrawing(game);
        drawing.Click(16, 6);

        // The castle stands north-west of its flag: a road may not run into it. 20,6 is no neighbour of the start.
        drawing.Click(15, 5).Should().BeNull();
        drawing.Click(20, 6).Should().BeNull();

        drawing.Nodes.ToArray().Should().Equal([(16, 6)]);
    }

    [TestMethod]
    public void ACancelledRoadLeavesNoStateBehindAndANodeWithoutAFlagStartsNone()
    {
        var game = RoadWorld.TwoFlags();
        var same = RoadWorld.TwoFlags();
        var drawing = new RoadDrawing(game);

        drawing.Click(17, 6);
        drawing.Active.Should().BeFalse();
        drawing.Click(16, 6);
        drawing.Click(17, 6);
        drawing.Cancel();
        game.Tick();
        same.Tick();

        drawing.Active.Should().BeFalse();
        drawing.Nodes.Should().BeEmpty();
        game.Digest().Should().Be(same.Digest());
    }

    [TestMethod]
    public void ARoadOverTheWrappingEdgeContinuesInUnwrappedCoordinates()
    {
        var game = RoadWorld.TwoFlags();
        var drawing = new RoadDrawing(game);
        drawing.Click(16, 6);
        drawing.Click(16, 7);

        // A click on the node a wrapped map's edge shares with the end counts as a step: the column 16 + 32 is 16 again.
        drawing.Click(16 + 32, 8).Should().BeNull();
        drawing.Nodes.Count.Should().Be(3);
        drawing.Nodes[^1].Should().Be((16, 8));
    }
}
