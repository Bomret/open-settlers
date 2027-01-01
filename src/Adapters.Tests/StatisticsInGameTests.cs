using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests;

// The lines of statistics-games.txt are the output of the emulator verbs remove and mine with the setting stats=on (ADR 0008): games with one worker each,
// whose passes end with the original's statistics routine 0x425cb9. The engine plays the same games, and its statistics must hold what the original's do at
// each pass the routine recorded something in (docs/rules/statistics.md).
[TestClass]
[TestCategory(Needs.Install)]
public sealed class StatisticsInGameTests
{
    const string Recording = "statistics-games.txt";

    public static IEnumerable<object[]> Cases =>
        EmulatorFixture.Load(Recording).Select(scenario => new object[] { scenario.Name });

    // Plays the scenario's game and calls back after each pass a line lists.
    static void Play(string name, Action<Game, Dictionary<string, string>> afterPass)
    {
        var scenario = EmulatorFixture.Load(Recording).Single(candidate => candidate.Name == name);
        // VERB:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS[:PUTS[:SETS]][:castle-off@PASS], the last part for the emulator alone
        // (docs/rules/pig-farming.md).
        var command = scenario.Command.Split('#');
        var parts = command[0]
            .Split(':')
            .Where(part => !part.StartsWith("castle-off@", StringComparison.Ordinal))
            .ToArray();
        var game = RemovalGame.Started(
            parts,
            RemovalGame.MapOf(parts),
            handsOutGoods: parts[0] == "mine",
            settlerDummy: command.Contains("dummy=settler")
        );
        var puts = Numbers(parts, 11);
        var sets = Numbers(parts, 12);
        foreach (var line in scenario.Lines)
        {
            while (game.TickCount < int.Parse(line["pass"], CultureInfo.InvariantCulture))
            {
                // PUTS are PASS,FLAG,PLACE,GOOD,DESTINATION, with the original's flag slots, which start at 1.
                foreach (var put in puts.Where(put => put[0] == game.TickCount))
                {
                    game.LayGood(put[1] - 1, put[2], TestCatalog.GoodOf(put[3]));
                }

                // SETS are PASS,X,Y,CODE, an object code, or d@PASS,X,Y,BYTE, a deposit byte.
                foreach (var set in sets.Where(set => set[0] == game.TickCount))
                {
                    ref var node = ref game.Map.At(set[1], set[2]);
                    if (parts[0] == "mine")
                    {
                        node.LakeDetail = set[3];
                    }
                    else
                    {
                        node.Object = new MapObject { Code = (byte)set[3] };
                    }
                }

                game.Tick();
            }

            afterPass(game, line);
        }
    }

    static List<int[]> Numbers(string[] parts, int index) =>
        parts.Length > index && parts[index].Length > 0
            ? [.. parts[index].Replace("d@", "").Split(';').Select(text => text.Split(',').Select(int.Parse).ToArray())]
            : [];

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheSharesAndTheWinnerOfAGameAreTheOriginals(string name) =>
        Play(
            name,
            (game, line) =>
            {
                var when = $"{name}: after pass {line["pass"]}";
                var block = line["in"].Split(';')[0].Split(',');
                $"{game.OwnedNodes(0)},{game.Players.Strength[0]}"
                    .Should()
                    .Be($"{block[0]},{block[2]}", because: $"{when}: the land and the strength");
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
                                            .Select(player => game.Statistics.Share(player, category))
                                    )
                                )
                        )
                        .Should()
                        .Be(line["shares"], because: $"{when}: the shares");
                }

                $"{game.Winner}"
                    .Should()
                    .Be(
                        line["winner"],
                        because: $"{when}: the first player has won a game without another from its start"
                    );
            }
        );

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void EachWorkerCountsTheGoodHeMakesWhenTheOriginalCountsIt(string name) =>
        Play(
            name,
            (game, line) =>
            {
                // A pass that ran the goods turn lists the counts from before it as made and the entries it wrote as produced.
                var counted = line.TryGetValue("produced", out var produced)
                    ? Counts((player, good) => game.Statistics.Production(player, good)[^1])
                    : Counts((player, good) => game.Statistics.State().Made[good][player]);

                counted
                    .Should()
                    .Be(produced ?? line["made"], because: $"{name}: the goods made up to pass {line["pass"]}");
            }
        );

    // The counts above 0 as the recording lists them, player.good.count, or - for none.
    static string Counts(Func<int, Good, byte> count)
    {
        var counts = Enumerable
            .Range(0, Territory.Players)
            .SelectMany(player =>
                Enumerable
                    .Range(1, TestCatalog.Names.Length)
                    .Select(code => (player, code, count: count(player, TestCatalog.GoodOf(code))))
            )
            .Where(entry => entry.count > 0)
            .Select(entry => $"{entry.player}.{entry.code}.{entry.count}")
            .ToList();

        return counts.Count == 0 ? "-" : string.Join(';', counts);
    }
}
