using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Import.ContentSet;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

// Every layouts/*.jsonc of the repository reads and applies to a game without a refusal, under the basic content set's rules at
// the start stock level its seed draws: the conditions a play run loads it in. A file that does not load fails the test and
// names the file and the entry.
[TestClass]
public sealed class CheckedInLayoutsTests
{
    // The first problem of a layout's text, or null when it reads and every entry applies.
    static string? Problem(string text, string file, RuleTables? tables = null)
    {
        var read = Layout.Read(text, file);
        if (read.Layout is null)
        {
            return string.Join("; ", read.Problems);
        }

        if (tables is null)
        {
            return read.Layout.Apply(LayoutGames.NewGame(read.Layout));
        }

        // The game as the launch builds it: the start stock level and the settler rate the layout's seed draws, and the passes
        // of a played game.
        return
            LayoutLoad.Start(
                read.Layout,
                tables,
                read.Layout.BuildMap(),
                StartStock.LevelOf(read.Layout.Seed),
                StartStock.SettlerRateOf(read.Layout.Seed),
                [],
                out _,
                out var message
            ) == 0
            ? null
            : message;
    }

    // The layouts that name a building type only the basic set adds: the made-up tables and the History Edition's tables refuse them.
    static readonly string[] BasicOnly = ["charcoal-burner.jsonc"];

    static string[] Files(bool basic) =>
        [
            .. Directory
                .GetFiles(LayoutFiles.Folder(), "*.jsonc")
                .Where(file => basic || !BasicOnly.Contains(Path.GetFileName(file))),
        ];

    [TestMethod]
    public void EveryLayoutOfTheRepositoryLoadsAndApplies()
    {
        var files = Files(basic: false);
        (files.Length >= 2).Should().BeTrue(because: "layouts/ holds the woodcutter and carrier layouts");

        var problems = files.Select(file => Problem(File.ReadAllText(file), Path.GetFileName(file))).OfType<string>();

        string.Join("\n", problems).Should().Be("");
    }

    // Every layout applies under the tables of one content set; the problems name each file that a set refuses.
    static string ProblemsUnder(RuleTables tables, bool basic = false) =>
        string.Join(
            "\n",
            Files(basic)
                .Select(file => Problem(File.ReadAllText(file), Path.GetFileName(file), tables))
                .OfType<string>()
        );

    [TestMethod]
    public void EveryLayoutOfTheRepositoryAppliesUnderTheBasicSet()
    {
        var basic = Path.Combine(Path.GetDirectoryName(LayoutFiles.Folder())!, "content", "basic");

        ProblemsUnder(new OpenSettlersRuleTables(basic).Read(), basic: true).Should().Be("");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void EveryLayoutOfTheRepositoryAppliesUnderTheHistoryEditionTables()
    {
        ProblemsUnder(TestProgram.Tables()).Should().Be("");
    }

    [TestMethod]
    public void TheForesterPlayScriptReadsWithoutAProblem()
    {
        var path = Path.Combine(Path.GetDirectoryName(LayoutFiles.Folder())!, "play", "forester.play");

        var script = OpenSettlers.MapView.PlayRuns.PlayScript.Parse(File.ReadAllText(path), "play/forester.play");

        string.Join("\n", script.Problems).Should().Be("");
    }

    [TestMethod]
    public void TheFarmPlayScriptReadsWithoutAProblem()
    {
        var path = Path.Combine(Path.GetDirectoryName(LayoutFiles.Folder())!, "play", "farm.play");

        var script = OpenSettlers.MapView.PlayRuns.PlayScript.Parse(File.ReadAllText(path), "play/farm.play");

        string.Join("\n", script.Problems).Should().Be("");
    }

    [TestMethod]
    public void ALayoutThatDoesNotLoadIsAProblemNamingTheFile()
    {
        Problem("{ \"size\": 1 }", "broken.jsonc")!.StartsWith("broken.jsonc: ").Should().BeTrue();
    }

    [TestMethod]
    public void ALayoutWhoseEntryTheGameRefusesIsAProblemNamingTheFileAndEntry()
    {
        var text = LayoutText.Text(
            extra: "\n\"castle\": {\"x\": 10, \"y\": 10}, \"buildings\": [{\"x\": 0, \"y\": 0}]"
        );

        Problem(text, "refused.jsonc")!.StartsWith("refused.jsonc: buildings[0]: ").Should().BeTrue();
    }
}
