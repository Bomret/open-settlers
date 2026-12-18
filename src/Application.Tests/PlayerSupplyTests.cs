using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The settler supply and the settler cap of each player in the game (docs/rules/new-settlers.md): every player's castle starts its own
// supply at the game's one settler rate, and the table's slots are shared among the players by the land each owns (0x42a3f1, 0x42a567).
// Games of two players on a flat map of 64 by 64 nodes, the castles 32 rows apart.
[TestClass]
public sealed class PlayerSupplyTests
{
    static readonly MapSize Size = MapSize.Offered[2];

    const int South = 32;

    // At rate 40 a period is 125 passes, and a phase cycle 33.
    const int Rate = 40;

    static Game NewGame(int players, bool castles = true)
    {
        var game = GameBench.Create(
            ConstructionTables.Tables(),
            GameBench.Flat(Size),
            settlerSupply: true,
            settlerRate: Rate,
            setup: new GameStart
            {
                Players = [.. Enumerable.Range(0, players).Select(player => new PlayerSetup { Player = player })],
            }
        );
        if (castles)
        {
            for (var player = 0; player < players; player++)
            {
                game.Enqueue(
                    new Command
                    {
                        Tick = game.TickCount,
                        Player = player,
                        Kind = CommandKind.PlaceCastle,
                        X = 15,
                        Y = 5 + (player * South),
                    }
                );
            }

            game.ApplyCommands();
        }

        return game;
    }

