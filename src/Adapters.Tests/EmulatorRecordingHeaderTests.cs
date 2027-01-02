using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The header rule of docs/agents/verification.md, "Emulator recordings": a scenario header is a "# <name> <command>" line whose command is
// one tools/GhidraDump/emulate.py takes, and EmulatorFixture reads every "# " line whose second token holds a colon before any space as
// one. A preamble line that takes that form becomes a scenario with no lines, and a header with a mistyped verb replays nothing real.
[TestClass]
public sealed partial class EmulatorRecordingHeaderTests
{
    // The recordings that tests read through EmulatorFixture.Load. morale-formula.txt is read by Domain.Tests, computer-phases.txt and
    // statistics.txt by Application.Tests, and computer-characters.txt by Import.HistoryEdition.Tests; this project links them in.
    static readonly string[] Recordings =
    [
        "attack-launches.txt",
        "baker-materials.txt",
        "baker-removals.txt",
        "boat-builder-emergency.txt",
        "boatman-removals.txt",
        "building-sites.txt",
        "butcher-materials.txt",
        "butcher-removals.txt",
        "computer-capture-list.txt",
        "computer-characters.txt",
        "computer-flag-roads.txt",
        "computer-phases.txt",
        "computer-roads.txt",
        "emergency-program.txt",
        "construction-boat-builder.txt",
        "construction-builder.txt",
        "construction-digger.txt",
        "construction-materials.txt",
        "construction-military.txt",
        "construction-mining.txt",
        "construction-removal.txt",
        "flag-goods.txt",
        "takein-roads.txt",
        "food-sites.txt",
        "free-game-opponents.txt",
        "geologist-walks.txt",
        "goal-choice.txt",
        "grain-split-farm.txt",
        "grain-split-settings.txt",
        "grain-split.txt",
        "keeper-carry-out.txt",
        "boatman-walks.txt",
        "land-road-walks.txt",
        "worker-request-ranks.txt",
        "military-capture.txt",
        "military-fight.txt",
        "military-gold.txt",
        "military-removals.txt",
        "military-sites.txt",
        "mill-materials.txt",
        "mill-removals.txt",
        "mine-removals.txt",
        "mine-work.txt",
        "morale-formula.txt",
        "one-step-roads.txt",
        "pig-materials.txt",
        "pig-removals.txt",
        "removals.txt",
        "ring-searches.txt",
        "road-splits.txt",
        "saw-removals.txt",
        "seeded-castles.txt",
        "settler-searches.txt",
        "slot-releases.txt",
        "smelter-removals.txt",
        "statistics-games.txt",
        "statistics.txt",
        "storage-searches.txt",
        "storage-switches.txt",
        "storehouse-stands.txt",
        "storehouse-supply.txt",
        "storehouse-takedowns.txt",
        "toolmaker-removals.txt",
        "boat-builder-removals.txt",
        "weaponsmith-removals.txt",
        "worker-tools.txt",
    ];

    // The verbs of the command switch of EmulateMapStart.java, the commands emulate.py passes on.
    static readonly string[] Verbs = ReadVerbs();

    public static IEnumerable<object[]> Files => Recordings.Select(file => new object[] { file });

    [TestMethod]
    public void TheVerbListIsNotEmpty() => Verbs.Should().NotBeEmpty();

    [TestMethod]
    [DynamicData(nameof(Files))]
    public void EveryScenarioHeaderNamesAnEmulatorVerb(string file) =>
        EmulatorFixture
            .Load(file)
            .Where(scenario => !Verbs.Contains(scenario.Command.Split(':')[0]))
            .Select(scenario => scenario.Name)
            .ToList()
            .Should()
            .BeEmpty();

    [TestMethod]
    [DynamicData(nameof(Files))]
    public void NoScenarioIsEmpty(string file) =>
        EmulatorFixture
            .Load(file)
            .Where(scenario => scenario.Lines.Count == 0)
            .Select(scenario => scenario.Name)
            .ToList()
            .Should()
            .BeEmpty();

    static string[] ReadVerbs()
    {
        var source = File.ReadAllText(PythonTool.InRepo("tools", "GhidraDump", "EmulateMapStart.java"));
        var start = source.IndexOf("case \"rng\"", System.StringComparison.Ordinal);
        var end = start < 0 ? -1 : source.IndexOf("case \"tables\"", start, System.StringComparison.Ordinal);
        return start < 0 || end < 0
            ? []
            : [.. VerbCase().Matches(source[start..end]).Select(match => match.Groups[1].Value), "tables"];
    }

    [GeneratedRegex("case \"([a-z]+)\" ->")]
    private static partial Regex VerbCase();
}
