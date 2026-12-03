using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class TickPacerTests
{
    [TestMethod]
    public void AFrameShorterThanATickRunsNoTickAndTheFractionCarries()
    {
        var pacer = new TickPacer();

        pacer.Due(0.05).Should().Be(0);
        pacer.Due(0.05).Should().Be(1, because: "two frames of 50 ms make 1.25 ticks at 12.5 ticks a second");
    }

    [TestMethod]
    public void ASecondOfFramesRunsTwelveAndAHalfTicksWhateverTheFrameRate()
    {
        var pacer = new TickPacer();
        var ticks = 0;

        for (var frame = 0; frame < 100; frame++)
        {
            ticks += pacer.Due(0.01);
        }

        ticks.Should().Be(12);
        pacer.Due(0.05).Should().Be(1, because: "the half tick that carried and 0.625 more make a tick");
    }

    [TestMethod]
    public void AFrameWithinTheBoundRunsEveryTickItHoldsAtOnce()
    {
        new TickPacer().Due(0.3).Should().Be(3, because: "0.3 s holds 3.75 ticks, below the bound of 4");
    }

    [TestMethod]
    public void ResetDropsTheCarry()
    {
        var pacer = new TickPacer();
        pacer.Due(0.07);

        pacer.Reset();

        pacer.Due(0.07).Should().Be(0);
    }

    [TestMethod]
    public void ResetReleasesAHeldPacerSoANewGameTicks()
    {
        var pacer = new TickPacer();
        pacer.Hold();

        pacer.Reset();

        pacer.Due(0.3).Should().Be(3);
    }

    [TestMethod]
    public void TheSpeedStepsThroughTheFactorsOfTheHistoryEditionAndBackToNormal()
    {
        var pacer = new TickPacer();
        var factors = new List<int> { pacer.Speed };

        for (var press = 0; press < 4; press++)
        {
            pacer.NextSpeed();
            factors.Add(pacer.Speed);
        }

        factors.Should().Equal([1, 2, 4, 8, 1]);
    }

    [TestMethod]
    public void TheSpeedMultipliesTheTicksAFrameRuns()
    {
        var pacer = new TickPacer();
        pacer.NextSpeed();
        pacer.NextSpeed();

        pacer.Due(0.3).Should().Be(15, because: "4 times 3.75 ticks");
    }

    [TestMethod]
    public void AFrameRunsAtMostFourTicksTimesTheSpeedAndDropsTheRest()
    {
        var pacer = new TickPacer();
        for (var press = 0; press < 3; press++)
        {
            pacer.NextSpeed();
        }

        pacer.Due(10).Should().Be(32, because: "a 10 s frame at 8x holds 1000 ticks; 4 times 8 run");
    }

    [TestMethod]
    public void ResetKeepsTheSpeedForTheNextGame()
    {
        var pacer = new TickPacer();
        pacer.NextSpeed();

        pacer.Reset();

        pacer.Speed.Should().Be(2);
    }
}
