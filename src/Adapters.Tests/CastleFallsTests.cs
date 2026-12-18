using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// A castle falls and its owner plays on (docs/rules/military-fight.md, "The capture", and docs/rules/storehouse.md, "The take-down"). The map is flat
// grass and the tables are made up (TestCatalog). Player 0's castle stands at 10,10 and its watchtower at 14,10 holds three knights. Player 1's castle
// stands at 24,12 with no knight, so an attack that reaches its flag finds no defender; its storehouse at 28,12 (flag 29,13, joined to the castle's
// flag by a road) and its guard hut at 30,16 (one knight) hold the land the storehouse stands on once the castle's land is lost. The values of the
// original's capture are in military-capture.txt (CaptureEmulatorTests).
[TestClass]
public sealed class CastleFallsTests
{
    const int CastleX = 24;
    const int CastleY = 12;

    const string Extra = """
        "castle": [
          {"x": 10, "y": 10, "settlers": {"carrier": 2, "knight-level-0": 3}},
          {"x": 24, "y": 12, "player": 1, "stock": {"plank": 4, "stone": 4}, "settlers": {"carrier": 3, "knight-level-0": 1}}
        ],
        "flags": [{"x": 29, "y": 13, "player": 1}],
        "roads": [{"x": 25, "y": 13, "directions": [0, 0, 0, 0], "player": 1}],
        "buildings": [
          {"type": "watchtower", "x": 14, "y": 10, "knights": {"knight-level-0": 3}},
          {"type": "storehouse", "x": 28, "y": 12, "player": 1},
          {"type": "guard-hut", "x": 30, "y": 16, "player": 1, "knights": {"knight-level-0": 1}}
        ]
        """;

    static Game Built()
    {
        var read = Layout.Read(LayoutText.Text(extra: "\n" + Extra), "test.jsonc");
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        var tables = ConstructionTables.Tables(stepTime: 100, largeBuildingClass: 5, objectSizes: [0, 3, 4, 5, 6]);
        var game = GameFactory.Create(tables, read.Layout!.BuildMap(), setup: read.Layout.Setup);
        read.Layout.Apply(game).Should().BeNull();
        for (var line = 0; line < 4; line++)
        {
            game.Players.Military[0].TrySet(MilitarySetting.Occupation(line), 4).Should().BeTrue();
            game.Players.Military[0].TrySet(MilitarySetting.Kept(line), 0).Should().BeTrue();
        }

        return game;
    }

