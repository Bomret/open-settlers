using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The road the computer player's search chose goes out as a flag and a road command; the game decides (INV-0020). A road it refuses leaves no flag
// behind that the original's search would not leave.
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

    static (bool Built, List<int> Kinds) Run(RoadPlan plan, params int[] refused)
    {
        List<int> kinds = [];
        var built = GameFactory.BuildRoad(
            new RoadNetwork(),
            (command, _) =>
            {
                kinds.Add(command.Kind);

                return !refused.Contains(command.Kind);
            },
            1,
            5,
            6,
            plan
        );

        return (built, kinds);
    }

    [TestMethod]
    public void ARoadTheGameRefusesTakesBackTheFlagItPlacedAtItsEnd()
    {
        var (built, kinds) = Run(Plan, CommandKind.BuildRoad);

        built.Should().BeFalse();
        kinds.Should().Equal(CommandKind.PlaceFlag, CommandKind.BuildRoad, CommandKind.RemoveFlag);
    }

    [TestMethod]
    public void ARoadToAFlagThatStandsLeavesNoFlagToTakeDown()
    {
        var (built, kinds) = Run(Plan with { EndsAtNewFlag = false }, CommandKind.BuildRoad);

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
}
