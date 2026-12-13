using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// attack-scorers.txt holds the output of the emulator verb actions (tools/GhidraDump/emulate.py, ADR 0008): the ring searches and the nine attack scorers
// of Ai_RunActions (0x4754b0) run for a list of nodes on the map that RingSearchesTests builds. The test runs the same nodes through RingSearches and
// AttackScorers and compares the goal lists of the attack goals byte for byte.
[TestClass]
public sealed class AttackScorersTests
{
    const string Recording = "attack-scorers.txt";

    public static IEnumerable<object[]> Cases => Load().Select(scenario => new object[] { scenario.Name });

    static List<EmulatorFixture.Scenario> Load() => EmulatorFixture.Load(Recording);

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
    public void TheScorersRecordTheGoalListsTheOriginalRecords(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var player = int.Parse(arguments[5], CultureInfo.InvariantCulture);
        var (map, buildings) = RingSearchesTests.World(
            uint.Parse(arguments[6], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            empty: arguments.Length > 7
        );
        var tables = MadeProgram
            .MadeTables(objectCounters: new ObjectCounterTable(Convert.FromHexString(scenario.Lines[0]["table"])))
            .WithCatalog(RingSearchesTests.Catalog());
        var searches = new RingSearches(map, buildings, tables, RingSearchesTests.Fixture);
        var counters = new OpponentCounters();
        var goals = new GoalLists();

        foreach (var node in arguments[4].Split(';').Select(text => text.Split(',').Select(int.Parse).ToArray()))
        {
            searches.Run(counters, player, node[0], node[1], SiteClass.None);
            AttackScorers.Run(counters, goals, node[0], node[1]);
        }

        for (var goal = GoalLists.FirstAttack; goal <= GoalLists.LastAttack; goal++)
        {
            Bytes(goals, goal).Should().Be(scenario.Lines[0][$"g{goal}"], because: $"goal {goal}");
        }
    }
}
