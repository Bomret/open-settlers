using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Import.ContentSet;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

// layouts/two-players.jsonc under the basic content set, as the game view starts it: two players with the same economy entries on
// mirrored ground. Each castle holds no goods, so every plank it holds comes from its own sawmill, from logs its own woodcutter cut.
[TestClass]
public sealed class TwoPlayerLayoutTests
{
    // The ticks both players need: the first plank of the slower one comes at tick 2912 (the players share one random generator, so
    // the two differ), and the bound leaves twice that.
    const int Bound = 6000;

    static Game Started()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "OpenSettlers.csproj")))
        {
            folder = folder.Parent;
        }

        var root =
            folder?.FullName
            ?? throw new InvalidOperationException("OpenSettlers.csproj not found above the test output");
        var read = Layout.ReadFile(Path.Combine(root, "layouts", "two-players.jsonc"));
        read.Layout.Should().NotBeNull(because: string.Join("; ", read.Problems));
        var tables = new OpenSettlersRuleTables(Path.Combine(root, "content", "basic")).Read();
        LayoutLoad
            .Start(
                read.Layout,
                tables,
                read.Layout.BuildMap(),
                StartStock.LevelOf(read.Layout.Seed),
                StartStock.SettlerRateOf(read.Layout.Seed),
                [],
                out var game,
                out var message
            )
            .Should()
            .Be(0, because: message);

        return game!;
    }

    static bool Works(Game game, int player) =>
        game
            .Buildings.Where(b => b.Player == player && b.Type.Name is "woodcutter-hut" or "sawmill")
            .All(b => b.WorkerInside);

    [TestMethod]
    public void EachPlayerHasItsOwnWoodcutterAndSawmill()
    {
        var game = Started();

        for (var player = 0; player < 2; player++)
        {
            game.Buildings.Where(b => b.Player == player && b.Type.Name == "woodcutter-hut").Should().HaveCount(1);
            game.Buildings.Where(b => b.Player == player && b.Type.Name == "sawmill").Should().HaveCount(1);
            game.Players.HasCastle(player).Should().BeTrue(because: $"player {player} has a castle");
        }
    }

    [TestMethod]
    public void EachPlayerStaffsItsBuildingsAndTurnsItsOwnLogsIntoPlanksWithinTheBound()
    {
        var game = Started();
        game.StorageOf(0).Planks.Should().Be(0);
        game.StorageOf(1).Planks.Should().Be(0);

        for (var tick = 0; tick < Bound; tick++)
        {
            game.Tick();
        }

        for (var player = 0; player < 2; player++)
        {
            Works(game, player)
                .Should()
                .BeTrue(because: $"player {player}'s woodcutter and sawmill have their workers");
            game.StorageOf(player).Planks.Should().BePositive(because: $"player {player}'s sawmill sawed its logs");
        }

        // Re-pinned when the digest began to mix each player's emergency program (docs/rules/emergency-program.md); the checks above held unchanged. Re-pinned
        // when a waiting settler's storage became the slot of its storage item: player 1's castle takes the slot 1. Re-pinned when
        // the basic set's boat builder and boatman became ported jobs: the digest mixes no 0 for their empty waiting lists (GameDigest.MixWaiting).
        game.Digest().Should().Be(7227085051062372884UL, because: "the layout and the basic set give one game");
    }
}
