using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Computer;

// The lines of seeded-castles.txt are the output of the emulator verb seeded (tools/GhidraDump/emulate.py, ADR 0008): a seeded free game of the original
// with computer players and a person who places no castle. The engine starts the same game and must place each computer player's castle in the same pass
// on the same node, with the generator's words as the original left them after every recorded pass (docs/rules/computer-executor.md).
[TestClass]
[TestCategory(Needs.Install)]
public sealed class SeededCastlesTests
{
    const string Recording = "seeded-castles.txt";

    public static IEnumerable<object[]> Cases =>
        EmulatorFixture.Load(Recording).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void EachComputerPlayersCastleStandsWhereAndWhenTheOriginalPlacesIt(string name)
    {
        var (scenario, game) = Started(name);
        var computers = game.Players.ExecutorState.Select((_, player) => player).Where(game.Players.IsComputer);
        var placed = new List<string>();

        foreach (
            var line in scenario.Lines.Where(line =>
                line.ContainsKey("pass") && !line.ContainsKey("castle") && !line.ContainsKey("stats")
            )
        )
        {
            var pass = int.Parse(line["pass"], CultureInfo.InvariantCulture);
            while (game.TickCount < pass)
            {
                var without = computers.Where(player => !game.Players.HasCastle(player)).ToList();
                game.Tick();
                placed.AddRange(
                    without
                        .Where(game.Players.HasCastle)
                        .Select(player =>
                            game.Players.CastleOf(player) is { } castle
                                ? $"{player} pass {game.TickCount} at {castle.X},{castle.Y}"
                                : ""
                        )
                );
            }

            var generator = game.RandomState;
            // The flag table's count in the original holds its dummy.
            $"{game.PassPhase} {generator.W0:X4},{generator.W1:X4},{generator.W2:X4} {game.Flags.Count + 1}"
                .Should()
                .Be(
                    $"{line["phase"]} {line["rng"]} {line["flags"]}",
                    because: $"the phase, the draws, and the flags up to pass {pass}"
                );
            foreach (var player in computers)
            {
                $"{game.Players.ExecutorState[player]:x}/{game.Players.FieldsOf(player)!.ExecutorCount:x}"
                    .Should()
                    .Be(line[$"p{player}"], because: $"player {player}'s executor after pass {pass}");
            }
        }

        placed
            .Should()
            .Equal(
                scenario
                    .Lines.Where(line => line.ContainsKey("castle"))
                    .Select(line => $"{line["castle"]} pass {line["pass"]} at {line["node"]}")
            );
        placed.Should().NotBeEmpty();
    }

    [TestMethod]
    public void TheStatisticsOfAGameWithComputerPlayersAreTheOriginals()
    {
        var (scenario, game) = Started("size1-characters-7-2-4-statistics");
        var recorded = scenario.Lines.Where(line => line.ContainsKey("stats")).ToList();
        recorded.Should().HaveCount(16);

        foreach (var line in recorded)
        {
            while (game.TickCount < int.Parse(line["pass"], CultureInfo.InvariantCulture))
            {
                game.Tick();
            }

            // The fields of a player in "in" are the land, the weight of the buildings, the strength, and the morale.
            var land = line["in"].Split(';').Select(block => string.Join(',', block.Split(',')[..3]));
            var players = Enumerable.Range(0, Territory.Players).ToList();
            var counted = players.Select(player =>
                $"{game.OwnedNodes(player)},{game.Players.Weight[player]},{game.Players.Strength[player]}"
            );
            var shares = Enum.GetValues<StatisticsCategory>()
                .Select(category =>
                    string.Join(',', players.Select(player => game.Statistics.Share(player, category)))
                );

            $"{string.Join(';', counted)} {string.Join('/', shares)} {game.Winner ?? -1}"
                .Should()
                .Be(
                    $"{string.Join(';', land)} {line["shares"]} {line["winner"]}",
                    because: $"the counts, the shares, and the winner after pass {line["pass"]}"
                );
        }
    }

    static (EmulatorFixture.Scenario Scenario, Game Game) Started(string name)
    {
        var scenario = EmulatorFixture.Load(Recording).Single(candidate => candidate.Name == name);
        var parts = scenario.Command.Split(':');
        var game = GameFactory.Create(
            // The verb runs the original's own player setup, which wants castle defenders, so the program's tables stay as they are.
            new HistoryEditionRuleTables(TestProgram.OpenInstall()).Read(),
            RemovalGame.MapOf(parts),
            handsOutGoods: true,
            settlerSupply: true,
            setup: new GameStart { Players = [.. parts[3].Split(';').Select(Seat)] }
        );
        // The original's start takes the settler table's dummy, so its settlers stand one slot, and so one pass, later than in a game of the engine
        // (docs/rules/storehouse.md, "The engine's settler table has no dummy").
        ((SettlerTable)game.Settlers).Add(new Settler(new Jobless(), 0, 0, 0, 0, new RawState { StateCode = 0 }));

        return (scenario, game);
    }

    // START/LEVEL/INTELLIGENCE/RATE of a seat: the start byte 12 is a person, a lower one a computer player's character.
    static PlayerSetup Seat(string seat, int player)
    {
        var values = seat.Split('/').Select(value => byte.Parse(value, CultureInfo.InvariantCulture)).ToArray();

        return new PlayerSetup
        {
            Player = player,
            Computer =
                values[0] == 12
                    ? null
                    : new ComputerPlayer
                    {
                        Character = new Character { Value = values[0] },
                        Intelligence = new Intelligence { Value = values[2] },
                    },
            StockLevel = values[1],
            SettlerRate = values[3],
        };
    }
}
