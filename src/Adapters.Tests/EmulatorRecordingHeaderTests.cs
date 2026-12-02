using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The header rule of docs/agents/verification.md, "Emulator recordings": a scenario header is a "# <name> <command>" line whose command is
// one tools/GhidraDump/emulate.py takes, and EmulatorFixture reads every "# " line whose second token holds a colon before any space as
// one. A preamble line that takes that form becomes a scenario with no lines, and a header with a mistyped verb replays nothing real.
[TestClass]
public sealed class EmulatorRecordingHeaderTests
{
    // The verbs of EmulateMapStart.java's command switch, the commands emulate.py passes on.
    static readonly string[] Verbs =
    [
        "rng",
        "steps",
        "parse",
        "show",
        "mask",
        "gen",
        "site",
        "castle",
        "territory",
        "flag",
        "flagput",
        "road",
        "roaddraw",
        "worker",
        "wood",
        "goods",
        "carrier",
        "draw",
        "home",
        "remove",
        "construct",
        "mine",
        "supply",
        "stockrows",
        "peek",
        "opponents",
        "tables",
    ];

    // The recordings that tests read through EmulatorFixture.Load.
    static readonly string[] Recordings =
    [
        "baker-materials.txt",
        "baker-removals.txt",
        "butcher-materials.txt",
        "butcher-removals.txt",
        "construction-builder.txt",
        "construction-digger.txt",
        "construction-materials.txt",
        "construction-removal.txt",
        "food-sites.txt",
        "geologist-walks.txt",
        "grain-split-farm.txt",
        "grain-split-settings.txt",
        "grain-split.txt",
        "mill-materials.txt",
        "mill-removals.txt",
        "mine-removals.txt",
        "mine-work.txt",
        "pig-materials.txt",
        "pig-removals.txt",
        "removals.txt",
        "saw-removals.txt",
        "smelter-removals.txt",
        "toolmaker-removals.txt",
        "weaponsmith-removals.txt",
    ];

    public static IEnumerable<object[]> Files => Recordings.Select(file => new object[] { file });

    [TestMethod]
    [DynamicData(nameof(Files))]
    public void EveryScenarioHeaderNamesAnEmulatorVerb(string file) =>
        Assert.IsEmpty(
            EmulatorFixture
                .Load(file)
                .Where(scenario => !Verbs.Contains(scenario.Command.Split(':')[0]))
                .Select(scenario => scenario.Name)
                .ToList()
        );

    [TestMethod]
    [DynamicData(nameof(Files))]
    public void NoScenarioIsEmpty(string file) =>
        Assert.IsEmpty(
            EmulatorFixture
                .Load(file)
                .Where(scenario => scenario.Lines.Count == 0)
                .Select(scenario => scenario.Name)
                .ToList()
        );
}
