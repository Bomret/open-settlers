using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.MapView.Measuring;

namespace OpenSettlers.Tests.Measuring;

[TestClass]
public sealed class DrawnRunTests
{
    // Frames of 80 ms, each of which runs the tick that fell due.
    static void Play(DrawnRun run, int frames, double seconds = 0.08, int ticks = 1, bool drawn = true)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            run.Frame(seconds, ticks, drawn, focused: true);
        }
    }

    [TestMethod]
    public void EveryLevelShowsForItsSecondsOfGameTimeAndTheViewVisitsEachPlaceInIt()
    {
        var run = new DrawnRun(secondsPerLevel: 4, levels: [1f, 2f], places: 4);
        var shown = new List<(float Scale, int Place)>();

        while (!run.Done)
        {
            shown.Add((run.Scale, run.Place));
            Play(run, 1);
        }

        // 4 s are 50 ticks.
        shown.Count(at => at.Scale == 1f).Should().Be(50);
        shown.Count(at => at.Scale == 2f).Should().Be(50);
        shown.Distinct().Should().HaveCount(8, because: "both levels show all four places");
    }

    [TestMethod]
    public void TimeTheGameDidNotGetIsATickBehindTheClockAlthoughNoTickWasDropped()
    {
        var run = new DrawnRun(secondsPerLevel: 60, levels: [1f], places: 1);

        Play(run, 100);
        run.Behind.Should().Be(0);

        // Frames of 200 ms hold 2.5 ticks each and run 2.
        Play(run, 10, seconds: 0.2, ticks: 2);
        run.Behind.Should().Be(5);
    }

    [TestMethod]
    public void AFrameTheWindowCouldNotDrawIsCountedAndItsTimeIsNoDrawnFrames()
    {
        var run = new DrawnRun(secondsPerLevel: 60, levels: [1f], places: 1);

        Play(run, 3, seconds: 0.016, ticks: 0);
        Play(run, 2, seconds: 5, ticks: 0, drawn: false);

        run.NotDrawn.Should().Be(2);
        run.Frames.Count.Should().Be(3);
        run.Frames.Longest.Should().BeApproximately(16, 1e-9);
    }

    [TestMethod]
    public void TheDurationsGiveTheAverageTheMedianThe99thPercentileAndTheLongest()
    {
        var durations = new Durations();
        foreach (var ms in Enumerable.Range(1, 100).Reverse())
        {
            durations.Add(ms);
        }

        durations
            .ToString()
            .Should()
            .Be("100 times, average 50.5 ms, median 50.0 ms, 99 in 100 within 99.0 ms, longest 100.0 ms");
        new Durations().ToString().Should().Be("none");
    }

    [TestMethod]
    public void TheLevelsAreTheScalesTheZoomKeysReachFromTheSmallestToTheLargest()
    {
        var levels = Zoom.Levels;

        levels[0].Should().Be(Zoom.Min);
        levels[^1].Should().Be(Zoom.Max);
        levels.Should().Contain(1f).And.BeInAscendingOrder();
        levels
            .Zip(levels.Skip(1), (low, high) => high / low)
            .Should()
            .OnlyContain(step => step <= Zoom.Step * 1.0001f, because: "a key press skips no level");
    }
}
