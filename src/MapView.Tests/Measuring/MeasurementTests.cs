using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView.Measuring;

namespace OpenSettlers.Tests.Measuring;

[TestClass]
public sealed class MeasurementTests
{
    static DrawnRun Run(double seconds = 0.08, bool drawn = true)
    {
        var run = new DrawnRun(secondsPerLevel: 2, levels: [0.25f, 1f], places: 1);
        while (!run.Done)
        {
            run.Tick(2);
            run.Frame(seconds, 1, drawn, focused: true);
        }

        return run;
    }

    static Durations Frames(double longest)
    {
        var frames = new Durations();
        frames.Add(16);
        frames.Add(longest);

        return frames;
    }

    static Measurement Held() =>
        new()
        {
            Machine = "Test machine, 8 processors",
            Build = "debug build, optimized code",
            WorldNumber = "1234567812345678",
            Size = 8,
            FirstTick = 240_000,
            Counts = new GameCounts
            {
                Settlers = 5000,
                Buildings = 500,
                Flags = 900,
            },
            Run = Run(),
            Dropped = 0,
            Save = TimeSpan.FromSeconds(0.25),
            Load = TimeSpan.FromSeconds(0.5),
            PlaceBuilding = Frames(40),
            PlaceRoad = Frames(50),
        };

    [TestMethod]
    public void AGameThatKeepsNormalSpeedHolds()
    {
        Held().Problems.Should().BeEmpty();
        Held().Lines[^1].Should().Be("held: normal speed with no dropped tick");
    }

    [TestMethod]
    public void EachBrokenBoundIsAProblemOfItsOwn()
    {
        var held = Held();

        (held with { Counts = held.Counts with { Flags = 899 } })
            .Problems.Should()
            .Equal(["the game is not late: 5000 settlers, 500 buildings, 899 flags"]);
        (held with { Dropped = 3 }).Problems.Should().Equal(["the pacer dropped 3 ticks"]);
        (held with { Run = Run(seconds: 0.2) }).Problems.Should().Equal(["the game is 75 ticks behind the clock"]);
        (held with { Run = Run(drawn: false) })
            .Problems.Should()
            .Equal(["the window could not draw 50 frames: it was covered or minimized"]);
        (held with { Save = TimeSpan.FromSeconds(5) }).Problems.Should().Equal(["saving took 5.0 s"]);
        (held with { Load = TimeSpan.FromSeconds(6) }).Problems.Should().Equal(["loading took 6.0 s"]);
        (held with { PlaceBuilding = Frames(100.5) })
            .Problems.Should()
            .Equal(["placing a building drew a frame of 100.5 ms"]);
        (held with { PlaceRoad = null }).Problems.Should().Equal(["no road could be placed"]);
    }

    [TestMethod]
    public void TheReportStatesTheMachineTheBuildTheGameTheZoomLevelsAndTheVerdict()
    {
        var lines = string.Join("\n", (Held() with { Dropped = 3 }).Lines);

        lines
            .Should()
            .Be(
                """
                machine: Test machine, 8 processors
                build: debug build, optimized code
                game: seed 1234567812345678, size 8, from tick 240000, 5000 settlers, 500 buildings, 900 flags
                saving: 0.25 s, loading: 0.50 s
                zoom 0.25: 25 ticks, frames 25 times, average 80.0 ms, median 80.0 ms, 99 in 100 within 80.0 ms, longest 80.0 ms
                zoom 1.00: 25 ticks, frames 25 times, average 80.0 ms, median 80.0 ms, 99 in 100 within 80.0 ms, longest 80.0 ms
                drawn: 50 ticks in 4.0 s, 3 dropped, 0 behind the clock
                ticks: 50 times, average 2.0 ms, median 2.0 ms, 99 in 100 within 2.0 ms, longest 2.0 ms
                frames: 50 times, average 80.0 ms, median 80.0 ms, 99 in 100 within 80.0 ms, longest 80.0 ms
                placing a building: frames 2 times, average 28.0 ms, median 16.0 ms, 99 in 100 within 40.0 ms, longest 40.0 ms
                placing a road: frames 2 times, average 33.0 ms, median 16.0 ms, 99 in 100 within 50.0 ms, longest 50.0 ms
                window: 0 frames not drawn, 0 without the focus
                FAILED: the pacer dropped 3 ticks
                """
            );
    }
}
