using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The map view's click-to-command decision: each branch, with the command it issues. The game is the one of
// RoadWorld.TwoFlags: the castle's flag at 16,6 and a second flag at 18,6, two ticks in.
[TestClass]
public sealed class ClickDecisionTests
{
    static readonly System.Func<int, int, int?> Refuses = (_, _) => null;

    static Command? Decide(
        ClickMode mode,
        Game? game,
        RoadDrawing? drawing = null,
        System.Func<int, int, int?>? removal = null
    )
    {
        return ClickDecision.Decide(mode, game, game?.Map, drawing, removal ?? Refuses, 20, 8);
    }

    [TestMethod]
    public void WithNoGameACastleClickIssuesNothing()
    {
        Decide(ClickMode.None, null).Should().BeNull();
    }

    [TestMethod]
    public void WithNoMapACastleClickIssuesNothing()
    {
        var game = RoadWorld.TwoFlags();

        ClickDecision.Decide(ClickMode.None, game, null, null, Refuses, 20, 8).Should().BeNull();
    }

    [TestMethod]
    public void WithNoButtonPressedAClickPlacesTheCastleAtTheCurrentTickForPlayerZero()
    {
        var game = RoadWorld.TwoFlags();

        var command = Decide(ClickMode.None, game);

        command
            .Should()
            .Be(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.PlaceCastle,
                    X = 20,
                    Y = 8,
                }
            );
        game.TickCount.Should().NotBe(0);
    }

    [TestMethod]
    public void WithTheFlagButtonPressedAClickPlacesAFlag()
    {
        var game = RoadWorld.TwoFlags();

        var command = Decide(ClickMode.None with { Flag = true }, game);

        command
            .Should()
            .Be(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.PlaceFlag,
                    X = 20,
                    Y = 8,
                }
            );
    }

    [TestMethod]
    public void WithTheGeologistButtonPressedAClickAsksToSendAGeologistToTheNode()
    {
        var game = RoadWorld.TwoFlags();

        var command = Decide(ClickMode.None with { Geologist = true, Flag = true }, game);

        command
            .Should()
            .Be(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.SendGeologist,
                    X = 20,
                    Y = 8,
                }
            );
    }

    [TestMethod]
    public void WithABuildingButtonPressedAClickPlacesThatBuildingInsteadOfAFlag()
    {
        var game = RoadWorld.TwoFlags();
        var mode = ClickMode.None with { Flag = true, Buildings = [BuildingType.Sawmill] };

        var command = Decide(mode, game);

        command
            .Should()
            .Be(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.PlaceBuilding,
                    X = 20,
                    Y = 8,
                    Building = BuildingType.Sawmill,
                }
            );
    }

    [TestMethod]
    public void WithTwoBuildingButtonsPressedAClickPlacesTheFirstOne()
    {
        var game = RoadWorld.TwoFlags();
        var mode = ClickMode.None with { Buildings = [BuildingType.Woodcutter, BuildingType.Sawmill] };

        var command = Decide(mode, game);

        command!.Value.Building.Should().Be(BuildingType.Woodcutter);
    }

    [TestMethod]
    public void InRemoveModeAClickIssuesTheRemovalTheCheckGivesAtTheCurrentTick()
    {
        var game = RoadWorld.TwoFlags();
        var mode = ClickMode.None with { Remove = true, Flag = true };

        var command = Decide(mode, game, removal: (_, _) => CommandKind.RemoveRoad);

        command
            .Should()
            .Be(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.RemoveRoad,
                    X = 20,
                    Y = 8,
                }
            );
    }

    [TestMethod]
    public void InRemoveModeARefusedRemovalIssuesNothingAndDoesNotFallThroughToPlacing()
    {
        var game = RoadWorld.TwoFlags();
        var mode = ClickMode.None with { Remove = true, Flag = true, Buildings = [BuildingType.Sawmill] };

        Decide(mode, game).Should().BeNull();
    }

    [TestMethod]
    public void InRoadModeADrawingThatDoesNotReachAFlagIssuesNothing()
    {
        var game = RoadWorld.TwoFlags();
        var drawing = new RoadDrawing(game);
        var mode = ClickMode.None with { Road = true, Flag = true };

        ClickDecision.Decide(mode, game, game.Map, drawing, Refuses, 16, 6).Should().BeNull();
        ClickDecision.Decide(mode, game, game.Map, drawing, Refuses, 17, 6).Should().BeNull();
        drawing.Active.Should().BeTrue();
    }

    [TestMethod]
    public void InRoadModeADrawingThatReachesAFlagIssuesTheBuildRoadCommandAtTheCurrentTick()
    {
        var game = RoadWorld.TwoFlags();
        var drawing = new RoadDrawing(game);
        var mode = ClickMode.None with { Road = true };
        ClickDecision.Decide(mode, game, game.Map, drawing, Refuses, 16, 6);
        ClickDecision.Decide(mode, game, game.Map, drawing, Refuses, 17, 6);

        var command = ClickDecision.Decide(mode, game, game.Map, drawing, Refuses, 18, 6);

        command
            .Should()
            .Be(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.BuildRoad,
                    X = 16,
                    Y = 6,
                    Directions = [0, 0],
                }
            );
    }

    [TestMethod]
    public void InRoadModeWithNoRoadBeingDrawnTheClickFallsThroughToTheLaterChoices()
    {
        var game = RoadWorld.TwoFlags();

        var flag = Decide(ClickMode.None with { Road = true, Flag = true }, game);
        var castle = Decide(ClickMode.None with { Road = true }, game);
        var building = Decide(ClickMode.None with { Road = true, Buildings = [BuildingType.Sawmill] }, game);
        var removal = Decide(
            ClickMode.None with
            {
                Road = true,
                Remove = true,
            },
            game,
            removal: (_, _) => CommandKind.RemoveFlag
        );

        flag!.Value.Kind.Should().Be(CommandKind.PlaceFlag);
        castle!.Value.Kind.Should().Be(CommandKind.PlaceCastle);
        building!.Value.Building.Should().Be(BuildingType.Sawmill);
        removal!.Value.Kind.Should().Be(CommandKind.RemoveFlag);
    }
}
