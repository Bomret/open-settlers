using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The capture of a building whose list of knights is empty (docs/rules/military-fight.md, "The capture"), in a made-up world: the castle of
// player 0 at 10,10 on flat grass and a guard hut of player 1 at 24,20 (the layout of SecondPartyTests). A knight of player 0 stands on the
// hut's flag in state 0x34. The program's own numbers are compared in CaptureEmulatorTests; these tests hold what no recording reaches alone.
[TestClass]
public sealed class CaptureLogicTests
{
    const int HutX = 24;
    const int HutY = 20;

    static Game World(string buildings)
    {
        var read = Layout.Read(
            LayoutText.Text(
                extra: "\n" + """ "castle": {"x": 10, "y": 10}, """ + $$""" "buildings": [{{buildings}}] """
            ),
            "test.jsonc"
        );
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[MapObject.Flag.Code] = 3;
        var tables = new RuleTables(
            classes,
            MadeProgram.MadeStartStock(),
            catalog: TestCatalog.StandIn(TestCatalog.Buildings())
        );
        var game = GameFactory.Create(tables, read.Layout!.BuildMap());
        read.Layout.Apply(game).Should().BeNull();

        return game;
    }

    static string Enemy(int x, int y) => $$"""{"type": "guard-hut", "x": {{x}}, "y": {{y}}, "player": 1}""";

    // The hut of player 1 with an empty list that stays occupied (its defender out in a fight), and an attacker of player 0 on its flag.
    static (Game Game, Building Hut, int Attacker) Staged(string extra = "")
    {
        var game = World(Enemy(HutX, HutY) + extra);
        var hut = game.Buildings[1];
        foreach (var slot in hut.Knights)
        {
            game.Settlers[slot].Activity = new RawState { StateCode = 0 };
        }

        hut.Knights.Clear();
        hut.Occupied = true;
        var flag = game.Flags[hut.Flag];
        var attacker = game.StandKnight(flag.X, flag.Y, 0);
        game.Settlers[attacker].Activity = new AtEnemyFlag
        {
            Trip = new Trip
            {
                Remaining = new Vector(0, 0),
                Purpose = new Attacks(),
                Memory = 0x34,
            },
        };

        return (game, hut, attacker);
    }

    static void Run(Game game, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            game.Tick();
        }
    }

    static int Count(Game game, int player) =>
        Enumerable.Range(0, game.Map.Count).Count(index => game.Map.At(index).Owner == Owner.Player(player));

    [TestMethod]
    public void AnAttackerThatFindsTheListEmptyTakesTheBuildingAndGoesInAsItsKnight()
    {
        var (game, hut, attacker) = Staged();

        Run(game, 400);

        (hut.Player, hut.IsDemolishing, hut.Knights.Contains(attacker))
            .Should()
            .Be((0, false, true), because: "the building changed hands and stands, and the attacker went in");
    }

    [TestMethod]
    public void TheCaptureIsAnEventOfTheBuildingNamingTheOldAndTheNewOwner()
    {
        var (game, hut, _) = Staged();

        Run(game, 400);

        var id = game.History.BuildingId(game.Buildings.ToList().IndexOf(hut));
        game.History.EventsOf(id).Where(e => e.Type == EventType.Captured).Select(e => e.Other).Should().Equal("1 0");
    }

    [TestMethod]
    public void TheCapturedBuildingsNodesGoToTheConquerorAndTheCountsStayExact()
    {
        var (game, hut, _) = Staged();
        var before = Count(game, 1);

        Run(game, 400);

        (game.OwnedNodes(0), game.OwnedNodes(1))
            .Should()
            .Be((Count(game, 0), Count(game, 1)), because: "the counts follow the nodes after the update");
        game.Map.At(hut.X, hut.Y).Owner.Should().Be(Owner.Player(0), because: "the building's node is the conqueror's");
        Count(game, 1).Should().BeLessThan(before, because: "the second party lost the land of its building");
    }

    [TestMethod]
    public void ABuildingWithinTwoNodesOfTheCapturedOneIsTakenDownWhoeverOwnsIt()
    {
        // ConstructionWorld's tables know the object classes of buildings, which the taking down reads: the castle of player 0 at 15,5, the hut
        // of player 0 at 17,5 that player 1's knight captures, and a second building of player 0 within two nodes of it.
        var game = ConstructionWorld.Create(handsOutGoods: true);
        game.PlaceFinishedBuilding(BuildingType.GuardHut, 17, 5).Should().BeTrue();
        var hut = game.Buildings[1];
        var near = Enumerable
            .Range(-2, 5)
            .SelectMany(dy => Enumerable.Range(-2, 5).Select(dx => (dx, dy)))
            .Where(offset => TerritoryClaim.Distance(offset.dx, offset.dy) == 2)
            .Select(offset => (X: 17 + offset.dx, Y: 5 + offset.dy))
            .First(node => game.PlaceFinishedBuilding(BuildingType.GuardHut, node.X, node.Y));
        var other = game.Buildings.Single(b => b.X == near.X && b.Y == near.Y);
        hut.Knights.Clear();
        hut.Occupied = true;
        var flag = game.Flags[hut.Flag];
        var attacker = game.StandKnight(flag.X, flag.Y, 1);
        game.Settlers[attacker].Activity = new AtEnemyFlag
        {
            Trip = new Trip
            {
                Remaining = new Vector(0, 0),
                Purpose = new Attacks(),
                Memory = 0x34,
            },
        };

        Run(game, 400);

        (hut.Player, other.IsDemolishing || other.IsFree)
            .Should()
            .Be((1, true), because: "the building changed hands and its neighbor within two nodes burns");
    }

    [TestMethod]
    public void AnAttackerFindingABurningBuildingGoesHome()
    {
        var (game, hut, attacker) = Staged();
        hut.IsDemolishing = true;
        hut.BurnLeft = 0x7ff;

        Run(game, 200);

        (hut.Player, hut.Knights.Contains(attacker), game.Settlers[attacker].Activity is AtEnemyFlag)
            .Should()
            .Be(
                (1, false, false),
                because: "a building marked for take-down is not captured and the attacker leaves the flag"
            );
    }

    [TestMethod]
    public void AnAttackerFindingAFullBuildingOfItsOwnPlayerGoesHome()
    {
        var (game, hut, attacker) = Staged();
        hut.Player = 0;
        hut.KnightsComing = 3;

        Run(game, 200);

        (hut.Knights.Contains(attacker), game.Settlers[attacker].Activity is AtEnemyFlag)
            .Should()
            .Be((false, false), because: "the building holds its room and the attacker goes home");
    }

    [TestMethod]
    public void ACastleTakenFromAnotherPlayerRaisesTheConquerorsMoraleAdjustment()
    {
        var blocks = new PlayerBlocks(new Dictionary<MilitarySetting, int>());
        var plain = new PlayerBlocks(new Dictionary<MilitarySetting, int>());

        blocks.CastleConquered(1);
        blocks.StepMorale(1000);
        plain.StepMorale(1000);

        (blocks.Adjustment[1], blocks.Morale[1].Value > plain.Morale[1].Value)
            .Should()
            .Be(((short)1, true), because: "the adjustment adds to the morale the step writes");
    }
}
