using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// goal-choice.txt holds the output of the emulator verb choose (tools/GhidraDump/emulate.py, ADR 0008): the ring searches (0x478f2b) and the goal
// choice (Ai_ChooseGoal, 0x47619e) of the survey, run for a list of nodes with a goal mask. A scenario with a seed and a limit runs no search and
// fills the counter words from the verb's number generator. The test runs the same nodes through RingSearches and GoalChoice and compares the
// goal lists 0 to 25 byte for byte.
[TestClass]
public sealed class GoalChoiceTests
{
    const string Recording = "goal-choice.txt";

    public static IEnumerable<object[]> Cases => Load().Select(scenario => new object[] { scenario.Name });

    static List<EmulatorFixture.Scenario> Load() => EmulatorFixture.Load(Recording);

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    static string Bytes(GoalLists goals, int goal) =>
        string.Concat(
            Enumerable
                .Range(0, GoalLists.Entries)
                .Select(entry => goals[goal, entry])
                .Select(e =>
                    $"{e.Score & 0xff:X2}{e.Score >> 8:X2}{e.X & 0xff:X2}{e.X >> 8:X2}{e.Y & 0xff:X2}{e.Y >> 8:X2}"
                )
        );

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheGoalChoiceRecordsTheGoalListsTheOriginalRecords(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var siteClass = (SiteClass)int.Parse(arguments[3], CultureInfo.InvariantCulture);
        var player = int.Parse(arguments[5], CultureInfo.InvariantCulture);
        var mask = (uint)Hex(arguments[8]);
        var fields = arguments[9].Split(',').Select(Hex).ToArray();
        var (map, buildings) = RingSearchesTests.World(
            uint.Parse(arguments[6], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            empty: arguments[7] == "empty",
            ownedBy: arguments[7] == "own" ? player : null
        );
        var tables = MadeProgram
            .MadeTables(objectCounters: new ObjectCounterTable(Convert.FromHexString(scenario.Lines[0]["table"])))
            .WithCatalog(RingSearchesTests.Catalog());
        var searches = new RingSearches(map, buildings, tables);
        var counters = new OpponentCounters();
        var goals = new GoalLists();
        var state = new OpponentFields
        {
            Field368 = (ushort)fields[0],
            Field3ac = (ushort)fields[1],
            StartStock = (byte)fields[2],
        };
        var draws =
            arguments.Length > 10
                ? new RingSearchesTests.Draws(uint.Parse(arguments[10], NumberStyles.HexNumber))
                : null;

        foreach (var node in arguments[4].Split(';').Select(text => text.Split(',').Select(int.Parse).ToArray()))
        {
            if (draws is null)
            {
                searches.Run(counters, player, node[0], node[1], siteClass);
            }
            else
            {
                Fill(counters, draws, Hex(arguments[11]), arguments.Length > 12 ? arguments[12] : "");
            }

            GoalChoice.Run(counters, state, goals, mask, node[0], node[1]);
        }

        for (var array = 0; array < OpponentCounters.Arrays; array++)
        {
            Enumerable
                .Range(0, OpponentCounters.ArrayWords)
                .Select(word => (int)counters[array, word])
                .Should()
                .Equal(scenario.Lines[0][$"a{array}"].Split(',').Select(Hex), because: $"array {array}");
        }

        for (var goal = 0; goal <= 25; goal++)
        {
            Bytes(goals, goal).Should().Be(scenario.Lines[0][$"g{goal}"], because: $"goal {goal}");
        }

        for (var goal = GoalLists.FirstAttack; goal <= GoalLists.LastAttack; goal++)
        {
            Bytes(goals, goal).Should().Be(new string('0', 96), because: $"goal {goal} is no goal of the choice");
        }
    }

    // The verb's fill of the counters: each of the 176 words is a draw mod the limit, then each SET (array.offset=value, hexadecimal) is put.
    static void Fill(OpponentCounters counters, RingSearchesTests.Draws draws, int limit, string sets)
    {
        for (var at = 0; at < OpponentCounters.Arrays * OpponentCounters.ArrayWords; at++)
        {
            counters.Set(
                at / OpponentCounters.ArrayWords,
                at % OpponentCounters.ArrayWords,
                (ushort)(draws.Next() % limit)
            );
        }

        foreach (var set in sets.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = set.Split('.', '=');
            counters.Set(Hex(parts[0]), Hex(parts[1]) / 2, (ushort)Hex(parts[2]));
        }
    }

    [TestMethod]
    public void ABuildingTypeWithNoOriginalCodeNeverEntersAGoalList()
    {
        var withCode = Enumerable.Range(1, 24).Select(code => Entry($"coded-{code}", code, code)).ToArray();
        var codeless = new BuildingType { Name = "windmill-of-the-set" };
        var catalog = new ContentCatalog([], [.. withCode, Entry(codeless.Name, null, 30)], []);
        var tables = MadeProgram.MadeTables().WithCatalog(catalog);
        var counters = new OpponentCounters();
        var draws = new RingSearchesTests.Draws(0x4d2);
        Fill(counters, draws, 200, "");
        var goals = new GoalLists();

        GoalChoice.Run(counters, new OpponentFields(), goals, 0x3ffffff, 7, 9);

        GoalLists.GoalOf(codeless, tables).Should().BeNull();
        var goalsWithEntries = Enumerable
            .Range(0, GoalLists.Goals)
            .Where(goal => Enumerable.Range(0, GoalLists.Entries).Any(entry => goals[goal, entry].Score != 0))
            .ToArray();
        goalsWithEntries.Should().NotBeEmpty();
        goalsWithEntries
            .Where(goal => goal is >= 1 and <= 24)
            .Should()
            .OnlyContain(goal => catalog.Buildings.Any(entry => entry.OriginalCode == goal));
        goalsWithEntries.Should().OnlyContain(goal => goal <= 25);
    }

    static BuildingEntry Entry(string name, int? code, int rank) =>
        new()
        {
            Name = name,
            OriginalCode = code,
            TieRank = rank,
            Size = BuildingSize.None,
            Needs = new BuildingNeeds { Planks = 0, Stones = 0 },
            StandingDoor = 0,
            ConstructingDoor = 0,
            EarlyBlowStep = 0,
            LateBlowStep = 0,
            SecondFigure = false,
            IsStorage = false,
        };
}
