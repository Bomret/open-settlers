using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Settlers;
using OpenSettlers.Domain;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

// A seeded game with the computer players of --opponents, started as the game view starts it, on both content sets: no layout places anything, so each
// computer player sites its own castle (docs/rules/computer-executor.md, "The castle's siting"). SeededCastlesTests in the adapters compares the sites
// with the original.
[TestClass]
public sealed class SeededOpponentsTests
{
    static Game Started(RuleTables tables, string opponents, int size = 1, int stock = 20, int rate = 20)
    {
        MapSize.TryFromValue(size, out var mapSize, out _);
        Seed.TryParse("1234567812345678", out var seed, out _);
        LayoutLoad
            .Start(
                null,
                tables,
                MapGenerator.Generate(tables, seed.ToMapSeed(), mapSize!),
                stock,
                rate,
                LaunchArgs.Parse(["--game-view", "--opponents", opponents, "--content", "/sets/any"]).Opponents,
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
}
