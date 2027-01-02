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

    // Runs the ticks that fall due in frames of 0.1 s, as the game view does.
    static void RunFrames(TickPacer pacer, Game game, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            for (var due = pacer.Due(0.1); due > 0; due--)
            {
                game.Tick();
            }
        }
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(1000)]
    public void APausedGameKeepsItsDigestHoweverLongThePauseLastsAndRunsOnFromItsTickWithNoBacklog(int frames)
    {
        var game = WoodcuttingWorld.World(true, out _);
        var pacer = new TickPacer();
        RunFrames(pacer, game, 8);
        var (tick, digest) = (game.TickCount, game.Digest());

        pacer.TogglePause();
        RunFrames(pacer, game, frames);

        pacer.Paused.Should().BeTrue();
        game.TickCount.Should().Be(tick);
        game.Digest().Should().Be(digest);

        pacer.TogglePause();
        RunFrames(pacer, game, 8);

        pacer.Paused.Should().BeFalse();
        game.TickCount.Should().Be(tick + 10, because: "0.8 s are 10 ticks, and the pause adds none");
    }

    [TestMethod]
    public void AShotOfAPausedGameLeavesItPaused()
    {
        var pacer = new TickPacer();
        pacer.TogglePause();

        pacer.ShotTaken();

        pacer.Due(0.3).Should().Be(0);
        pacer.Paused.Should().BeTrue();
    }

    [TestMethod]
    public void ANewGameStartsUnpaused()
    {
        var pacer = new TickPacer();
        pacer.TogglePause();
        pacer.Paused.Should().BeTrue();

        pacer.Reset();

        pacer.Paused.Should().BeFalse();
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
    public void ThePacerCountsTheTicksItDropsAndNoneOfAPause()
    {
        var pacer = new TickPacer();

        pacer.Due(0.3);
        pacer.Dropped.Should().Be(0, because: "3.75 ticks are within the bound of 4");

        pacer.Due(1);
        pacer.Dropped.Should().Be(9, because: "0.75 carried and 12.5 make 13 whole ticks, and 4 of them run");

        pacer.Due(0.8);
        pacer.Dropped.Should().Be(15, because: "10 ticks fell due, and 4 of them run");

        pacer.TogglePause();
        pacer.Due(100);
        pacer.Dropped.Should().Be(15, because: "no tick falls due in a pause");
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
