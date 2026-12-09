using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The readouts and the event history name the attack: the enemy building shows the knights the window offers against it and, once knights
// are sent, that it is under attack; an attacker shows its purpose; the history holds the launch, each knight that left, and the arrival.
// The world is the castle at 10,10, an own watchtower of three knights at 14,10, and the second party's guard hut at 24,12.
[TestClass]
public sealed class AttackReadoutTests
{
    static Game World(string hutKnights = "")
    {
        var read = Layout.Read(
            LayoutText.Text(
                extra: """
                "castle": {"x": 10, "y": 10},
                "buildings": [
                  {"type": "watchtower", "x": 14, "y": 10, "knights": {"knight-level-0": 3}},
                  {"type": "guard-hut", "x": 24, "y": 12, "player": 1HUT}
                ]
                """.Replace("HUT", hutKnights)
            ),
            "test.jsonc"
        );
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        var tables = MadeProgram.MadeTables(catalog: TestCatalog.StandIn(TestCatalog.Buildings()));
        var game = GameFactory.Create(tables, read.Layout!.BuildMap(), setup: read.Layout.Setup);
        read.Layout.Apply(game).Should().BeNull();
        game.Players.Military[0].TrySet(MilitarySetting.Occupation(3), 4).Should().BeTrue();
        game.Players.Military[0].TrySet(MilitarySetting.Kept(3), 0).Should().BeTrue();

        return game;
    }

    static Thing At(Game game, string kind, int x, int y) =>
        Thing.Of(game, null).Single(thing => thing.Kind == kind && thing.X == x && thing.Y == y);

    static void Launch(Game game, int count)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.Attack,
                X = 24,
                Y = 12,
                Value = count,
            }
        );
        game.ApplyCommands();
    }

    [TestMethod]
    public void TheEnemyBuildingShowsTheKnightsTheWindowOffersAgainstIt()
    {
        var game = World();

        At(game, Thing.BuildingKind, 24, 12).Values.Should().Contain(("attackable", "2"));
    }

    [TestMethod]
    public void AnOwnBuildingShowsNoOffer()
    {
        var game = World();

        At(game, Thing.BuildingKind, 14, 10).Values.Should().NotContain(value => value.Item1 == "attackable");
    }

    [TestMethod]
    public void TheTargetShowsItIsUnderAttackOnceKnightsAreSentAndAnAttackerShowsItsPurpose()
    {
        var game = World();
        At(game, Thing.BuildingKind, 24, 12).Values.Should().NotContain(value => value.Item1 == "under-attack");

        Launch(game, 1);

        At(game, Thing.BuildingKind, 24, 12).Values.Should().Contain(("under-attack", "true"));
        var attacker = Thing
            .Of(game, null)
            .Single(thing => thing.Kind == Thing.SettlerKind && thing.Values.Contains(("attack", "leaving")));
        attacker.Values.Should().Contain(("state", "0x41"));
    }

    [TestMethod]
    public void AKnightInAFightShowsItsFightStateAndItsOpponentAndTheHistoryNamesTheFightAndItsWinner()
    {
        var game = World(", \"knights\": {\"knight-level-0\": 1}");
        Launch(game, 1);

        Thing? fighter = null;
        // The attacker waits at the flag for its timer (18752 clock units at its arrival), one turn in 33 passes.
        for (var pass = 0; pass < 200_000 && fighter is null; pass++)
        {
            game.Tick();
            fighter = Thing
                .Of(game, null)
                .Where(thing => thing.Kind == Thing.SettlerKind && thing.Values.Contains(("attack", "fighting")))
                .FirstOrDefault(thing => thing.Values.Any(value => value.Item1 == "opponent"));
        }

        fighter.Should().NotBeNull();
        fighter!.Values.Should().Contain(value => value.Item1 == "state");
        for (var pass = 0; pass < 20_000 && !game.History.Events.All.Any(e => e.Type == EventType.FightWon); pass++)
        {
            game.Tick();
        }

        game.History.Events.All.Should().Contain(e => e.Type == EventType.FightStarted);
        game.History.Events.All.Should().Contain(e => e.Type == EventType.FightWon);
    }

    [TestMethod]
    public void TheHistoryNamesTheLaunchAndTheKnightThatLeft()
    {
        var game = World();

        Launch(game, 1);

        var target = game.Buildings.Single(building => building.Player == 1);
        var id = game.History.BuildingId(game.Buildings.ToList().IndexOf(target));
        game.History.EventsOf(id).Select(e => e.Type).Should().Contain(EventType.AttackLaunched);
        game.History.Events.All.Count(e => e.Type == EventType.KnightSentToAttack)
            .Should()
            .Be(2, because: "the knight's and the building's");
    }
}