    static Game World()
    {
        var game = Built();
        // The attack comes once both castles stand: a castle is built by its settler (state 10) over some ticks.
        while (game.Buildings.Any(building => building.Type == BuildingType.Castle && building.Constructing))
        {
            game.Tick();
        }

        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.Attack,
                X = CastleX,
                Y = CastleY,
                Value = 3,
            }
        );

        return game;
    }

    static Building CastleOfPlayer1(Game game) =>
        game.Buildings.Single(b => b.Type == BuildingType.Castle && b.Player == 1);

    [TestMethod]
    public void AnAttackOnACastleWithNoDefenderTakesItDownAndItsOwnerPlaysOnToTheBound()
    {
        var game = World();
        var castle = CastleOfPlayer1(game);

        var slot = game.Buildings.ToList().IndexOf(castle);
        for (var tick = 0; tick < 12000; tick++)
        {
            game.Tick();
        }

        (slot >= game.Buildings.Count || game.Buildings[slot].IsFree)
            .Should()
            .BeTrue(because: "the castle burned to its end");
        game.Players.MoraleAdjustment[0].Should().Be(1, because: "the conqueror's adjustment rose by the capture");
        game.Players.HasCastle(1).Should().BeTrue(because: "the castle bit is state of the player");
        var storages = game.Storages.OfPlayer(1).ToList();
        storages.Should().ContainSingle(because: "the castle's item is freed and the storehouse's stands");
        game.Buildings[storages[0].BuildingSlot].Type.Should().Be(BuildingType.Storehouse);
        game.Flags[game.Buildings[storages[0].BuildingSlot].Flag]
            .IsStorage.Should()
            .BeTrue(because: "the storehouse is still a storage's flag");
    }

    // The castle's own settler stands by (state 10) and adds to the castle's progress through the player's castle slot (0x43f17a). Where the castle fell
    // before it was built, the slot's building burns and is freed, and the settler stands by with nothing to build.
    [TestMethod]
    public void ACastleTakenDownWhileItsSettlerBuildsItLeavesTheRunGoingToTheBound()
    {
        var game = Built();
        game.TakeCastleDown(1).Should().BeTrue(because: "the castle of player 1 stands as a site");

        for (var tick = 0; tick < 12000; tick++)
        {
            game.Tick();
        }

        game.Buildings.Any(building => building.Type == BuildingType.Castle && building.Player == 1)
            .Should()
            .BeFalse(because: "the castle burned to its end");
        game.Storages.OfPlayer(1).Should().ContainSingle(because: "the storehouse's item stands");
    }

    [TestMethod]
    public void TwoRunsOfAFallingCastleGiveOneDigest()
    {
        var digests = new List<ulong>();
        for (var run = 0; run < 2; run++)
        {
            var game = World();
            for (var tick = 0; tick < 12000; tick++)
            {
                game.Tick();
            }

            game.Buildings.Any(building => building.Type == BuildingType.Castle && building.Player == 1)
                .Should()
                .BeFalse(because: "the castle fell and burned to its end before the digest");
            digests.Add(game.Digest());
        }

        digests[1].Should().Be(digests[0]);
    }

    // The storehouse is the owner's storage after the fall (the item the player's castle word names is the storehouse's, docs/rules/storehouse.md): a
    // good laid on the old castle's flag for the storehouse's flag is carried over the road and stocked in the storehouse's item, which the freed castle's
    // item cannot take.
    [TestMethod]
    public void TheStorehouseOfTheOwnerOfAFallenCastleTakesInAGoodAfterTheFall()
    {
        var game = World();
        var castleFlag = CastleOfPlayer1(game).Flag;
        for (var tick = 0; tick < 12000; tick++)
        {
            game.Tick();
        }

        game.Buildings.Any(building => building.Type == BuildingType.Castle && building.Player == 1)
            .Should()
            .BeFalse(because: "the castle fell and burned to its end");
        var storehouse = game.Storages.OfPlayer(1).Single();
        var logs = storehouse.Count(Good.Log);

        game.LayGood(castleFlag, 0, Good.Log, destination: game.Buildings[storehouse.BuildingSlot].Flag);
        for (var tick = 0; tick < 3000; tick++)
        {
            game.Tick();
        }

        storehouse.Count(Good.Log).Should().Be(logs + 1, because: "the storehouse's item took the good in");
    }

    // The castle word of the player names the storehouse's item after the fall, but a setting is no event of the storehouse.
    [TestMethod]
    public void ASettingOfTheOwnerOfAFallenCastleIsRecordedInNoBuildingsHistory()
    {
        var game = World();
        for (var tick = 0; tick < 12000; tick++)
        {
            game.Tick();
        }

        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 1,
                Kind = CommandKind.SetSetting,
                X = 0,
                Y = 0,
                Military = MilitarySetting.Occupation(0),
                Value = 2,
            }
        );
        game.Tick();

        var storehouse = game.Storages.OfPlayer(1).Single().BuildingSlot;
        game.Players.Military[1].OccupationOf(0).Should().Be(2, because: "the setting took effect");
        game.History.EventsOf(game.History.BuildingId(storehouse))
            .Any(e => e.Type == EventType.SettingSet)
            .Should()
            .BeFalse(because: "the setting is the player's, not the storehouse's");
    }

    // The castle's own settler (the word +0x16e) is sent home by the castle's take-down where the castle's worker is inside: it loses job 4 for the carrier's
    // and walks home (0x4617fd).
    [TestMethod]
    public void TheTakeDownOfABuiltCastleSendsItsSettlerHomeAsACarrier()
    {
        var game = Built();
        while (game.Buildings.Any(building => building.Type == BuildingType.Castle && building.Constructing))
        {
            game.Tick();
        }

        var slot = game.Players.CastleSettler[1];
        game.Settlers[slot].Job.Should().Be(new CastleSettler(), because: "the castle's first settler stands by");
        game.TakeCastleDown(1).Should().BeTrue();

        game.Settlers[slot].Job.Should().Be(new Carrier(), because: "the settler lost job 4");
        (game.Settlers[slot].Activity is SearchesHome or ClaimsHomeNode).Should().BeTrue(because: "it walks home");
    }

    [TestMethod]
    public void TheTakeDownOfACastleLeavesASlotAloneThatHoldsNoCastleSettlerOfTheOwner()
    {
        var game = Built();
        while (game.Buildings.Any(building => building.Type == BuildingType.Castle && building.Constructing))
        {
            game.Tick();
        }

        var other = game.Players.CastleSettler[0];
        game.Settlers[other].Job.Should().Be(new CastleSettler());
        var activity = game.Settlers[other].Activity;
        game.Players.CastleSettler[1] = other;
        game.TakeCastleDown(1).Should().BeTrue();

        game.Settlers[other]
            .Job.Should()
            .Be(new CastleSettler(), because: "the slot holds a castle settler of another player");
        game.Settlers[other].Activity.Should().BeSameAs(activity);
    }
}
