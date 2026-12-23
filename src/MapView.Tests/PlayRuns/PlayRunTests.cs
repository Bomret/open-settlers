using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.PlayRuns;

[TestClass]
public sealed class PlayRunTests
{
    const double Frame = 1.0 / 30;

    readonly string _out = Path.Combine(Path.GetTempPath(), "play-run-tests-" + Guid.NewGuid().ToString("N"), "stem");
    readonly List<PlayStep> _sent = [];
    PlayState _state = new()
    {
        CameraX = 5,
        CameraY = 6,
        Zoom = 1f,
        Seed = "1",
        Size = 1,
    };

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(Path.GetDirectoryName(_out)))
        {
            Directory.Delete(Path.GetDirectoryName(_out)!, true);
        }
    }

    PlayRun Run(string script, Func<PlayStep, string?>? input = null) =>
        new(
            PlayScript.Parse(script, "play/t.play"),
            () => _state,
            _out,
            input
                ?? (
                    step =>
                    {
                        _sent.Add(step);
                        return null;
                    }
                )
        );

    static void Frames(PlayRun run, int count)
    {
        for (var i = 0; i < count; i++)
        {
            run.Advance(Frame);
        }
    }

    [TestMethod]
    public void AnEmptyScriptFinishesOnTheFirstFrame()
    {
        var run = Run("# nothing");

        run.Advance(Frame);

        run.Finished.Should().BeTrue();
        run.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void AWaitHoldsTheNextStepBackForItsSimulatedTime()
    {
        var run = Run("wait 1\npress A");

        Frames(run, 29);
        _sent.Should().BeEmpty();
        Frames(run, 2);

        _sent.Should().HaveCount(1);
    }

    [TestMethod]
    public void StepsOfOneFrameRunInFileOrder()
    {
        var run = Run("press A\npress B\nscroll up");

        run.Advance(Frame);

        _sent.ConvertAll(s => s.Line).Should().Equal([1, 2, 3]);
    }

    [TestMethod]
    public void AHoldKeepsTheKeyDownForItsTimeThenReleasesIt()
    {
        var run = Run("hold Right 1\npress B");

        run.Advance(Frame);
        _sent[0].Should().BeAssignableTo<HoldStep>();
        Frames(run, 28);
        _sent.Should().HaveCount(1);
        Frames(run, 2);

        _sent[1].Should().BeAssignableTo<ReleaseStep>();
        _sent[2].Should().BeAssignableTo<PressStep>();
    }

    [TestMethod]
    public void AdvancingAFinishedRunSendsNothingAndStaysFinished()
    {
        // The run ended on a failed expect with `press A` still pending: only the Finished guard keeps it from running.
        var run = Run("expect camera-x > 10\npress A");
        Frames(run, 2);
        run.Finished.Should().BeTrue();
        run.Problems.Should().HaveCount(1);

        Frames(run, 100);

        _sent.Should().BeEmpty();
        run.Finished.Should().BeTrue();
        run.Problems.Should().HaveCount(1);
    }

    // A hold at the end of the script: the run releases the key when its time has passed, and only then finishes.
    [TestMethod]
    public void AHoldThatEndsTheScriptReleasesItsKeyBeforeTheRunFinishes()
    {
        var run = Run("hold Right 1");

        Frames(run, 29);
        run.Finished.Should().BeFalse();
        Frames(run, 3);

        run.Finished.Should().BeTrue();
        _sent.Should().HaveCount(2);
        _sent[1].Should().BeAssignableTo<ReleaseStep>();
        run.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void TheRunFinishesAfterTheLastWaitHasPassed()
    {
        var run = Run("press A\nwait 0.5");

        Frames(run, 10);
        run.Finished.Should().BeFalse();
        Frames(run, 10);

        run.Finished.Should().BeTrue();
        run.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void ADumpWritesTheStateToItsFileInTheOutputFolder()
    {
        var run = Run("dump here");

        run.Advance(Frame);

        File.ReadAllText(Path.Combine(_out, "here.txt")).Should().Be(_state.Dump());
    }

    [TestMethod]
    public void AListWritesTheThingsOfTheStateToItsFileInTheOutputFolder()
    {
        _state = _state with
        {
            Things =
            [
                new Thing
                {
                    Kind = "object",
                    X = 3,
                    Y = 1,
                    Values = [("code", "0x0a")],
                    Name = "tree",
                },
            ],
        };
        var run = Run("list here");

        run.Advance(Frame);

        File.ReadAllText(Path.Combine(_out, "here.things.txt")).Should().Be("object 3,1 code=0x0a tree\n");
    }

    [TestMethod]
    public void AListOfNoThingsWritesAnEmptyFile()
    {
        var run = Run("list here");

        run.Advance(Frame);

        run.Problems.Should().BeEmpty();
        File.ReadAllText(Path.Combine(_out, "here.things.txt")).Should().Be("");
    }

    [TestMethod]
    public void AFailedExpectEndsTheRunNamingScriptLineExpectedAndActual()
    {
        var run = Run("wait 0.1\nexpect camera-x > 10\npress A");

        Frames(run, 10);

        run.Finished.Should().BeTrue();
        run.Problems.Should().HaveCount(1);
        run.Problems[0].Should().Be("play/t.play line 2: expect camera-x > 10 failed: actual 5");
        _sent.Should().BeEmpty();
    }

    [TestMethod]
    public void AHeldExpectSeesTheStateAtItsFrame()
    {
        var run = Run("expect camera-x = 5\nwait 0.1\nexpect camera-x = 9");

        run.Advance(Frame);
        _state = _state with { CameraX = 9 };
        Frames(run, 5);

        run.Finished.Should().BeTrue();
        run.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void AnInputProblemEndsTheRunNamingItsLine()
    {
        var run = Run("wait 0.1\npress A", _ => "no such key");

        Frames(run, 10);

        run.Problems[0].Should().Be("play/t.play line 2: no such key");
        run.Finished.Should().BeTrue();
    }

    [TestMethod]
    public void AnInputStepThatThrowsEndsTheRunNamingItsLine()
    {
        var run = Run("press A", _ => throw new InvalidOperationException("boom"));

        run.Advance(Frame);

        run.Problems[0].Should().StartWith("play/t.play line 1: ");
        run.Problems[0].Should().Contain("boom");
    }

    [TestMethod]
    public void AnUnwritableDumpEndsTheRunNamingItsLine()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_out)!);
        File.WriteAllText(_out, "a file where the folder should be");
        var run = Run("dump x");

        run.Advance(Frame);

        run.Problems[0].Should().StartWith("play/t.play line 1: ");
    }

    [TestMethod]
    public void AClickStepTheInputRefusesEndsTheRunNamingItsLine()
    {
        var run = Run(
            "wait 0\nclick-tile 40 3\npress A",
            step => step is ClickTileStep ? "tile 40,3 is outside the map" : null
        );

        Frames(run, 2);

        run.Finished.Should().BeTrue();
        run.Problems.Should().HaveCount(1);
        run.Problems[0].Should().Be("play/t.play line 2: tile 40,3 is outside the map");
    }

    [TestMethod]
    public void TheClickStepsGoToTheInput()
    {
        var run = Run("click-tile 1 2\nbutton Road");

        Frames(run, 1);

        _sent.Should().HaveCount(2);
        _sent[0].Should().BeAssignableTo<ClickTileStep>();
        _sent[1].Should().BeAssignableTo<ButtonStep>();
    }
}
