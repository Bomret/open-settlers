using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Import.ContentSet;
using OpenSettlers.Launch;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// layouts/computer-opponent.jsonc as the game view starts it: player 1 is a computer player and nobody gives it a command. The run's bound and
// the digest at it are pinned for the History Edition's tables, the set the layout is made for (play/computer-opponent.play checks the same
// moments in the game view). Two runs from the seed and the layout alone give one digest (INV-0002), the computer player's decisions included.
[TestClass]
public sealed class ComputerOpponentLayoutTests
{
    // The ticks of the run: the capture of player 0's hut at 14809 is the last thing the play script waits for, and the bound leaves 1100 ticks beyond it.
    const int Bound = 16000;

    // The game view's digest at the tick Bound, as play/computer-opponent.play dumps it.
    const ulong HistoryEditionDigest = 0x4b5ec0c2ec7b3e0aUL;

    // The nodes player 0's castle and guard hut stand on, which the computer player attacks.
    const int HutX = 12;
    const int HutY = 14;

    static Game Started(RuleTables tables)
    {
        var read = Layout.ReadFile(Path.Combine(PythonTool.RepoRoot(), "layouts", "computer-opponent.jsonc"));
        read.Layout.Should().NotBeNull(because: string.Join("; ", read.Problems));
        LayoutLoad
            .Start(
                read.Layout,
                tables,
                read.Layout.BuildMap(),
                StartStock.LevelOf(read.Layout.Seed),
                StartStock.SettlerRateOf(read.Layout.Seed),
                out var game,
                out var message
            )
            .Should()
            .Be(0, because: message);

        return game!;
    }

    static Game Played(RuleTables tables)
    {
        var game = Started(tables);
        for (var tick = 0; tick < Bound; tick++)
        {
            game.Tick();
        }

        return game;
    }

    static RuleTables Basic() => new OpenSettlersRuleTables(LaunchInstall.BasicFolder(PythonTool.RepoRoot())).Read();

    static RuleTables HistoryEdition() => new HistoryEditionRuleTables(TestProgram.OpenInstall()).Read();

    static bool IsMilitary(Building building) =>
        building.Type.Name is "guard-hut" or "watchtower" or "large-castle" && !building.Constructing;

    [TestMethod]
    public void TheLayoutMakesPlayer1AComputerPlayerAndPlayer0APerson()
    {
        var game = Started(Basic());

        game.Players.IsComputer(1).Should().BeTrue();
        game.Players.IsComputer(0).Should().BeFalse();
        game.Buildings.Count(b => b.Player == 0 && b.Type.Name == "guard-hut").Should().Be(1);
    }

    [TestMethod]
    public void TwoRunsOnTheBasicSetGiveOneDigest()
    {
        Played(Basic()).Digest().Should().Be(Played(Basic()).Digest());
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TwoRunsOnTheHistoryEditionSetGiveOneDigest()
    {
        var tables = HistoryEdition();

        Played(tables).Digest().Should().Be(Played(tables).Digest());
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void ThePlayerBuildsGrowsItsTerritoryAndAttacksPlayer0WithinTheBound()
    {
        var tables = HistoryEdition();
        var game = Started(tables);
        var castleOnly = game.OwnedNodes(1);
        for (var tick = 0; tick < Bound; tick++)
        {
            game.Tick();
        }

        var own = game.Buildings.Where(b => b.Player == 1 && !b.IsFree && b.Type.Name != "castle").ToList();
        own.Count(b => !b.Constructing).Should().BePositive(because: "player 1 finished a building");
        own.Count(IsMilitary).Should().BePositive(because: "player 1 finished a military building");
        game.Buildings.Count(b => b.Player == 1 && IsMilitary(b) && b.Occupied)
            .Should()
            .BePositive(because: "a military building of player 1 is occupied");
        game.OwnedNodes(1).Should().BeGreaterThan(castleOnly, because: "the territory grew beyond the castle's");
        game.History.Events.All.Count(e => e.Type == EventType.AttackLaunched)
            .Should()
            .BePositive(because: "player 1 attacked player 0");
        game.Buildings.Single(b => b.X == HutX && b.Y == HutY)
            .Player.Should()
            .Be(1, because: "the attack on player 0's hut captured it");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheDigestAtTheBoundOnTheHistoryEditionSetIsPinned()
    {
        Played(HistoryEdition()).Digest().Should().Be(HistoryEditionDigest);
    }
}
