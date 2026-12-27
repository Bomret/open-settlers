using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Military;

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
        var game = GameFactory.Create(tables, read.Layout!.BuildMap(), setup: read.Layout.Setup);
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

    // The hut of player 1 as the layout places it (its knights in the list, no flag set by hand), and an attacker of player 0 on its flag.
    static (Game Game, Building Hut, int Attacker) StagedWithDefenders()
    {
        var game = World(Enemy(HutX, HutY));
        var hut = game.Buildings[1];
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

    [TestMethod]
    public void ABuildingStaysOccupiedWhileItsLastDefenderIsOut()
    {
        var (game, hut, _) = StagedWithDefenders();
        var defenderOut = false;
        for (var tick = 0; tick < 600 && !defenderOut; tick++)
        {
            game.Tick();
            defenderOut = hut.Knights.Count == 0;
        }

        (defenderOut, hut.Occupied)
            .Should()
            .Be(
                (true, true),
                because: "the original's bit 4 of byte 5 stays set while the defenders are out (flag-a0-d0-low, pass 39)"
            );
    }

    [TestMethod]
    public void AWinnerWaitingForTheLosersFigureLeavesASettlerThatTookTheFreedSlotAlone()
    {
        var (game, _, attacker) = Staged();
        var reused = game.StandKnight(12, 12, 1);
        game.Settlers[reused].Timer = 0;
        game.Settlers[attacker].Activity = new AttackerWon { Defender = reused };

        Run(game, 100);

        (
            reused >= game.Settlers.Count || game.Settlers[reused].Activity is Freed,
            game.Settlers[attacker].Activity is AttackerWon
        )
            .Should()
            .Be(
                (false, false),
                because: "the slot holds a settler, not the dying figure the winner waited for, so the winner goes on"
            );
    }

    [TestMethod]
    public void AReinforcementIntoAnUnoccupiedBuildingOfItsOwnPlayerRunsTheFirstEntry()
    {
        var (game, hut, attacker) = Staged();
        hut.Player = 0;
        hut.Occupied = false;

        Run(game, 400);

        (
            hut.Knights.Contains(attacker),
            hut.Occupied,
            game.History.EventsOf(game.History.BuildingId(1)).Any(e => e.Type == EventType.Occupied)
        )
            .Should()
            .Be(
                (true, true, true),
                because: "the first knight that goes in occupies the building, as the first entry of the original does"
            );
    }

    [TestMethod]
    public void AnAttackerThatFindsTheListEmptyTakesTheBuildingAndGoesInAsItsKnight()
    {
        var (game, hut, attacker) = Staged();

        Run(game, 400);

        (hut.Player, hut.IsDemolishing, hut.Knights.Contains(attacker))
            .Should()
            .Be((0, false, true), because: "the building changed hands and stands, and the attacker went in");
    }

    // 0x4305c8 to 0x430658: the captured building's weight (the guard hut's 3) leaves the old owner's weight counter (+0x116) and joins the conqueror's.
    [TestMethod]
    public void TheCaptureMovesTheBuildingsWeightFromTheOldOwnersCounterToTheConquerors()
    {
        var (game, _, _) = Staged();
        game.Players.Weight[1] = 10;
        game.Players.Weight[0] = 4;

        Run(game, 400);

        (game.Players.Weight[1], game.Players.Weight[0]).Should().Be((7u, 7u));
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
    public void ACapturedBuildingBelowItsWantedKnightsAsksTheCastleOfItsNewOwner()
    {
        // ConstructionWorld's castle of player 0 at 15,5 has a road to the flag of the building at 17,5. The building belongs to player 1,
        // whose request finds no castle, and a knight of player 0 captures it: the attacker is one knight of a watchtower that wants more
        // (the occupation 4), and the others come from player 0's castle.
        var game = ConstructionWorld.Create(handsOutGoods: true);
        game.PlaceFinishedBuilding(BuildingType.Watchtower, 17, 5).Should().BeTrue();
        var tower = game.Buildings[1];
        tower.Player = 1;
        for (var line = 0; line < MilitarySetting.Lines; line++)
        {
            game.Players.Military[0].TrySet(MilitarySetting.Occupation(line), 4);
        }

        var flag = game.Flags[tower.Flag];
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

        // The capture takes down the roads that leave the flag, so the conqueror builds the road again.
        Run(game, 400);
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [0, 0]);
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 18, 6, [5, 5, 0]);
        Run(game, 3000);

        (
            tower.Player,
            tower.Knights.Count > 1,
            tower.Knights.Any(slot => slot != attacker && game.Settlers[slot].Player == 0)
        )
            .Should()
            .Be((0, true, true), because: "the building asked player 0's castle and a knight of the castle came");
    }

    // Two economy players on a flat map: player 0's castle at 31,5 with a guard hut at 27,5 whose last defender is out, and player 1's castle
    // at 15,5 with a guard hut of two knights at 11,5. The land of player 1 lies in the first group around player 0's hut.
    static (Game Game, Building Target, Building Source) TwoPartyWorld()
    {
        var map = Layout.Read(LayoutText.Text(), "test.jsonc").Layout!.BuildMap();
        var setup = new GameStart
        {
            Players = [.. Enumerable.Range(0, 2).Select(player => new PlayerSetup { Player = player })],
        };
        var game = GameFactory.Create(ConstructionTables.Tables(), map, setup: setup);
        foreach (var (player, x) in new[] { (0, 31), (1, 19) })
        {
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = player,
                    Kind = CommandKind.PlaceCastle,
                    X = x,
                    Y = 5,
                }
            );
            game.Tick();
        }

        foreach (var (player, x) in new[] { (0, 27), (1, 15) })
        {
            game.Players.HasCastle(player).Should().BeTrue(because: $"player {player}'s castle stands");
            game.PlaceFinishedBuilding(BuildingType.GuardHut, x, 5, player)
                .Should()
                .BeTrue(because: $"player {player}'s hut at {x},5 fits on its land");
            game.StandKnightsInBuilding(x, 5, [new Knight(0), new Knight(0)]).Should().BeNull();
            for (var line = 0; line < MilitarySetting.Lines; line++)
            {
                game.Players.Military[player].TrySet(MilitarySetting.Occupation(line), 4).Should().BeTrue();
                game.Players.Military[player].TrySet(MilitarySetting.Kept(line), 0).Should().BeTrue();
            }
        }

        var target = game.Buildings.Single(b => b.Type == BuildingType.GuardHut && b.Player == 0);
        foreach (var slot in target.Knights)
        {
            game.Settlers[slot].Activity = new RawState { StateCode = 0 };
        }

        target.Knights.Clear();

        return (game, target, game.Buildings.Single(b => b.Type == BuildingType.GuardHut && b.Player == 1));
    }

    [TestMethod]
    public void Player1CapturesPlayer0sGuardHutAndTheHutItsFlagAndItsLandReadPlayer1()
    {
        var (game, hut, _) = TwoPartyWorld();
        game.AttackOffer(hut.X, hut.Y, 1)!.Total.Should().BeGreaterThan(0, because: "player 1's hut can send knights");
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 1,
                Kind = CommandKind.Attack,
                X = hut.X,
                Y = hut.Y,
                Value = 1,
            }
        );

        Run(game, 1500);

        (hut.Player, game.Flags[hut.Flag].Player, game.Map.At(hut.X, hut.Y).Owner)
            .Should()
            .Be((1, 1, Owner.Player(1)), because: "the capture hands the building, its flag, and its land to player 1");
    }

    // Player 1 captures player 0's hut, then joins the captured hut's flag to its castle's flag at 16,6 again, 12 columns east: the capture took
    // down the roads at the hut's flag. Returns the game, the hut, and the attacker that stands in the hut.
    static (Game Game, Building Hut, int Attacker) CaptureAndRejoin()
    {
        var (game, hut, _) = TwoPartyWorld();
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 1,
                Kind = CommandKind.Attack,
                X = hut.X,
                Y = hut.Y,
                Value = 1,
            }
        );
        Run(game, 1500);
        var attacker = hut.Knights.Single();

        foreach (
            var (kind, x, directions) in new (int, int, int[]?)[]
            {
                (CommandKind.PlaceFlag, 24, null),
                (CommandKind.BuildRoad, 20, [0, 0, 0, 0]),
                (CommandKind.BuildRoad, 28, [3, 3, 3, 3]),
            }
        )
        {
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 1,
                    Kind = kind,
                    X = x,
                    Y = 6,
                    Directions = directions,
                }
            );
            var applied = game.AppliedCommands.Count;
            game.Tick();
            game.AppliedCommands.Count.Should().Be(applied + 1, because: $"player 1's command {kind} at {x},6 applies");
        }

        return (game, hut, attacker);
    }

    [TestMethod]
    public void ACapturedHutBelowItsWantedKnightsAsksTheCastleOfPlayer1()
    {
        var (game, hut, attacker) = CaptureAndRejoin();

        Run(game, 3000);

        var arrived = hut.Knights.Where(slot => slot != attacker).Select(slot => game.Settlers[slot].Player).ToList();
        arrived.Should().NotBeEmpty(because: "the hut asked a castle for knights");
        arrived
            .Should()
            .OnlyContain(player => player == 1, because: "the hut asked player 1's castle, so none of player 0's came");
    }

    [TestMethod]
    public void AGeologistPlayer1SendsToTheCapturedHutsFlagLeavesPlayer1sCastle()
    {
        var (game, hut, _) = CaptureAndRejoin();
        Run(game, 600);
        var flag = game.Flags[hut.Flag];

        // The geologist request searches from the flag for the storage of the flag's player (CastleRoster.RequestGeologist).
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 1,
                Kind = CommandKind.SendGeologist,
                X = flag.X,
                Y = flag.Y,
            }
        );
        Run(game, 100);

        game.Settlers.Count(settler =>
                settler.Player == 1 && settler.Job.Equals(new Geologist()) && settler.Activity is not WaitsInCastle
            )
            .Should()
            .Be(1, because: "the captured flag belongs to player 1, so its castle sends the geologist");
    }

    // The capture of a castle with no defender (docs/rules/military-fight.md, "The capture"): the conqueror's morale adjustment rises and the castle
    // is taken down. The values of the original's capture are in CaptureEmulatorTests (capture-castle).
    [TestMethod]
    public void AnAttackerOfPlayer1ThatReachesPlayer0sCastleWithNoDefenderTakesItDown()
    {
        var (game, _, _) = TwoPartyWorld();
        var castle = game.Buildings.Single(b => b.Type == BuildingType.Castle && b.Player == 0);
        // A castle is built by its settler first; the capture takes only a castle that stands.
        for (var tick = 0; tick < 20000 && castle.Constructing; tick++)
        {
            game.Tick();
        }

        castle.Constructing.Should().BeFalse(because: "the castle finished");

        var flag = game.Flags[castle.Flag];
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

        Run(game, 200);

        (castle.IsDemolishing, game.Players.MoraleAdjustment[1], game.Settlers[attacker].Activity is AtEnemyFlag)
            .Should()
            .Be(
                (true, (short)1, false),
                because: "the castle is taken down, the conqueror's adjustment rose, and the attacker left the flag"
            );
    }

    // Player 0's castle once its handler has posted defenders (CastleRoster.HandleCastle), and an attacker of player 1 on its flag.
    static (Game Game, Building Castle, int Attacker) AtDefendedCastle()
    {
        var (game, _, _) = TwoPartyWorld();
        var castle = game.Buildings.Single(b => b.Type == BuildingType.Castle && b.Player == 0);
        game.Players.Military[0].TrySet(MilitarySetting.CastleDefenders, 2).Should().BeTrue();
        for (var tick = 0; tick < 2000 && castle.Knights.Count == 0; tick++)
        {
            game.Tick();
        }

        castle.Knights.Should().NotBeEmpty(because: "the castle's handler posts the wanted defenders");
        var flag = game.Flags[castle.Flag];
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

        return (game, castle, attacker);
    }

    // State 0x2c (0x43196a) takes the castle as a military type: the knight that joined the castle's list first comes out, and the player's count
    // of defenders falls in place of the building's byte 8 (0x431b2f).
    [TestMethod]
    public void AnAttackerAtTheFlagOfADefendedCastleCallsOutItsFirstDefender()
    {
        var (game, castle, attacker) = AtDefendedCastle();
        var first = castle.Knights[0];
        for (var tick = 0; tick < 300 && game.Settlers[attacker].Activity is not AttackerAwaits; tick++)
        {
            game.Tick();
        }

        (
            game.Settlers[attacker].Activity is AttackerAwaits { Defender: var called } && called == first,
            castle.Knights.Contains(first),
            game.Players.Defenders[0] == castle.Knights.Count
        )
            .Should()
            .Be(
                (true, false, true),
                because: "the castle's first defender leaves its list to fight, and the count of defenders follows the list"
            );
    }

    // A defender that wins steps back through the door, and Knight_Start (0x43d6e9) puts it at the head of the castle's list as a defender
    // (state 0x4b) and raises the player's count of defenders again (0x43d788 to 0x43d7c9).
    [TestMethod]
    public void ADefenderThatWinsAtTheCastleFlagStandsInTheCastleAgain()
    {
        var (game, castle, attacker) = AtDefendedCastle();
        var first = castle.Knights[0];
        game.Settlers[first].TakeUp(new Knight(Knight.LastLevel));
        var wentOut = false;
        for (var tick = 0; tick < 1500 && !(wentOut && castle.Knights.Contains(first)); tick++)
        {
            game.Tick();
            wentOut |= !castle.Knights.Contains(first);
        }

        (
            game.Settlers[first].Activity is KnightInside { Post: KnightPost.CastleDefender },
            castle.Knights.Contains(first),
            game.Players.Defenders[0] == castle.Knights.Count,
            game.Settlers[attacker].Activity is Dying or Freed
        )
            .Should()
            .Be(
                (true, true, true, true),
                because: "Resolve draws the winner by weighted chance, and with this seed the defender of the highest level wins the draw and stands in the castle as a defender again"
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

    // A game of a person (player 0) and a computer player (player 1), each with a castle, and a guard hut of the player other than the attacker
    // with an empty list, and an attacker of the given player on the flag of that hut.
    static (Game Game, Building Hut) StagedWithComputer(int attackerPlayer)
    {
        var victim = 1 - attackerPlayer;
        var y = victim == 0 ? 12 : 28;
        var read = Layout.Read(
            LayoutText.Text(
                extra: "\n"
                    + """ "castle": [{"x": 10, "y": 10}, {"x": 10, "y": 26, "player": 1, "computer": {"character": 3, "intelligence": 20}}], """
                    + $$""" "buildings": [{"type": "guard-hut", "x": 14, "y": {{y}}, "player": {{victim}}}] """
            ),
            "test.jsonc"
        );
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[MapObject.Flag.Code] = 3;
        var tables = new RuleTables(
            classes,
            MadeProgram.MadeStartStock(),
            catalog: TestCatalog.StandIn(TestCatalog.Buildings()),
            characters: MadeProgram.MadeCharacters(),
            roadAvoidance: MadeProgram.MadeAvoidance(),
            objectCounters: new ObjectCounterTable(new byte[ObjectCounterTable.Count]),
            attackChances: MadeProgram.MadeAttackChances()
        );
        var game = GameFactory.Create(tables, read.Layout!.BuildMap(), setup: read.Layout.Setup);
        read.Layout.Apply(game).Should().BeNull();
        var hut = game.Buildings.Single(building => building.Player == victim && building.X == 14);
        foreach (var slot in hut.Knights)
        {
            game.Settlers[slot].Activity = new RawState { StateCode = 0 };
        }

        hut.Knights.Clear();
        var flag = game.Flags[hut.Flag];
        var attacker = game.StandKnight(flag.X, flag.Y, attackerPlayer);
        game.Settlers[attacker].Activity = new AtEnemyFlag
        {
            Trip = new Trip
            {
                Remaining = new Vector(0, 0),
                Purpose = new Attacks(),
                Memory = 0x34,
            },
        };

        return (game, hut);
    }

    [TestMethod]
    public void AComputerPlayersCaptureListsTheFlagOfTheBuildingForItsRoadsAndFlagsTask()
    {
        var (game, hut) = StagedWithComputer(attackerPlayer: 1);
        var flag = game.Flags[hut.Flag];

        Run(game, 400);

        hut.Player.Should().Be(1, because: "the computer player's attacker captured the hut");
        var list = game.Players.FieldsOf(1)!.Captured;
        (list[0], list[1])
            .Should()
            .Be(((flag.X, flag.Y), null), because: "the capture put the hut's flag into the first entry (0x430b9b)");

        // The emulator's capture of the hut at 14,6 by a computer player lists the node south-east of the hut, the hut's flag (computer-capture-list.txt).
        var recorded = RecordedList("capture-hut-computer");
        var first = recorded.Split(';')[0].Split(',').Select(int.Parse).ToArray();
        (first[0] - 14, first[1] - 6)
            .Should()
            .Be((flag.X - hut.X, flag.Y - hut.Y), because: "the flag's place relative to the hut is the recording's");
    }

    [TestMethod]
    public void APersonsCaptureRecordsNothingInTheListOfTheComputerPlayer()
    {
        var (game, hut) = StagedWithComputer(attackerPlayer: 0);

        Run(game, 400);

        hut.Player.Should().Be(0, because: "the person's attacker captured the hut of the computer player");
        var list = game.Players.FieldsOf(1)!.Captured;
        Enumerable
            .Range(0, CapturedFlags.Capacity)
            .Count(i => list[i] is not null)
            .Should()
            .Be(
                0,
                because: "0x430b9b tests the computer mark of the conqueror, so a person's capture lists no flag for any player"
            );
        RecordedList("capture-hut-person")
            .Should()
            .Be(
                string.Join(';', Enumerable.Repeat("65535,65535", CapturedFlags.Capacity)),
                because: "the emulator's capture by player 0 without the computer mark leaves the list empty"
            );
    }

    // The conqueror's list after the emulator's capture of the guard hut (computer-capture-list.txt), as the line clist= shows it.
    static string RecordedList(string name) =>
        EmulatorFixture.Load("computer-capture-list.txt").Single(scenario => scenario.Name == name).Lines.Single()[
            "clist"
        ];

    // A capture takes the roads of the building's flag down by the walk of every take-down (0x430c5b calls 0x462e1d), so the
    // boatman of a water road there is dismissed as for the remove click. A guard hut of player 0 whose list is empty, its flag on
    // the shore of a lake, and an attacker of player 1 on the flag.
    [TestMethod]
    public void ACaptureSendsTheBoatmanOfAWaterRoadOfTheBuildingAshore()
    {
        const int FlagX = 13;
        const int FlagY = 13;
        var read = Layout.Read(
            LayoutText.Text(
                extra: "\n"
                    + """ "castle": {"x": 10, "y": 10}, """
                    + $$""" "buildings": [{"type": "guard-hut", "x": {{FlagX - 1}}, "y": {{FlagY - 1}}}] """
            ),
            "test.jsonc"
        );
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        var map = read.Layout!.BuildMap();
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[MapObject.Flag.Code] = 3;
        var tables = new RuleTables(
            classes,
            MadeProgram.MadeStartStock(),
            catalog: TestCatalog.StandIn(TestCatalog.Buildings())
        );
        var game = GameFactory.Create(tables, map, setup: read.Layout.Setup);
        read.Layout.Apply(game).Should().BeNull();
        for (var x = FlagX; x < FlagX + 4; x++)
        {
            for (var y = FlagY - 1; y <= FlagY; y++)
            {
                ref var node = ref game.Map.At(x, y);
                node.Upper = new Terrain { Code = 0 };
                node.Lower = new Terrain { Code = 0 };
            }
        }

        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = FlagX + 4,
                Y = FlagY,
            }
        );
        game.ApplyCommands();
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = FlagX,
                Y = FlagY,
                Directions = [0, 0, 0, 0],
            }
        );
        game.ApplyCommands();
        // A boatman comes over land roads from a storage: one leads from the hut's flag to the castle's.
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = FlagX,
                Y = FlagY,
                Directions = [3, 4, 5],
            }
        );
        game.ApplyCommands();
        game.PlaceCarrierOnRoad(FlagX, FlagY, 0, boatman: true).Should().BeNull();
        var boatman = game.Settlers.Single(settler => settler.Job is Boatman);
        var hut = game.Buildings[1];
        foreach (var slot in hut.Knights)
        {
            game.Settlers[slot].Activity = new RawState { StateCode = 0 };
        }

        hut.Knights.Clear();
        var attacker = game.StandKnight(FlagX, FlagY, 1);
        game.Settlers[attacker].Activity = new AtEnemyFlag
        {
            Trip = new Trip
            {
                Remaining = new Vector(0, 0),
                Purpose = new Attacks(),
                Memory = 0x34,
            },
        };

        for (var tick = 0; tick < 600 && hut.Player == 0; tick++)
        {
            game.Tick();
        }

        (hut.Player, game.Map.At(FlagX + 4, FlagY).Roads.IsEmpty)
            .Should()
            .Be((1, true), because: "the capture takes the roads of the building's flag down");
        for (var tick = 0; tick < 100 && boatman.Activity is not SeeksShore; tick++)
        {
            game.Tick();
        }

        boatman.Activity.Should().BeOfType<SeeksShore>(because: "his water road went, so he rows ashore");
    }
}
