using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The attack command (docs/rules/military-attack.md): the window's offer, what the command refuses, which knights leave and in what order,
// the state they leave in, and the digest. The map is flat grass: the castle of player 0 stands at 10,10; an own watchtower of three knights
// stands at 14,10 and an own guard hut at 14,14; the second party's guard hut stands at 24,12. The tables are made up (TestCatalog): the
// offer cap is the room (3, 6, 12), the reach 32 rings, and the kept minimum of a line is the room table at the kept step. The program's own
// numbers are compared in AttackEmulatorTests.
[TestClass]
public sealed class AttackCommandTests
{
    const string Castle = """ "castle": {"x": 10, "y": 10}, """;
    const int TargetX = 24;
    const int TargetY = 12;

    static Game World(string own = Tower, string enemy = Hut, int keep = 0)
    {
        var read = Layout.Read(
            LayoutText.Text(extra: "\n" + Castle + "\"buildings\": [" + own + "," + enemy + "]"),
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
        var game = GameFactory.Create(tables, read.Layout!.BuildMap(), setup: read.Layout.Setup);
        read.Layout.Apply(game).Should().BeNull();
        for (var line = 0; line < 4; line++)
        {
            game.Players.Military[0].TrySet(MilitarySetting.Occupation(line), 4).Should().BeTrue();
            game.Players.Military[0].TrySet(MilitarySetting.Kept(line), keep).Should().BeTrue();
        }

        return game;
    }

    const string Tower = """{"type": "watchtower", "x": 14, "y": 10, "knights": {"knight-level-0": 3}}""";
    const string Hut = """{"type": "guard-hut", "x": 24, "y": 12, "player": 1}""";

    // The knights of the own watchtower take these levels, the newest (the head of the building's list) last.
    static List<int> Levelled(Game game, params int[] levels)
    {
        var tower = game.Buildings.Single(b => b.Type == BuildingType.Watchtower);
        for (var at = 0; at < levels.Length; at++)
        {
            game.Settlers[tower.Knights[at]].TakeUp(new Knight(levels[at]));
        }

        return [.. tower.Knights];
    }

    static Command Attack(Game game, int? count, int x = TargetX, int y = TargetY) =>
        new()
        {
            Tick = game.TickCount,
            Player = 0,
            Kind = CommandKind.Attack,
            X = x,
            Y = y,
            Value = count,
        };

    static bool Send(Game game, int? count, int x = TargetX, int y = TargetY)
    {
        var before = game.AppliedCommands.Count;
        game.Enqueue(Attack(game, count, x, y));
        game.ApplyCommands();

        return game.AppliedCommands.Count > before;
    }

    static IEnumerable<int> Attackers(Game game) =>
        Enumerable.Range(1, game.Settlers.Count - 1).Where(slot => game.Settlers[slot].Activity is LeavesToAttack);

    // What a refused command leaves unchanged: the digest of the game and the number of the history's events.
    static (ulong Digest, int Events) Snapshot(Game game) => (game.Digest(), game.History.Events.All.Count());

    static int Level(Game game, int slot) => ((Knight)game.Settlers[slot].Job).Level;

    // The levels of the knights that left, in the order the history recorded them.
    static List<int> Left(Game game) =>
        [
            .. game
                .History.Events.All.Where(e => e.Type == EventType.KnightSentToAttack)
                .Select(e =>
                    Enumerable
                        .Range(1, game.Settlers.Count - 1)
                        .FirstOrDefault(slot => game.History.SettlerId(slot) == e.Thing)
                )
                .Where(slot => slot > 0)
                .Select(slot => Level(game, slot)),
        ];

    [TestMethod]
    public void TheEnemyHutIsAnAttackableTargetOfDistance3()
    {
        var game = World();

        game.Buildings.Single(b => b.Player == 1).EnemyDistance.Should().Be(3);
    }

    [TestMethod]
    public void TheOfferIsTheKnightsAboveTheKeptMinimum()
    {
        var game = World(keep: 0);

        var offer = game.AttackOffer(TargetX, TargetY);

        offer.Should().NotBeNull();
        offer!.Total.Should().Be(2, because: "the tower keeps the first step of its room table, one knight");
        offer.Offered.Should().Be(2);
    }

    [TestMethod]
    public void TheKeptMinimumOfTheLineLowersTheOffer()
    {
        var game = World(keep: 1);

        game.AttackOffer(TargetX, TargetY)!
            .Total.Should()
            .Be(1, because: "the second step of the tower's room table keeps two");
    }

    [TestMethod]
    public void AnUnoccupiedEnemyBuildingOffersNothing()
    {
        var game = World(keep: 0);
        var building = game.Buildings.Single(b => b.Player == 1);
        building.Knights.Clear();
        building.Occupied = false;

        game.AttackOffer(TargetX, TargetY).Should().BeNull(because: "an unoccupied building is no target");
    }

    [TestMethod]
    public void ANodeThatHoldsNoEnemyMilitaryBuildingOffersNothing()
    {
        var game = World();

        game.AttackOffer(TargetX + 3, TargetY).Should().BeNull();
        game.AttackOffer(14, 10).Should().BeNull(because: "an own building is no target");
    }

    // Not emulated: the original's recordings hold no settler of the player's own on a flag (docs/rules/military-attack.md, "The launch").
    [TestMethod]
    public void ASettlerOfThePlayersOwnOnASourcesFlagDoesNotBlockTheSource()
    {
        var game = World();
        var tower = game.Buildings.Single(b => b.Type == BuildingType.Watchtower);
        var flag = game.Flags[tower.Flag];
        game.StandKnight(flag.X, flag.Y, 0);

        Send(game, 2).Should().BeTrue();

        Attackers(game).Count().Should().Be(2, because: "the tower keeps one knight and offers the other two");
    }

    [TestMethod]
    public void TheWeakAttackersTakeTheLowestLevelsFirst()
    {
        var game = World();
        Levelled(game, 2, 0, 1);

        Send(game, 2).Should().BeTrue();

        Left(game).Should().Equal(0, 1);
    }

    [TestMethod]
    public void TheStrongAttackersTakeTheHighestLevelsFirst()
    {
        var game = World();
        Levelled(game, 0, 2, 1);
        game.Players.Military[0].TrySet(MilitarySetting.Attackers, 1).Should().BeTrue();

        Send(game, 2).Should().BeTrue();

        Left(game).Should().Equal(2, 1);
    }

    [TestMethod]
    public void ACountBelowTheOfferSendsThatManyAndTheCountsMove()
    {
        var game = World();
        var tower = game.Buildings.Single(b => b.Type == BuildingType.Watchtower);

        Send(game, 1).Should().BeTrue();

        Attackers(game).Count().Should().Be(1);
        tower.Knights.Count.Should().Be(2);
    }

    [TestMethod]
    public void ACountAboveTheOfferSendsWhatIsOfferedAndKeepsTheMinimum()
    {
        var game = World();
        var tower = game.Buildings.Single(b => b.Type == BuildingType.Watchtower);

        Send(game, 9).Should().BeTrue();

        Attackers(game).Count().Should().Be(2);
        tower.Knights.Count.Should().Be(1);
    }

    [TestMethod]
    public void TheKnightsLeaveInTheStateOfTheStepOutAndWalkToTheTargetsFlagThroughState0x35()
    {
        var game = World();
        Send(game, 1).Should().BeTrue();
        var slot = Attackers(game).Single();

        var steps = (LeavesToAttack)game.Settlers[slot].Activity;
        steps.Code.Should().Be(0x41);
        steps.Then.Should().BeOfType<KnightWalks>().Which.Trip.Purpose.Should().BeOfType<Attacks>();
        // The vector runs from the building's node to the target's: 24 - 14 east, 12 - 10 south.
        ((KnightWalks)steps.Then)
            .Trip.Remaining.Should()
            .Be(new Vector(10, 2));
    }

    [TestMethod]
    public void ACountOfNoneAndNoCountAreRefusedWithNoChange()
    {
        var game = World();
        var tower = game.Buildings.Single(b => b.Type == BuildingType.Watchtower);
        var before = Snapshot(game);

        Send(game, 0).Should().BeFalse();
        Send(game, -1).Should().BeFalse();
        Send(game, null).Should().BeFalse();

        tower.Knights.Count.Should().Be(3);
        Attackers(game).Should().BeEmpty();
        Snapshot(game).Should().Be(before);
    }

    [TestMethod]
    public void ANodeThatIsNoAttackableBuildingIsRefusedWithNoChange()
    {
        var game = World();
        var tower = game.Buildings.Single(b => b.Type == BuildingType.Watchtower);
        var before = Snapshot(game);

        Send(game, 1, 14, 10).Should().BeFalse();
        Send(game, 1, 20, 20).Should().BeFalse();

        tower.Knights.Count.Should().Be(3);
        Snapshot(game).Should().Be(before);
    }

    [TestMethod]
    public void WithNoKnightToSendTheCommandIsRefused()
    {
        var game = World(keep: 4);
        var before = Snapshot(game);

        Send(game, 1).Should().BeFalse();

        game.Buildings.Single(b => b.Type == BuildingType.Watchtower).Knights.Count.Should().Be(3);
        Snapshot(game).Should().Be(before);
        game.Buildings.Single(b => b.Player == 1).UnderAttack.Should().BeFalse();
    }

    [TestMethod]
    public void TwoAttacksOfDifferentSizesInOneTickStayTwo()
    {
        var game = World();
        game.Enqueue(Attack(game, 1));
        game.Enqueue(Attack(game, 2));

        game.Tick();

        game.AppliedCommands.Count(c => c.Kind == CommandKind.Attack).Should().Be(2);
    }

    [TestMethod]
    public void TheDigestKeepsTheCountOfAnAttack()
    {
        var one = World();
        var two = World();
        one.Enqueue(Attack(one, 1));
        two.Enqueue(Attack(two, 2));

        one.Tick();
        two.Tick();

        two.Digest().Should().NotBe(one.Digest());
    }

    [TestMethod]
    public void AttacksOfDifferentCountsAreUnequalWithDifferentHashes()
    {
        var game = World();

        Attack(game, 1).Should().NotBe(Attack(game, 2));
        Attack(game, 1).GetHashCode().Should().NotBe(Attack(game, 2).GetHashCode());
    }

    // The knight at the end of a walk of the purpose: its vector used up, so its next turn is the arrival.
    static Activity ArrivesAs(Purpose purpose)
    {
        var game = World();
        var slot = game.Buildings.Single(b => b.Type == BuildingType.Watchtower).Knights[0];
        game.Buildings.Single(b => b.Type == BuildingType.Watchtower).Knights.Remove(slot);
        var knight = game.Settlers[slot];
        knight.Activity = new KnightWalks
        {
            Trip = new Trip
            {
                Remaining = new Vector(0, 0),
                Purpose = purpose,
                Memory = 8,
            },
        };
        knight.Timer = 0;
        for (var tick = 0; tick < 100 && knight.Activity is KnightWalks; tick++)
        {
            game.Tick();
        }

        return knight.Activity;
    }

    [TestMethod]
    public void AnAttackerThatUsesUpItsVectorStandsOnTheTargetsFlagInState0x34()
    {
        ArrivesAs(new Attacks()).Should().BeOfType<AtEnemyFlag>().Which.Code.Should().Be(0x34);
    }

    // State 0x2c (0x43196a): the attacker at the flag of a building that still holds a knight clears the building's under-attack flag (bit 0 of
    // byte 12, 0x431ac3 to 0x431ad0) and calls the defender out.
    [TestMethod]
    public void TheAttackersArrivalAtAFlagOfABuildingWithKnightsClearsItsUnderAttackFlag()
    {
        var game = World();
        var hut = game.Buildings.Single(b => b.Player == 1);
        Send(game, 1).Should().BeTrue();
        hut.UnderAttack.Should().BeTrue(because: "the launch sets it");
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
        game.Settlers[attacker].Timer = 0;

        for (var tick = 0; tick < 200 && game.Settlers[attacker].Activity is not AttackerAwaits; tick++)
        {
            game.Tick();
        }

        game.Settlers[attacker].Activity.Should().BeOfType<AttackerAwaits>();
        hut.UnderAttack.Should().BeFalse();
    }

    [TestMethod]
    public void AKnightWalkingHomeIsNeverRoutedAsAnAttacker()
    {
        ArrivesAs(new Home()).Should().NotBeOfType<AtEnemyFlag>().And.NotBeOfType<KnightWalks>();
    }
}
