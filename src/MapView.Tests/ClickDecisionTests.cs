using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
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

    // The castle at 10,10 with an own watchtower of three knights at 14,10, and the second party's guard hut at 24,12: the hut is at the enemy
    // distance 3, and the tower can send two knights above the kept minimum.
    static Game AttackWorld()
    {
        var read = Layout.Read(
            LayoutText.Text(
                extra: """
                "castle": {"x": 10, "y": 10},
                "buildings": [
                  {"type": "watchtower", "x": 14, "y": 10, "knights": {"knight-level-0": 3}},
                  {"type": "guard-hut", "x": 24, "y": 12, "player": 1}
                ]
                """
            ),
            "test.jsonc"
        );
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        var tables = MadeProgram.MadeTables(catalog: TestCatalog.StandIn(TestCatalog.Buildings()));
        var game = GameFactory.Create(tables, read.Layout!.BuildMap(), setup: read.Layout.Setup);
        read.Layout.Apply(game).Should().BeNull();
        game.Players.Military[0].TrySet(MilitarySetting.Occupation(3), 4).Should().BeTrue();
        game.Players.Military[0].TrySet(MilitarySetting.Kept(3), 0).Should().BeTrue();

        return game;
    }

    [TestMethod]
    public void WithTheAttackButtonPressedAClickOnAnEnemyMilitaryBuildingSendsTheOffer()
    {
        var game = AttackWorld();

        var command = ClickDecision.Decide(
            ClickMode.None with
            {
                Attack = true,
            },
            game,
            game.Map,
            null,
            Refuses,
            24,
            12
        );

        command
            .Should()
            .Be(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.Attack,
                    X = 24,
                    Y = 12,
                    Value = 2,
                }
            );
    }

    [TestMethod]
    public void TheAttackCountOfTheModeReplacesTheOffer()
    {
        var game = AttackWorld();

        var command = ClickDecision.Decide(
            ClickMode.None with
            {
                Attack = true,
                AttackCount = 1,
            },
            game,
            game.Map,
            null,
            Refuses,
            24,
            12
        );

        command!.Value.Value.Should().Be(1);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, true)]
    public void WithTheAttackButtonPressedAClickElsewhereIssuesNothingAndNeverPlacesAnything(bool flag, bool building)
    {
        var game = AttackWorld();
        var mode = ClickMode.None with
        {
            Attack = true,
            Flag = flag,
            Buildings = building ? [BuildingType.Sawmill] : null,
        };

        foreach (var (x, y) in new[] { (20, 20), (14, 10), (11, 11) })
        {
            ClickDecision.Decide(mode, game, game.Map, null, Refuses, x, y).Should().BeNull();
        }
    }

    [TestMethod]
    [DataRow(false, false, false)]
    [DataRow(true, false, false)]
    [DataRow(false, true, false)]
    [DataRow(false, false, true)]
    public void OutsideAttackModeAClickOnAnotherPlayersBuildingOrFlagIssuesNothing(
        bool flag,
        bool building,
        bool geologist
    )
    {
        var game = AttackWorld();
        var hut = game.Buildings.Single(b => b.Player == 1);
        var hutFlag = game.Flags[hut.Flag];
        var mode = ClickMode.None with
        {
            Flag = flag,
            Geologist = geologist,
            Buildings = building ? [BuildingType.Sawmill] : null,
        };

        foreach (var (x, y) in new[] { (hut.X, hut.Y), (hutFlag.X, hutFlag.Y) })
        {
            ClickDecision.Decide(mode, game, game.Map, null, Refuses, x, y).Should().BeNull();
        }

        ClickDecision
            .Decide(ClickMode.None with { Attack = true }, game, game.Map, null, Refuses, hut.X, hut.Y)
            .Should()
            .NotBeNull(because: "attack mode sends the offer against the enemy military building");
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
