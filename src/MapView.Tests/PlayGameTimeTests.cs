using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// A play script names, compares, and bounds moments by game time (ticks of 80 milliseconds, written [h:]m:ss[.ff]).
[TestClass]
public sealed class PlayGameTimeTests
{
    static PlayScript Parse(string text) => PlayScript.Parse(text, "play/t.play");

    static string Problem(string line)
    {
        var script = Parse("wait 1\n" + line);
        script.Problems.Should().HaveCount(1, because: line);
        script.Problems[0].Should().StartWith("play/t.play line 2: ");

        return script.Problems[0];
    }

    [TestMethod]
    [DataRow("mark 1:2")]
    [DataRow("mark 1:20.00")]
    public void AMarkLabelThatHoldsAColonIsRefused(string line)
    {
        Problem(line).Should().Contain($"'{line[5..]}' holds ':', a mark's label does not");
    }

    [TestMethod]
    public void AMarkLabelWithoutAColonStillReads()
    {
        Parse("mark start").Problems.Should().BeEmpty();
    }

    static int MaxOf(string line)
    {
        var script = Parse(line);
        script.Problems.Should().BeEmpty();

        return ((FastForwardStep)script.Steps.Single()).MaxTicks;
    }

    [TestMethod]
    [DataRow("fast-forward woodcutter carrying max 0:00.16", 2)]
    [DataRow("fast-forward woodcutter carrying max 0:00.01", 1)]
    [DataRow("fast-forward woodcutter state 17 max 0:00.00", 0)]
    [DataRow("fast-forward until logs >= 99 max 0:30", 375)]
    [DataRow("fast-forward until logs >= 99 max 47721:51:31.76", int.MaxValue)]
    [DataRow("fast-forward until logs >= 99 max 1000", 1000)]
    public void AFastForwardBoundOfGameTimeRoundsUpToTheNextTick(string line, int ticks)
    {
        MaxOf(line).Should().Be(ticks);
    }

    [TestMethod]
    [DataRow("fast-forward until logs >= 99 max 47721:51:31.77", "47721:51:31.77")]
    [DataRow("fast-forward woodcutter carrying max 1:60", "1:60")]
    [DataRow("fast-forward woodcutter state 17 max 1:00.123", "1:00.123")]
    public void AFastForwardBoundBeyondItsTicksOrMalformedIsRefusedNamingIt(string line, string value)
    {
        Problem(line).Should().Contain($"'{value}'");
    }

    static ExpectThingStep ThingStep(string target)
    {
        var script = Parse($"name f 18 6 flag\nexpect f.x@{target} = 18");
        script.Problems.Should().BeEmpty();

        return (ExpectThingStep)script.Steps[1];
    }

    [TestMethod]
    [DataRow("1:20.00", 1000L)]
    [DataRow("01:20", 1000L)]
    [DataRow("1:20.40", 1005L)]
    [DataRow("0:00.08", 1L)]
    [DataRow("1000", 1000L)]
    public void AnAtTargetOfGameTimeNamesTheTickItFallsOn(string target, long tick)
    {
        var step = ThingStep(target);

        step.Tick.Should().Be(tick);
        step.At.Should().Be(target, because: "a failing step quotes the target as written");
        (step.Alias, step.Field).Should().Be(("f", "x"), because: "the alias and field split at the first dot");
    }

    [TestMethod]
    public void AnAtTargetBetweenTwoTicksNamesTheGameTimesOfBoth()
    {
        var script = Parse("name f 18 6 flag\nexpect f.x@0:00.10 = 18");

        string.Join("\n", script.Problems)
            .Should()
            .Be("play/t.play line 2: '0:00.10' falls between two ticks: 0:00.08 (tick 1) and 0:00.16 (tick 2)");
    }

    [TestMethod]
    [DataRow("1:60")]
    [DataRow("60:00")]
    [DataRow("1:5")]
    [DataRow("1:00.")]
    [DataRow("1:00.123")]
    [DataRow("-1:00")]
    [DataRow("25620477880152:09:18.01")]
    [DataRow("945228797002606842953818353977134:00:00")]
    public void AMalformedOrTooLateAtTargetIsRefusedNamingIt(string target)
    {
        var script = Parse($"name f 18 6 flag\nexpect f.x@{target} = 18");

        string.Join("\n", script.Problems).Should().StartWith($"play/t.play line 2: '{target}' is no game time");
    }

    [TestMethod]
    public void ATickAtTargetPastTheLastTickIsRefusedNamingItAndTheLastTick()
    {
        var script = Parse("name f 18 6 flag\nexpect f.x@1152921504606846976 = 18");

        string.Join("\n", script.Problems)
            .Should()
            .Be("play/t.play line 2: '1152921504606846976' is past the last tick a game counts, 1152921504606846975");
    }

