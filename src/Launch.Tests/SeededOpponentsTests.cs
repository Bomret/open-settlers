using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Settlers;
using OpenSettlers.Domain;
using OpenSettlers.Launch;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests;

// A seeded game with the computer players of --opponents, started as the game view starts it, on both content sets: no layout places anything, so each
// computer player sites its own castle (docs/rules/computer-executor.md, "The castle's siting"). SeededCastlesTests in the adapters compares the sites
// with the original.
[TestClass]
public sealed class SeededOpponentsTests
{
    internal static Game Started(
        RuleTables tables,
        string opponents,
        string seedText = "1234567812345678",
        int stock = 20,
        int rate = 20,
        int size = 1
    )
    {
        var state = MapViewState.Open(tables, seedText, size);
        LayoutLoad
            .Start(
                null,
                tables,
                state.Map!,
                stock,
                rate,
                LaunchArgs.Parse(["--game-view", "--opponents", opponents, "--content", "/sets/any"]).Opponents
                    ?? state.Opponents,
                out var game,
                out var message
            )
            .Should()
            .Be(0, because: message);

        return game!;
    }

    static RuleTables Basic() => ComputerOpponentLayoutTests.Basic();

    [TestMethod]
    public void ASeededGameHoldsTheOpponentsEachAtItsOwnStockLevelAndRate()
    {
        var game = Started(Basic(), "3:10:5:40,7:20:30:0", stock: 12, rate: 20);

        Enumerable.Range(0, 4).Select(game.Players.IsComputer).Should().Equal(false, true, true, false);
        new[] { 1, 2 }.Select(player => game.Players.FieldsOf(player)!.StartStock).Should().Equal((byte)5, (byte)30);
        // The period of a player's settler supply is (60 - rate) * 50 clock units.
        Enumerable
            .Range(0, 3)
            .Select(player => (int)game.SupplyStateOf(player)!.Period)
            .Should()
            .Equal(2000, 1000, 3000);
    }

    // The seed 1234567812345678 gives the characters 6, 7, and 7, the intelligences 11, 1, and 0, the levels 7, 30, and 26, and the rates 21, 20, and 3
    // (src/Adapters.Tests/Computer/free-game-opponents.txt).
    [TestMethod]
    public void TheOpponentsOfTheWorldNumberPlayOnTheBasicSet()
    {
        var game = Started(Basic(), "seed");
        while (game.TickCount < 3000)
        {
            game.Tick();
        }

        Enumerable.Range(0, 4).Select(game.Players.IsComputer).Should().Equal(false, true, true, true);
        new[] { 1, 2, 3 }.Select(player => (int)game.Players.FieldsOf(player)!.StartStock).Should().Equal(7, 30, 26);
        new[] { 1, 2, 3 }
            .Where(player =>
                game.Players.HasCastle(player)
                && game.Buildings.Any(building =>
                    building.Player == player
                    && !building.IsFree
                    && !building.Constructing
                    && building.Type != BuildingType.Castle
                )
            )
            .Should()
            .NotBeEmpty(because: "a derived opponent places its castle and finishes a building");
    }

    // The seed 8765432187654321 on size 1 with nobody's castle of the person: the players 3 and 1 place castles at the ticks 311 and 573, and their land
    // leaves the player 2 no site. The first attack of one computer player on another is launched at 8405 on the basic set. On the install the seed
    // 8842267876268564 gives an earlier one: the castles come at 314 and 579, and the attack is launched at 12011.
    const string ThreeOpponents = "3:40:40:40,8:40:40:40,10:40:40:40";
    const string Seed = "8765432187654321";

    [TestMethod]
    public void TheOpponentsPlaceCastlesBuildExpandAndAttackOnTheBasicSetBeforeThePersonHasACastle() =>
        PlaysToItsFirstAttack(Basic(), bound: 8600, Seed, ThreeOpponents, castles: [1, 3]);

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheOpponentsPlaceCastlesBuildExpandAndAttackOnTheInstallBeforeThePersonHasACastle() =>
        PlaysToItsFirstAttack(
            ComputerOpponentLayoutTests.HistoryEdition(),
            bound: 12100,
            "8842267876268564",
            ThreeOpponents,
            castles: [1, 3]
        );

    // The seed 8765432187654321 with one computer player, whose castle stands at 18,10 from the tick 294, and a person who then places a castle and a
    // guard hut near it. The attack on the hut is launched at 6140 on the basic set and at 20940 on the install.
    static readonly Command[] ThePersonsHut =
    [
        Persons(CommandKind.PlaceCastle, tick: 295, 25, 20),
        Persons(CommandKind.PlaceBuilding, tick: 396, 22, 16) with
        {
            Building = BuildingType.GuardHut,
        },
        Persons(CommandKind.BuildRoad, tick: 397, 26, 21) with
        {
            Directions = [5, 4, 4, 4],
        },
    ];

    [TestMethod]
    public void AnOpponentAttacksThePersonsGuardHutOnTheBasicSet() =>
        PlaysToItsFirstAttack(Basic(), bound: 6300, Seed, "3:40:40:40", castles: [0, 1], ThePersonsHut);

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void AnOpponentAttacksThePersonsGuardHutOnTheInstall() =>
        PlaysToItsFirstAttack(
            ComputerOpponentLayoutTests.HistoryEdition(),
            bound: 21000,
            Seed,
            "3:40:40:40",
            castles: [0, 1],
            ThePersonsHut
        );

    static Command Persons(int kind, int tick, int x, int y) =>
        new()
        {
            Player = 0,
            Kind = kind,
            Tick = tick,
            X = x,
            Y = y,
        };

    static void PlaysToItsFirstAttack(
        RuleTables tables,
        int bound,
        string seed,
        string opponents,
        int[] castles,
        params Command[] commands
    )
    {
        var digests = new List<ulong>();
        for (var run = 0; run < 2; run++)
        {
            var game = Started(tables, opponents, seed);
            foreach (var command in commands)
            {
                game.Enqueue(command);
            }

            var castleLand = new Dictionary<int, int>();
            while (game.TickCount < bound)
            {
                game.Tick();
                foreach (var player in Enumerable.Range(0, 4).Where(game.Players.HasCastle))
                {
                    castleLand.TryAdd(player, game.OwnedNodes(player));
                }
            }

            castleLand.Keys.Should().BeEquivalentTo(castles);
            foreach (
                var player in Enumerable
                    .Range(0, 4)
                    .Where(player => game.Players.IsComputer(player) && !castleLand.ContainsKey(player))
            )
            {
                game.Players.ExecutorState[player]
                    .Should()
                    .Be(ComputerExecutor.Siting, because: $"player {player} without a castle looks on");
            }

            foreach (var (player, land) in castleLand.Where(held => game.Players.IsComputer(held.Key)))
            {
                game.OwnedNodes(player).Should().BeGreaterThan(land, because: $"player {player}'s land grew");
                game.Buildings.Count(building =>
                        building.Player == player
                        && !building.IsFree
                        && !building.Constructing
                        && building.Type != BuildingType.Castle
                    )
                    .Should()
                    .BePositive(because: $"player {player} finished buildings");
            }

            game.History.Events.All.Should()
                .Contain(entry => entry.Type == EventType.AttackLaunched, because: "only a computer player attacks");
            digests.Add(game.Digest());
        }

        digests[1].Should().Be(digests[0], because: "two runs of one seed and setup give one digest (INV-0002)");
    }
}
