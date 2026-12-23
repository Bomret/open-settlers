using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Import.ContentSet;
using OpenSettlers.Launch;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// layouts/computer-opponent.jsonc as the game view starts it: player 1 is a computer player and nobody gives it a command. The run's bound and
// the digest at it are pinned for each content set: the History Edition's tables (play/computer-opponent.play checks the same moments in the game view)
// and the basic set's (play/basic-computer-opponent.play, and ADR 0024, INV-0014: the opponent selects the building types and goods it counts by their
// stable names, so it plays on a catalog that states no original code). Two runs from the seed and the layout alone give one digest (INV-0002), the
// computer player's decisions included.
[TestClass]
public sealed class ComputerOpponentLayoutTests
{
    // The ticks of the run: the capture of player 0's hut at 14809 is the last thing the play script waits for, and the bound leaves 1191 ticks beyond it.
    const int Bound = 16000;

    // The game view's digest at the tick Bound, as play/computer-opponent.play dumps it. Re-pinned when the digest began to mix each player's emergency program and a computer player's weight counter, and the threshold decay began to refill the build threshold, and when the attack on player 0's castle at 12390 began to call out its defenders. Re-pinned when a waiting settler's storage became the slot of its storage item: player 1's castle takes the slot 1.
    const ulong HistoryEditionDigest = 0x820dbe2c53d2c7aeUL;

    // The basic set's run ends at the tick play/basic-computer-opponent.play ends at: the fourth guard hut is placed at 22,3 by then, and the attacks on the
    // hut are launched at 11206 and 17718. The hut holds one knight and stays player 0's.
    const int BasicBound = 19000;

    // The game view's digest at the tick BasicBound, as play/basic-computer-opponent.play dumps it. Re-pinned when the basic set's building and castle
    // weights became the project's own invented values: the weight counter the digest mixes and the threshold decay it feeds changed. Re-pinned when a waiting
    // settler's storage became the slot of its storage item: player 1's castle takes the slot 1. Re-pinned when the basic set gained a storehouse: the computer's survey scores the goal of the type, as it does on the History Edition's catalog, so its draws move.
    const ulong BasicDigest = 0x26a1a300e3391cf2UL;

    // The run's end for the storehouse: the computer player places one at 26450 (the build task's goal 10), it is finished at 29639, and its keeper is inside at 29753.
    const int StorehouseBound = 30000;

    // The nodes player 0's castle and guard hut stand on, which the computer player attacks.
    const int HutX = 12;
    const int HutY = 14;

