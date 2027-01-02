using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.PlayRuns;

// The play script's reload step: the run goes on in a game restored from the state of the one before it (ADR 0030). The named things keep their
// names, and the history from before the restore is gone.
[TestClass]
public sealed class ReloadTests
{
    const string Names = "name c 10 10 building\nname f 14 11 flag\nmark before\n";

    // The castle at 10,10 with its worker's hut, flag, carrier, and log, some ticks on.
    Game _game = Played();

    static Game Played()
    {
        var game = LaidGame.Laid();
        for (var tick = 0; tick < 20; tick++)
        {
            game.Tick();
        }

        return game;
    }

    PlayState State() =>
        new()
        {
            CameraX = 0,
            CameraY = 0,
            Zoom = 1f,
            Seed = "1",
            Size = 1,
            Ticks = _game.TickCount,
            Logs = 0,
            FlagGoods = new Dictionary<(int X, int Y), int>(),
            Things = Thing.Of(_game, null),
            Game = _game,
        };

    // Plays the script on the game as the view does: a reload step puts the restored game in its place.
    string Problems(string text)
    {
        var run = new PlayRun(
            PlayScript.Parse(text, "play/t.play"),
            State,
            Path.GetTempPath(),
            step =>
            {
                var problem = ((ReloadStep)step).Apply(_game, gameView: true, out var restored);
                _game = restored!;

                return problem;
            }
        );
        run.Advance(1.0 / 30);
        run.Finished.Should().BeTrue();

        return string.Join("\n", run.Problems);
    }

    [TestMethod]
    public void TheRunGoesOnInAGameOfTheSameStateAndTheNamedThingsKeepTheirNames()
    {
        var before = _game;
        var things = Thing.File(Thing.Of(before, null));

        Problems(
                Names
                    + "reload\nexpect c.x = 10\nexpect f.id = flag#1.1\nexpect-event f restored cause restore\n"
                    + "mark after\nexpect c.x@after = 10\nexpect c.x@20 = 10"
            )
            .Should()
            .Be("");

        _game.Should().NotBeSameAs(before);
        _game.Digest().Should().Be(before.Digest());
        Thing.File(Thing.Of(_game, null)).Should().Be(things, because: "every thing lists the same fields");
    }

    [TestMethod]
    [DataRow("expect c.x@before = 10", "expect c.x@before = 10 failed: the mark before is from before the restore at")]
    [DataRow("expect c.x@3 = 10", "expect c.x@3 = 10 failed: the tick 3 is from before the restore at")]
    public void AStepThatReadsAMarkOrATickFromBeforeTheRestoreFailsAndSaysSo(string step, string message)
    {
        Problems(Names + step).Should().Be("", because: "the step holds without a restore");

        Problems(Names + "reload\n" + step).Should().Contain(message).And.Contain("(tick 20)");
    }

    [TestMethod]
    public void TheStepNeedsTheGameViewAndAGame()
    {
        var step = new ReloadStep { Line = 1 };

        step.Apply(null, gameView: false, out _).Should().Be("reload needs the game view, use --game-view");
        step.Apply(null, gameView: true, out _).Should().Be("reload: no game is running");
        PlayScript.Parse("reload now", "play/t.play").Problems.Single().Should().Contain("no argument");
    }

    [TestMethod]
    public void TheMapOfTheRestoredGameTakesThePlaceOfTheShownOne()
    {
        var state = MapViewState.Open(MadeProgram.Made(), MapViewState.DefaultSeed, 1);
        var map = new Map(state.Map!.State());

        state.Show(map);

        state.Map.Should().BeSameAs(map);
        state
            .Apply(MapViewState.DefaultSeed, 1)
            .Should()
            .BeFalse(because: "the seed and the size stay the applied ones");
    }
}
