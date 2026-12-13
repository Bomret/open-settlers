using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Import.ContentSet;
using OpenSettlers.Launch;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The computer opponent on the repository's basic content set (ADR 0024, INV-0014): the opponent selects the building types and goods it counts by
// their stable names, so it plays on a catalog that states no original code. The world is slice 11's layout, written inline (flat grass, trees
// and stone heaps round player 1's castle, player 0's castle and guard hut as the targets), and nobody gives player 1 a command. The run's
// bound is the one that layout's run on the History Edition takes.
[TestClass]
public sealed class ComputerOpponentBasicSetTests
{
    const int Bound = 16000;

    // The nodes player 0's guard hut stands on, which player 1 attacks.
    const int HutX = 12;
    const int HutY = 14;

    static string Rows(char value) => string.Join(",", Enumerable.Repeat($"\"{new string(value, 32)}\"", 32));

    static string LayoutJson() =>
        $$$"""
            {
              "size": 1,
              "seed": "1234567812345678",
              "height": [{{{Rows('1')}}}],
              "terrain": [{{{Rows('g')}}}],
              "objects": [
                {"x": 26, "y": 9, "code": 8}, {"x": 28, "y": 10, "code": 8}, {"x": 27, "y": 12, "code": 8},
                {"x": 29, "y": 13, "code": 8}, {"x": 28, "y": 16, "code": 8}, {"x": 26, "y": 18, "code": 8},
                {"x": 28, "y": 19, "code": 8}, {"x": 25, "y": 20, "code": 8}, {"x": 20, "y": 19, "code": 8},
                {"x": 22, "y": 21, "code": 8}, {"x": 18, "y": 18, "code": 72}, {"x": 16, "y": 20, "code": 77},
                {"x": 19, "y": 21, "code": 79}, {"x": 24, "y": 22, "code": 72}
              ],
              "castle": [
                {"x": 10, "y": 10},
                {"x": 22, "y": 14, "player": 1, "computer": {"character": 3, "intelligence": 40}}
              ],
              "buildings": [
                {"type": "guard-hut", "x": 12, "y": 14, "knights": {"knight-level-0": 1}}
              ]
            }
            """;

    static Game Started()
    {
        var tables = new OpenSettlersRuleTables(LaunchInstall.BasicFolder(PythonTool.RepoRoot())).Read();
        var read = Layout.Read(LayoutJson(), "computer-opponent-basic");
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

    static bool IsMilitary(Building building) =>
        building.Type.Name is "guard-hut" or "watchtower" or "large-castle" && !building.Constructing;

    // The play of one run: the castle's territory, then what the player built, occupied, and attacked by the bound.
    sealed record Played
    {
        public required Game Game { get; init; }

        public required int CastleOnly { get; init; }
    }

    static Played Run()
    {
        var game = Started();
        var castleOnly = game.OwnedNodes(1);
        for (var tick = 0; tick < Bound; tick++)
        {
            game.Tick();
        }

        return new Played { Game = game, CastleOnly = castleOnly };
    }

    static string Describe(Game game) =>
        string.Join(
            ", ",
            game.Buildings.Where(b => b.Player == 1 && !b.IsFree)
                .Select(b => $"{b.Type.Name}{(b.Constructing ? "*" : "")}{(b.Occupied ? "+" : "")}")
        );

    [TestMethod]
    public void TheComputerPlayerBuildsItsEconomyOnTheBasicSet()
    {
        var game = Run().Game;

        game.Buildings.Count(b => b.Player == 1 && !b.IsFree && !b.Constructing && b.Type.Name != "castle")
            .Should()
            .BeGreaterThan(3, because: $"player 1 finished buildings, it holds: {Describe(game)}");
    }

    [TestMethod]
    public void TheComputerPlayerOccupiesAMilitaryBuildingAndGrowsItsTerritoryOnTheBasicSet()
    {
        var played = Run();

        played
            .Game.Buildings.Count(b => b.Player == 1 && IsMilitary(b) && b.Occupied)
            .Should()
            .BePositive(because: $"a military building of player 1 is occupied, it holds: {Describe(played.Game)}");
        played
            .Game.OwnedNodes(1)
            .Should()
            .BeGreaterThan(played.CastleOnly, because: "the territory grew beyond the castle's");
    }

    [TestMethod]
    public void TheComputerPlayerAttacksPlayer0OnTheBasicSet()
    {
        var game = Run().Game;

        game.History.Events.All.Count(e => e.Type == EventType.AttackLaunched)
            .Should()
            .BePositive(because: $"player 1 attacked player 0, it holds: {Describe(game)}");
        var hut = game.Buildings.Single(b => b.X == HutX && b.Y == HutY);
        (hut.Player == 1 || hut.UnderAttack)
            .Should()
            .BeTrue(because: "the attack went at the hut: whether its one knight falls is a draw of the fight");
    }

    [TestMethod]
    public void TwoRunsOnTheBasicSetGiveOneDigest()
    {
        Run().Game.Digest().Should().Be(Run().Game.Digest());
    }
}