    // The castle at 15,5 and a flag at 18,6, placed at tick 1.
    static Game Castle()
    {
        var game = HistoryWorld.NewGame();
        foreach (var (kind, x, y) in new[] { (CommandKind.PlaceCastle, 15, 5), (CommandKind.PlaceFlag, 18, 6) })
        {
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = kind,
                    X = x,
                    Y = y,
                }
            );
            game.Tick();
        }

        return game;
    }

    static PlayState StateOf(Game game) =>
        new()
        {
            CameraX = 0,
            CameraY = 0,
            Zoom = 1f,
            Seed = "1",
            Size = 1,
            Ticks = game.TickCount,
            Logs = 0,
            FlagGoods = new Dictionary<(int X, int Y), int>(),
            Things = Thing.Of(game, null),
            Game = game,
        };

    static string RunProblem(string text, Game game)
    {
        var output = Path.Combine(Path.GetTempPath(), "open-settlers-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var run = new PlayRun(Parse(text), () => StateOf(game), output, _ => null);
            run.Advance(1.0 / 30);
            run.Finished.Should().BeTrue();

            return string.Join("\n", run.Problems);
        }
        finally
        {
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }
        }
    }

    [TestMethod]
    public void AnAtTargetOfGameTimeChecksTheThingAtItsTick()
    {
        var game = Castle();
        var first = game.History.EventsOf(game.History.FlagId(1))[0].Tick;

        RunProblem($"name f 18 6 flag\nexpect f.x@{GameTime.Of(first)} = 18", game).Should().Be("");
        RunProblem($"name f 18 6 flag\nexpect f.x@{GameTime.Of(first)} = 19", game).Should().Contain("failed");
    }

    [TestMethod]
    public void AFailingAtTargetOfGameTimeQuotesItAsWritten()
    {
        var problem = RunProblem("name f 18 6 flag\nexpect f.x@01:20 = 18", Castle());

        problem.Should().Contain("expect f.x@01:20 = 18 failed: 1:20.00 (tick 1000) has not run");
    }

    [TestMethod]
    [DataRow("expect time >= 1:20.00")]
    [DataRow("expect time < 0:00.10")]
    [DataRow("expect time = 1000")]
    [DataRow("fast-forward until time >= 0:08.00 max 0:30")]
    public void ATimeCheckReadsAGameTimeOrATick(string line)
    {
        Parse(line).Problems.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("expect time = 0:00.10", "'0:00.10' falls between two ticks: 0:00.08 (tick 1) and 0:00.16 (tick 2)")]
    [DataRow("expect time >= 1:60", "'1:60' is no game time")]
    [DataRow("expect time >= now", "'now' is no game time")]
    [DataRow(
        "expect time >= 945228797002606842953818353977134:00:00",
        "'945228797002606842953818353977134:00:00' is no game time"
    )]
    [DataRow("expect ticks >= 1:20.00", "'1:20.00' is not a number")]
    public void ATimeCheckOffTheTicksOrMalformedIsRefusedNamingTheValue(string line, string reason)
    {
        Problem(line).Should().Contain(reason);
    }

    static PlayState At(long? ticks) =>
        new()
        {
            CameraX = 0,
            CameraY = 0,
            Zoom = 1f,
            Seed = "1",
            Size = 1,
            Ticks = ticks,
            Logs = ticks is null ? null : 0,
            Planks = ticks is null ? null : 0,
            Stones = ticks is null ? null : 0,
            Food = ticks is null ? null : [0, 0, 0, 0, 0, 0],
            Knights = ticks is null ? null : 0,
            Swords = ticks is null ? null : 0,
            Shields = ticks is null ? null : 0,
        };

    static string? Check(string line, long? ticks) => ((ExpectStep)Parse(line).Steps.Single()).Check(At(ticks));

    [TestMethod]
    [DataRow("expect time >= 1:20.00", 1000L, true)]
    [DataRow("expect time >= 1:20.00", 1001L, true)]
    [DataRow("expect time >= 1:20.00", 999L, false)]
    [DataRow("expect time <= 0:00.24", 3L, true)]
    [DataRow("expect time < 0:00.24", 3L, false)]
    [DataRow("expect time <= 0:00.20", 2L, true)]
    [DataRow("expect time <= 0:00.20", 3L, false)]
    [DataRow("expect time = 0:00.24", 3L, true)]
    [DataRow("expect time = 1000", 1000L, true)]
    [DataRow("expect time > 1000", 1000L, false)]
    public void ATimeCheckComparesTheGameTimeExactly(string line, long ticks, bool holds)
    {
        var problem = Check(line, ticks);

        (problem is null).Should().Be(holds, because: problem);
    }

    [TestMethod]
    public void AFailingTimeCheckShowsTheActualGameTime()
    {
        Check("expect time >= 1:20.00", 999).Should().Be("expect time >= 1:20.00 failed: actual 1:19.92");
    }

    [TestMethod]
    public void TheMapViewHasNoTime()
    {
        Check("expect time >= 1:20.00", null).Should().StartWith("expect time: the map view has no time");
    }

    [TestMethod]
    public void AGameViewDumpWritesTheTimeBesideTheTicksAndTheMapViewWritesNeither()
    {
        At(1000).Dump().Should().Contain("\nticks=1000\ntime=1:20.00\n");
        At(null).Dump().Should().NotContain("ticks=").And.NotContain("time=");
    }

    [TestMethod]
    public void AFastForwardUntilATimeStopsAtItsTick()
    {
        var game = Castle();
        var step = (FastForwardStep)Parse("fast-forward until time >= 0:08.00 max 0:30").Steps.Single();

        step.Run(game, _ => StateOf(game)).Should().BeNull();

        game.TickCount.Should().Be(100, because: "tick 100 is the game time 0:08.00");
    }
}
