using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The countdown step of the settler pass (0x428a75), with the two answers of the player state it takes from outside.
[TestClass]
public sealed class PlayerEmergencyCountdownsTests
{
    [TestMethod]
    public void TheStepAsksForEachPlayerInPlayerOrderAndCountsAsTheAnswersSay()
    {
        var state = new PlayerEmergencyCountdowns();
        List<int> asked = [];
        for (var player = 0; player < Territory.Players; player++)
        {
            var countdowns = state.Countdowns(player);
            (countdowns.First, countdowns.Surge, countdowns.SurgeRuns) = (5, 9, true);
        }

        state.StepCountdowns(
            player =>
            {
                asked.Add(player);

                return player != 2;
            },
            player => player == 1
        );

        asked.Should().Equal(0, 1, 2, 3);
        state.Countdowns(0).First.Should().Be(5);
        state.Countdowns(1).First.Should().Be(4);
        state.Countdowns(2).Surge.Should().Be(9);
        state.Countdowns(3).Surge.Should().Be(8);
    }
}
