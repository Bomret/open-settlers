using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.PlayRuns;

// A long game lets its oldest events go (ADR 0011). A step that reads one of them says so, and never answers from what is left.
[TestClass]
public sealed class KeptHistoryTests
{
    // A game that runs past the limit of its history after the mark, and the problem of a step that reads the mark.
    static readonly Lazy<(Game Game, string Problem)> Long = new(() =>
    {
        var game = LaidGame.Laid();
        game.Tick();

        return (
            game,
            Problem(
                game,
                "mark before\nfast-forward until ticks >= 1 max 1\nexpect c.x@before = 10",
                () => PassTheLimit(game)
            )
        );
    });

    // Each setting is an event of the castle.
    static void PassTheLimit(Game game)
    {
        for (var tick = 0; tick < 110; tick++)
        {
            for (var i = 0; i < EventStore.Limit / 100; i++)
            {
                game.Enqueue(
                    new Command
                    {
                        Tick = game.TickCount,
                        Player = 0,
                        Kind = CommandKind.SetSetting,
                        X = 0,
                        Y = 0,
                        Military = MilitarySetting.Kept(3),
                        Value = 0,
                    }
                );
            }

            game.Tick();
        }
    }

    static string Problem(Game game, string steps, Action? forward = null, string? folder = null)
    {
        var run = new PlayRun(
            PlayScript.Parse($"name c 10 10 building\n{steps}", "play/t.play"),
            () =>
                new PlayState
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
                },
            folder ?? Path.GetTempPath(),
            _ =>
            {
                forward?.Invoke();

                return null;
            }
        );
        run.Advance(1.0 / 30);
        run.Finished.Should().BeTrue();

        return string.Join("\n", run.Problems);
    }

    static string Start => GameTime.Moment(Long.Value.Game.History.Events.ReachesBackTo);

    [TestMethod]
    public void AMarkFromBeforeTheKeptHistoryIsRefused()
    {
        Long.Value.Game.History.Events.ReachesBackTo.Should().BeGreaterThan(1);
        Long.Value.Problem.Should()
            .EndWith($"the mark before is from before the kept history, which starts at {Start}");
    }

    [TestMethod]
    public void AnEventThatIsNotAmongTheKeptOnesIsRefusedWithTheStartOfTheHistory() =>
        Problem(Long.Value.Game, "expect-event c place-castle")
            .Should()
            .EndWith($"(the kept history starts at {Start})");

    [TestMethod]
    public void TheFileOfAThingsEventsSaysWhereTheKeptHistoryStarts()
    {
        var folder = Directory.CreateTempSubdirectory("open-settlers-tests").FullName;
        try
        {
            Problem(Long.Value.Game, "events c castle", folder: folder).Should().Be("");

            File.ReadLines(Path.Combine(folder, "castle.events.txt"))
                .First()
                .Should()
                .Be($"the kept history starts at {Start}");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
