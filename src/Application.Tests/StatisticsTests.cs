using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The statistics and the winner (docs/rules/statistics.md) against the lines of statistics.txt, the output of the emulator verb stats (ADR 0008): the
// original's routine 0x425cb9 on player blocks the verb wrote. The engine gets the same blocks in the same passes.
[TestClass]
public sealed class StatisticsTests
{
    const string Recording = "statistics.txt";

    public static IEnumerable<object[]> Cases =>
        EmulatorFixture.Load(Recording).Select(scenario => new object[] { scenario.Name });

    static EmulatorFixture.Scenario Scenario(string name) =>
        EmulatorFixture.Load(Recording).Single(candidate => candidate.Name == name);

    // The blocks, the land, and the clock of a game with the statistics that read them.
    sealed class World
    {
        readonly uint[] _land = new uint[Territory.Players];
        readonly GameClock _clock = new();

        public World(bool opponents = true)
        {
            Players = new PlayerBlocks(
                new Dictionary<MilitarySetting, int>(),
                new GameStart
                {
                    Players =
                    [
                        .. Enumerable.Range(0, opponents ? 4 : 1).Select(player => new PlayerSetup { Player = player }),
                    ],
                }
            );
            Statistics = new Statistics(
                Players,
                player => (int)_land[player],
                _clock,
                TestCatalog.Default.Goods.Select(entry => new Good { Name = entry.Name })
            );
        }

        public PlayerBlocks Players { get; }

        public Statistics Statistics { get; }

        public int Pass { get; private set; }

        public void Set(int player, uint land = 0, uint buildings = 0, int strength = 0, int morale = 4096)
        {
            _land[player] = land;
            Players.Weight[player] = buildings;
            Players.Strength[player] = strength;
            Players.Morale[player] = new Morale { Value = morale };
        }

        public void RunTo(int pass)
        {
            for (; Pass < pass; Pass++)
            {
                _clock.Advance();
                Statistics.Record();
            }
        }
    }

    static IEnumerable<(int Pass, Dictionary<string, string> Line)> PassLines(EmulatorFixture.Scenario scenario) =>
        scenario
            .Lines.Where(line => line.ContainsKey("pass"))
            .Select(line => (int.Parse(line["pass"], CultureInfo.InvariantCulture), line));

    // Runs the scenario to its end, with the blocks of each line before its pass, and calls back after each line's pass.
    static World Play(EmulatorFixture.Scenario scenario, Action<World, Dictionary<string, string>> afterPass)
    {
        var parts = scenario.Command.Split(':');
        var world = new World(opponents: parts[2] != "0");
        foreach (var (pass, line) in PassLines(scenario))
        {
            world.RunTo(pass - 1);
            foreach (var (block, player) in line["in"].Split(';').Select((text, player) => (text.Split(','), player)))
            {
                world.Set(
                    player,
                    uint.Parse(block[0], CultureInfo.InvariantCulture),
                    uint.Parse(block[1], CultureInfo.InvariantCulture),
                    int.Parse(block[2], CultureInfo.InvariantCulture),
                    int.Parse(block[3], CultureInfo.InvariantCulture)
                );
            }

            if (line.ContainsKey("produced"))
            {
                // The counters before a goods turn hold what was made since the turn before it.
                foreach (
                    var made in line["made"]
                        .Split(';')
                        .Where(text => text != "-")
                        .Select(text => text.Split('.').Select(int.Parse).ToArray())
                )
                {
                    for (var count = 0; count < made[2]; count++)
                    {
                        world.Statistics.CountMade(made[0], TestCatalog.GoodOf(made[1]));
                    }
                }
            }

            world.RunTo(pass);
            afterPass(world, line);
        }

        world.RunTo(int.Parse(parts[1], CultureInfo.InvariantCulture));

        return world;
    }

    // The ring of the original, whose newest entry is at the position, as the engine hands it out: the oldest entry first.
    static byte[] OldestFirst(string bytes, int position, int length)
    {
        var ring = new byte[length];
        Convert.FromHexString(bytes).CopyTo(ring, 0);

        return [.. ring[(position + 1)..], .. ring[..(position + 1)]];
    }