    static Game Started(RuleTables tables, bool emptyCastle = false)
    {
        var path = Path.Combine(PythonTool.RepoRoot(), "layouts", "computer-opponent.jsonc");
        // The castle of player 0 recruits its defenders from the swords and shields of its stock: a stock without them and the one knight the
        // guard hut takes leave it with no defender. The hut's knight is what keeps player 0's strength above 0, which the attack task needs.
        var read = emptyCastle
            ? Layout.Read(
                File.ReadAllText(path)
                    .Replace(
                        "{\"x\": 10, \"y\": 10},",
                        "{\"x\": 10, \"y\": 10, \"stock\": {\"plank\": 4, \"stone\": 4}, \"settlers\": {\"carrier\": 2, \"knight-level-0\": 1}},",
                        System.StringComparison.Ordinal
                    ),
                path
            )
            : Layout.ReadFile(path);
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

    static Game Played(RuleTables tables, int bound = Bound)
    {
        var game = Started(tables);
        for (var tick = 0; tick < bound; tick++)
        {
            game.Tick();
        }

        return game;
    }

    static RuleTables Basic() => new OpenSettlersRuleTables(PythonTool.InRepo("content", "basic")).Read();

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
    public void TwoRunsOnTheBasicSetGiveTheDigestPinnedAtTheBound()
    {
        Played(Basic(), BasicBound).Digest().Should().Be(BasicDigest);
        Played(Basic(), BasicBound).Digest().Should().Be(BasicDigest);
    }

    [TestMethod]
    public void TheComputerPlayerBuildsGrowsItsTerritoryAndAttacksPlayer0OnTheBasicSet()
    {
        var game = Started(Basic());
        var castleOnly = game.OwnedNodes(1);
        for (var tick = 0; tick < BasicBound; tick++)
        {
            game.Tick();
        }

        var held = string.Join(
            ", ",
            game.Buildings.Where(b => b.Player == 1 && !b.IsFree)
                .Select(b => $"{b.Type.Name}{(b.Constructing ? "*" : "")}{(b.Occupied ? "+" : "")}")
        );
        game.Buildings.Count(b => b.Player == 1 && !b.IsFree && !b.Constructing && b.Type.Name != "castle")
            .Should()
            .BeGreaterThan(3, because: $"player 1 finished buildings, it holds: {held}");
        game.Buildings.Count(b => b.Player == 1 && IsMilitary(b) && b.Occupied)
            .Should()
            .BePositive(because: $"a military building of player 1 is occupied, it holds: {held}");
        game.OwnedNodes(1).Should().BeGreaterThan(castleOnly, because: "the territory grew beyond the castle's");
        var hut = game.Buildings.Single(b => b.X == HutX && b.Y == HutY);
        game.History.EventsOf(game.History.BuildingId(game.Buildings.ToList().IndexOf(hut)))
            .Select(e => e.Type)
            .Should()
            .Contain(
                EventType.AttackLaunched,
                because: "player 1 attacked the hut: whether its one knight falls is a draw of the fight"
            );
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

    // The tick by which the computer player's attacks have captured player 0's castle and it burned: the first launch is at 6000 to 8000, the castle is
    // player 1's by 12000 and gone by 20000.
    const int CastleBound = 20000;

    // The basic set's castle states an attack of its own (content/basic/rules/buildings.jsonc), so a castle of that set is a target too. This test runs
    // the History Edition's catalog; play/basic-storehouse-game.play takes a castle of the basic set.
    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheComputerPlayerAttacksAPersonsCastleWithNoDefenderAndCapturesIt()
    {
        var digests = new System.Collections.Generic.List<ulong>();
        for (var run = 0; run < 2; run++)
        {
            var game = Started(HistoryEdition(), emptyCastle: true);
            var castle = game.Buildings.Single(b => b.X == 10 && b.Y == 10);
            castle.Knights.Should().BeEmpty(because: "the castle holds no defender");
            var slot = game.Buildings.ToList().IndexOf(castle);
            var id = game.History.BuildingId(slot);
            var launched = false;
            for (var tick = 0; tick < CastleBound; tick++)
            {
                if (!launched)
                {
                    castle.Knights.Should().BeEmpty(because: "no defender is posted before the attack launches");
                    castle.Occupied.Should().BeFalse(because: "the castle stays unoccupied until the attack launches");
                }

                game.Tick();
                launched = game.History.EventsOf(id).Any(e => e.Type == EventType.AttackLaunched);
            }

            game.History.EventsOf(id)
                .Select(e => e.Type)
                .Should()
                .Contain(EventType.AttackLaunched, because: "player 1 attacked the castle");
            game.Buildings.Any(b => !b.IsFree && b.Type == BuildingType.Castle && b.Player == 0)
                .Should()
                .BeFalse(because: "the castle was captured and burned to its end");
            game.Players.MoraleAdjustment[1].Should().Be(1, because: "the conqueror's adjustment rose by the capture");
            digests.Add(game.Digest());
        }

        digests[1].Should().Be(digests[0], because: "two runs give one digest (INV-0002)");
    }

    [TestMethod]
    public void TheComputerPlayerPlacesAndBuildsAStorehouseOnTheBasicSet()
    {
        var game = Started(Basic());
        for (var tick = 0; tick < StorehouseBound; tick++)
        {
            game.Tick();
        }

        var storehouse = game.Buildings.Single(b => b.Player == 1 && !b.IsFree && b.Type == BuildingType.Storehouse);
        storehouse.Constructing.Should().BeFalse(because: "the computer player's storehouse is finished");
        storehouse.WorkerInside.Should().BeTrue(because: "its keeper stands inside");
        var item = game.Storages.OfBuilding(game.Buildings.ToList().IndexOf(storehouse));
        item.Should().NotBeNull(because: "the finished storehouse holds a storage item");
        item!.Player.Should().Be(1);
        game.Flags[item.FlagSlot]
            .IsStorage.Should()
            .BeTrue(because: "its flag marks it as a storage the searches reach");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TwoRunsOnTheHistoryEditionSetGiveTheDigestPinnedAtTheBound()
    {
        var tables = HistoryEdition();

        Played(tables).Digest().Should().Be(HistoryEditionDigest);
        Played(tables).Digest().Should().Be(HistoryEditionDigest);
    }
}
