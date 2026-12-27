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

    // The road rules judge the road before its far flag goes out: a water road from the flag at 14,11 over three steps to a node without a flag.
    [TestMethod]
    public void ARoadWhoseFarFlagIsNotPlacedYetIsJudgedByTheRoadRules()
    {
        static string Strip(int row) => Grid('g', (row, new string('g', 14) + "www" + new string('g', 15)));
        var layout = Layout
            .Read(
                Text(
                    terrain: Strip(10),
                    lower: Strip(11),
                    extra: """
                    "castle": {"x": 10, "y": 10}, "flags": [{"x": 14, "y": 11}],
                    """
                ),
                "test.jsonc"
            )
            .Layout!;
        var game = NewGame(layout);
        layout.Apply(game).Should().BeNull();
        var planner = new RoadPlanner(game.Tables, game.Map, game.Players, 0);

        planner.Check(14, 11, [0, 0, 0]).Should().Be(RoadStatus.Open);
        planner.Check(14, 11, [0, 0, 0], flagAtEnd: true).Should().Be(RoadStatus.Complete);
        planner.Check(14, 11, [0, 0, 0, 3], flagAtEnd: true).Should().NotBe(RoadStatus.Complete);
    }
}