    // The recorded rings of one kind by their key, and the positions of the newest entries after the last pass.
    static (Dictionary<string, string> Rings, int[] At) Rings(EmulatorFixture.Scenario scenario, string kind) =>
        (
            scenario
                .Lines.Where(line => line.ContainsKey(kind) && line.ContainsKey("ring"))
                .ToDictionary(line => line["ring"], line => line["bytes"]),
            [.. PassLines(scenario).Last().Line["at"].Split(',').Select(int.Parse)]
        );

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheSharesAndTheirRingsHoldTheOriginalsValues(string name)
    {
        var scenario = Scenario(name);

        var world = Play(
            scenario,
            (world, line) =>
            {
                if (line["shares"] != "-")
                {
                    string.Join(
                            '/',
                            Enum.GetValues<StatisticsCategory>()
                                .Select(category =>
                                    string.Join(
                                        ',',
                                        Enumerable
                                            .Range(0, Territory.Players)
                                            .Select(player => world.Statistics.Share(player, category))
                                    )
                                )
                        )
                        .Should()
                        .Be(line["shares"], because: $"{name}: the shares after pass {line["pass"]}");
                }
            }
        );

        var (rings, at) = Rings(scenario, "shares");
        foreach (var player in Enumerable.Range(0, Territory.Players))
        {
            foreach (var category in Enum.GetValues<StatisticsCategory>())
            {
                foreach (var spacing in Enum.GetValues<StatisticsSpacing>())
                {
                    world
                        .Statistics.Shares(player, category, spacing)
                        .Should()
                        .Equal(
                            OldestFirst(
                                rings.GetValueOrDefault($"{player},{(int)category},{(int)spacing}", ""),
                                at[(int)spacing],
                                Statistics.ShareEntries
                            ),
                            because: $"{name}: player {player}'s ring {category} {spacing}"
                        );
                }
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheWinnerIsDeclaredAtTheOriginalsCheckAndStays(string name)
    {
        var scenario = Scenario(name);
        var declaredAt = new List<string>();
        int? before = null;

        Play(
            scenario,
            (world, line) =>
            {
                (world.Statistics.Winner ?? -1)
                    .ToString(CultureInfo.InvariantCulture)
                    .Should()
                    .Be(line["winner"], because: $"{name}: the winner after pass {line["pass"]}");
                if (world.Statistics.Winner != before)
                {
                    declaredAt.Add(line["pass"]);
                    before = world.Statistics.Winner;
                }
            }
        );

        declaredAt
            .Should()
            .Equal(
                PassLines(scenario)
                    .Where(entry => entry.Line["winner"] != "-1")
                    .Take(1)
                    .Select(entry => entry.Line["pass"])
            );
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheGoodsMadeMoveIntoTheRingsEveryMinuteAsTheOriginalsDo(string name)
    {
        var scenario = Scenario(name);

        var world = Play(scenario, (_, _) => { });

        var (rings, at) = Rings(scenario, "goods");
        foreach (var player in Enumerable.Range(0, Territory.Players))
        {
            for (var code = 1; code <= TestCatalog.Names.Length; code++)
            {
                world
                    .Statistics.Production(player, TestCatalog.GoodOf(code))
                    .Should()
                    .Equal(
                        OldestFirst(
                            rings.GetValueOrDefault($"{player},{code}", ""),
                            at[^1],
                            Statistics.ProductionEntries
                        ),
                        because: $"{name}: player {player}'s ring of the good {code}"
                    );
            }
        }
    }

    [TestMethod]
    public void TheCountOfAGoodMadeStaysAt255UntilTheNextGoodsTurnAndStartsAgainAt0()
    {
        var world = new World();
        for (var made = 0; made < 300; made++)
        {
            world.Statistics.CountMade(1, Good.Plank);
        }

        world.RunTo(750);
        world.Statistics.CountMade(1, Good.Plank);
        world.RunTo(1500);

        world.Statistics.Production(1, Good.Plank).TakeLast(2).Should().Equal(255, 1);
        world.Statistics.Production(0, Good.Plank).Should().OnlyContain(count => count == 0);
    }
}
