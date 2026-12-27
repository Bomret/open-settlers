using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Transport;
using OpenSettlers.Domain;
using static OpenSettlers.Adapters.Testing.LayoutGames;
using static OpenSettlers.Testing.LayoutText;

namespace OpenSettlers.Tests.Computer;

// The road the computer player's search chose goes out as a flag and a road command; the game decides (INV-0020). A road the rules refuse is
// judged before its far flag goes out, so it leaves no flag behind.
[TestClass]
public sealed class ComputerRoadCommandsTests
{
    static readonly RoadPlan Plan = new()
    {
        Directions = [0, 0, 1],
        EndX = 8,
        EndY = 6,
        EndsAtNewFlag = true,
        Score = 3,
    };

    static (bool Built, List<int> Kinds) Run(RoadPlan plan, params int[] refused) =>
        Run(plan, roadAllowed: true, refused);

    static (bool Built, List<int> Kinds) Run(RoadPlan plan, bool roadAllowed, params int[] refused)
    {
        List<int> kinds = [];
        var built = GameFactory.BuildRoad(
            new RoadNetwork(),
            (command, _) =>
            {
                kinds.Add(command.Kind);

                return !refused.Contains(command.Kind);
            },
            (_, _, _, _) => roadAllowed,
            1,
            5,
            6,
            plan
        );

        return (built, kinds);
    }

    [TestMethod]
    public void ARoadTheRulesRefuseSendsNeitherItsEndFlagNorTheRoad()
    {
        var (built, kinds) = Run(Plan, roadAllowed: false);

        built.Should().BeFalse();
        kinds.Should().BeEmpty();
    }

    [TestMethod]
    public void AFlagThatTakesInRoadsDoesSoBeforeItsRoadIsDrawn()
    {
        var (_, kinds) = Run(Plan with { TakesInRoads = true });

        kinds.Should().Equal(CommandKind.PlaceFlag, CommandKind.TakeInRoads, CommandKind.BuildRoad);
    }

    [TestMethod]
    public void ARoadToAFlagThatStandsIsSentAsItIs()
    {
        var (built, kinds) = Run(Plan with { EndsAtNewFlag = false }, roadAllowed: false, CommandKind.BuildRoad);

        built.Should().BeFalse();
        kinds.Should().Equal(CommandKind.BuildRoad);
    }

    [TestMethod]
    public void ARefusedEndFlagSendsNoRoad()
    {
        var (built, kinds) = Run(Plan, CommandKind.PlaceFlag);

        built.Should().BeFalse();
        kinds.Should().Equal(CommandKind.PlaceFlag);
    }

    // A strip of water three steps long east of the flag of player 1, a computer player, at 14,11: the fourth step runs over land.
    static Game BesideAWaterStrip()
    {
        static string Strip(int row) => Grid('g', (row, new string('g', 14) + "www" + new string('g', 15)));
        var layout = Layout
            .Read(
                Text(
                    terrain: Strip(10),
                    lower: Strip(11),
                    extra: """
                    "castle": {"x": 10, "y": 10, "player": 1, "computer": {"character": 3, "intelligence": 40}},
                    "flags": [{"x": 14, "y": 11, "player": 1}],
                    """
                ),
                "test.jsonc"
            )
            .Layout!;
        var game = NewGame(layout);
        layout.Apply(game).Should().BeNull();

        return game;
    }

    // The road rules judge the road before its far flag goes out: a water road from the flag at 14,11 over three steps to a node without a flag.
    [TestMethod]
    public void ARoadWhoseFarFlagIsNotPlacedYetIsJudgedByTheRoadRules()
    {
        var game = BesideAWaterStrip();
        var planner = new RoadPlanner(game.Tables, game.Map, game.Players, 1);

        planner.Check(14, 11, [0, 0, 0]).Should().Be(RoadStatus.Open);
        planner.Check(14, 11, [0, 0, 0], flagAtEnd: true).Should().Be(RoadStatus.Complete);
        planner
            .Check(14, 11, [0, 0, 0, 0], flagAtEnd: true)
            .Should()
            .Be(RoadStatus.Refused, because: "a road with one step beside land and the rest over water is no road");
    }

    // The judgment and the sink of the game: a road of three water steps gets its end flag, and one that goes on over land gets none.
    [TestMethod]
    [DataRow(3, true)]
    [DataRow(4, false)]
    public void TheGamePlacesTheEndFlagOnlyWithARoadTheRoadRulesAllow(int steps, bool allowed)
    {
        var game = BesideAWaterStrip();
        var before = (Flags: game.Flags.Count(flag => !flag.IsFree), Roads: game.Network.Roads.Count, game.Digest());

        var built = GameFactory.BuildRoad(
            game.Network,
            game.Sink.Send,
            (player, x, y, directions) =>
                GameFactory.RoadAllowed(game.Tables, game.Map, game.Players, player, x, y, directions),
            1,
            14,
            11,
            new RoadPlan
            {
                Directions = [.. Enumerable.Repeat(0, steps)],
                EndX = 14 + steps,
                EndY = 11,
                EndsAtNewFlag = true,
                Score = 3,
            }
        );

        built.Should().Be(allowed);
        var after = (Flags: game.Flags.Count(flag => !flag.IsFree), Roads: game.Network.Roads.Count, game.Digest());
        if (allowed)
        {
            after.Flags.Should().Be(before.Flags + 1);
            after.Roads.Should().Be(before.Roads + 1);
        }
        else
        {
            after.Should().Be(before, because: "a refused road places no flag and changes nothing");
        }
    }
}