    static void Run(Game game, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            game.Tick();
        }
    }

    static int Settlers(Game game, int player) => game.Settlers.Count(settler => settler.Player == player);

    // Adds settlers of the player that wait in its castle, until it holds the count.
    static void Fill(Game game, int player, int count)
    {
        var castle = game.Players.CastleOf(player)!.Value;
        while (Settlers(game, player) < count)
        {
            ((SettlerTable)game.Settlers).Add(
                new Settler(new Jobless(), player, castle.X, castle.Y, 0, new WaitsInCastle())
            );
        }
    }

    [TestMethod]
    public void TwoPlayersWithCastlesEachGainSettlersFromTheirOwnSupply()
    {
        var game = NewGame(2);
        var before = (Zero: Settlers(game, 0), One: Settlers(game, 1));
        game.SupplyStateOf(1)!.Running.Should().BeTrue(because: "player 1's castle started its supply");

        Run(game, 400);

        Settlers(game, 0).Should().BeGreaterThan(before.Zero);
        Settlers(game, 1).Should().BeGreaterThan(before.One);
        game.Settlers.Where(settler => settler.Player == 1 && settler.Job is Jobless)
            .Should()
            .OnlyContain(
                settler => settler.X == 15 && settler.Y == 5 + South,
                because: "they stand at player 1's castle"
            );
    }

    [TestMethod]
    public void APlayerWhoseCastleIsNotPlacedMakesNoSettlers()
    {
        var game = NewGame(2, castles: false);
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 15,
                Y = 5,
            }
        );
        game.ApplyCommands();

        Run(game, 400);

        Settlers(game, 1).Should().Be(0);
        game.SupplyStateOf(1)!.Running.Should().BeFalse();
        Settlers(game, 0).Should().BeGreaterThan(20);
    }

    // Player_MakeSettlers (0x428a75) acts only on a block whose byte 2 bit 6 is set, which a player out of the game lacks although it
    // gives commands (docs/rules/new-settlers.md).
    [TestMethod]
    public void APlayerOutOfTheGameMakesNoSettlersAndTakesNoShareOfTheLand()
    {
        var game = GameBench.Create(
            ConstructionTables.Tables(),
            GameBench.Flat(Size),
            settlerSupply: true,
            settlerRate: Rate,
            setup: new GameStart
            {
                Players = [new PlayerSetup { Player = 0, OutOfGame = true }, new PlayerSetup { Player = 1 }],
            }
        );
        GameBench.Apply(game, CommandKind.PlaceCastle, 15, 5).Should().BeTrue();
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 1,
                Kind = CommandKind.PlaceCastle,
                X = 15,
                Y = 5 + South,
            }
        );
        game.ApplyCommands();
        game.OwnedNodes(1).Should().BeGreaterThan(0);
        var before = Settlers(game, 0);

        Run(game, 400);

        Settlers(game, 0).Should().Be(before);
        game.SupplyStateOf(0)!.Cap.Should().Be(0);
        game.SupplyStateOf(1)!
            .Cap.Should()
            .Be(
                SettlerTable.SizeOf(Size),
                because: "player 1 is the only player in the game, so p is 1 and it keeps the whole table"
            );
    }

    [TestMethod]
    public void WithTwoPlayersEachCapIsItsShareOfTheTableByOwnedLand()
    {
        var game = NewGame(2);

        Run(game, 40);

        var floor = SettlerTable.SizeOf(Size) / 8;
        var shared = SettlerTable.SizeOf(Size) - (2 * floor);
        var total = game.OwnedNodes(0) + game.OwnedNodes(1);
        foreach (var player in new[] { 0, 1 })
        {
            var owned = game.OwnedNodes(player);
            owned.Should().BeGreaterThan(0);
            game.SupplyStateOf(player)!
                .Cap.Should()
                .Be((int)((((long)owned * 65536 / total) * shared) / 65536) + floor);
        }
    }

    [TestMethod]
    public void ThePlayerWhoseSettlersReachItsCapStopsMakingThemWhileTheOtherGoesOn()
    {
        var game = NewGame(2);
        Run(game, 40);
        var cap = game.SupplyStateOf(0)!.Cap;
        cap.Should().BeGreaterThan(0);
        Fill(game, 0, cap);
        Run(game, 40);
        game.SupplyStateOf(0)!.MayMake.Should().BeFalse();
        var before = (Zero: Settlers(game, 0), One: Settlers(game, 1));

        Run(game, 400);

        Settlers(game, 0).Should().Be(before.Zero, because: "player 0 holds its cap");
        Settlers(game, 1).Should().BeGreaterThan(before.One, because: "player 1 is below its own");
    }

    [TestMethod]
    public void AFullTableChangesNoCap()
    {
        var game = NewGame(2);
        while (game.SettlerRoom >= 2)
        {
            ((SettlerTable)game.Settlers).Add(new Settler(new Jobless(), 0, 15, 5, 0, new WaitsInCastle()));
        }

        Run(game, 70);

        game.SupplyStateOf(0)!.Cap.Should().Be(0);
        game.SupplyStateOf(1)!.Cap.Should().Be(0);
    }

    [TestMethod]
    public void OnePlayerKeepsTheWholeTable()
    {
        var game = NewGame(1);

        Run(game, 40);

        game.SupplyState!.Cap.Should().Be(SettlerTable.SizeOf(Size));
    }

    [TestMethod]
    public void ASecondPartyThatOwnsLandLeavesPlayer0TheCapOfAPlayerAloneInTheGame()
    {
        // A second party is not in the game (0x42055e), so Player_UpdateSettlerCaps (0x42a3f1) leaves it out of n and of the land total,
        // and Map_SetGeometry (0x42195c) out of p.
        var game = GameBench.Create(
            ConstructionTables.Tables(),
            GameBench.Flat(Size),
            settlerSupply: true,
            settlerRate: Rate,
            setup: Setups.WithSecondParty()
        );
        GameBench.Apply(game, CommandKind.PlaceCastle, 15, 5).Should().BeTrue();
        game.PlaceFinishedBuilding(BuildingType.GuardHut, 15, 5 + South, player: 1).Should().BeTrue();
        game.StandKnightsInBuilding(15, 5 + South, [new Knight(0)]).Should().BeNull();
        game.OwnedNodes(1).Should().BeGreaterThan(0, because: "the second party owns land");

        Run(game, 40);

        game.SupplyStateOf(0)!.Cap.Should().Be(SettlerTable.SizeOf(Size));
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(4)]
    public void AGameWithoutSuppliesRefusesAPlayerOutsideTheFour(int player)
    {
        var game = GameBench.Create(ConstructionTables.Tables(), GameBench.Flat(Size));

        var read = () => game.SupplyStateOf(player);

        read.Should().Throw<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    [DataRow(100L, 300L, 1000, 125, 458)]
    [DataRow(300L, 300L, 1000, 125, 1125)]
    [DataRow(0L, 0L, 1000, 125, 1125)]
    [DataRow(100000L, 400000L, 1000, 125, 375)]
    public void ACapIsItsShareByLandPlusTheFloor(long owned, long total, int shared, int floor, int expected)
    {
        // The counts shift right until the total fits 16 bits; the share is floor(floor(owned * 65536 / total) * shared / 65536), the
        // whole of it where the shifted counts are equal.
        SettlerSupplies.CapOf(owned, total, shared, floor).Should().Be(expected);
    }
}
