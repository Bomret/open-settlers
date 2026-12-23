using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// docs/agents/CODING_PATTERNS.md, "Feature folders": the two lists name the folders of the sorted projects. The lists are
// compared with the tracked files, so an empty leftover, bin, and obj are no folders here.
[TestClass]
public sealed class FeatureFoldersTests
{
    static readonly string[] SimulationProjects =
    [
        "src/Domain",
        "src/Domain.Tests",
        "src/Application",
        "src/Application.Tests",
        "src/Adapters.Tests",
    ];

    static readonly string[] ViewProjects = ["src/MapView", "src/MapView.Tests"];

    // The tests of the History Edition source mirror the folders of their library, which no list names.
    const string ImportSource = "src/Import.HistoryEdition";
    const string ImportSourceTests = "src/Import.HistoryEdition.Tests";

    static readonly string[] Guide =
    [
        "## Feature folders",
        "### Game features",
        "- `Goods`: goods",
        "### View folders",
        "- `Input`: clicks",
        "## Job modules",
    ];

    static readonly string[] SortedFiles =
    [
        "src/Domain/Goods/Good.cs",
        "src/Domain/Root.cs",
        "src/MapView/Input/Click.cs",
        "src/Import.HistoryEdition/Tables/Table.cs",
        "src/Import.HistoryEdition.Tests/Tables/TableTests.cs",
    ];

    [TestMethod]
    public void TheSortedProjectsHoldTheDocumentedFoldersAndNoOther()
    {
        var root = PythonTool.RepoRoot();
        var tracked = RepositoryContentTests.TrackedFiles(root);

        // A renamed project would otherwise hold no folder to judge.
        foreach (var project in SimulationProjects.Concat(ViewProjects).Append(ImportSource).Append(ImportSourceTests))
        {
            tracked.Should().Contain(file => file.StartsWith(project + "/", StringComparison.Ordinal));
        }

        var offences = Offences(File.ReadAllLines(Path.Combine(root, "docs", "agents", "CODING_PATTERNS.md")), tracked);

        offences.Should().BeEmpty(because: string.Join(Environment.NewLine, offences));
    }

    [TestMethod]
    public void AFolderItsListDoesNotNameIsNamed()
    {
        string[] planted =
        [
            "src/Domain/Planted/Deeper/File.cs",
            "src/Application.Tests/Input/recording.txt",
            "src/MapView.Tests/Goods/ClickTests.cs",
        ];

        Offences(Guide, [.. SortedFiles, .. planted])
            .Should()
            .Equal(
                "src/Domain/Planted: not in the list \"Game features\"",
                "src/Application.Tests/Input: not in the list \"Game features\"",
                "src/MapView.Tests/Goods: not in the list \"View folders\""
            );
    }

    [TestMethod]
    public void AListedFolderThatNoProjectHoldsIsNamed()
    {
        string[] guide =
        [
            "## Feature folders",
            "### Game features",
            "- `Goods`: goods",
            "- `Planted`: planted",
            "### View folders",
            "- `Input`: clicks",
            "- `Goods`: a view folder that only the simulation holds",
        ];

        Offences(guide, SortedFiles)
            .Should()
            .Equal(
                "Planted: in the list \"Game features\", in no project",
                "Goods: in the list \"View folders\", in no project"
            );
    }

    [TestMethod]
    public void AHistoryEditionTestFolderItsLibraryLacksIsNamed()
    {
        Offences(Guide, [.. SortedFiles, "src/Import.HistoryEdition.Tests/Goods/GoodTests.cs"])
            .Should()
            .Equal("src/Import.HistoryEdition.Tests/Goods: no folder of src/Import.HistoryEdition");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("## Feature folders\n### Game features\n- Goods: goods\n### View folders\n- `Input`: clicks")]
    [DataRow("## Feature folders\n### Game features\n- `Goods`: goods")]
    [DataRow("## Feature folders\n## Other\n### Game features\n- `Goods`: goods\n### View folders\n- `Input`: clicks")]
    public void AGuideWithoutAReadableFeatureListFailsWithAMessageOfItsOwn(string guide)
    {
        FluentActions
            .Invoking(() => Offences(guide.Split('\n'), SortedFiles))
            .Should()
            .ThrowExactly<AssertFailedException>()
            .Which.Message.Should()
            .Contain("docs/agents/CODING_PATTERNS.md holds no list");
    }

    // One line per folder that lies in a project whose list does not name it, per name of a list that no project of that
    // list holds, and per folder of the History Edition tests that their library lacks.
    static string[] Offences(string[] guide, IReadOnlyCollection<string> tracked) =>
        [
            .. Offences("Game features", ListedFolders(guide, "Game features"), SimulationProjects, tracked),
            .. Offences("View folders", ListedFolders(guide, "View folders"), ViewProjects, tracked),
            .. Folders(ImportSourceTests, tracked)
                .Except(Folders(ImportSource, tracked))
                .Select(folder => $"{ImportSourceTests}/{folder}: no folder of {ImportSource}"),
        ];

    static IEnumerable<string> Offences(
        string list,
        string[] listed,
        string[] projects,
        IReadOnlyCollection<string> tracked
    )
    {
        var held = projects
            .SelectMany(project => Folders(project, tracked).Select(folder => (Project: project, Folder: folder)))
            .ToList();

        return held.Where(entry => !listed.Contains(entry.Folder))
            .Select(entry => $"{entry.Project}/{entry.Folder}: not in the list \"{list}\"")
            .Concat(
                listed
                    .Except(held.Select(entry => entry.Folder))
                    .Select(folder => $"{folder}: in the list \"{list}\", in no project")
            );
    }

    // The top-level folders of a project that hold a tracked file.
    static IEnumerable<string> Folders(string project, IReadOnlyCollection<string> tracked) =>
        tracked
            .Where(file => file.StartsWith(project + "/", StringComparison.Ordinal))
            .Select(file => file[(project.Length + 1)..].Split('/'))
            .Where(parts => parts.Length > 1)
            .Select(parts => parts[0])
            .Distinct();

    // The names of one list under "## Feature folders", each an item "- `Name`: ...".
    static string[] ListedFolders(string[] guide, string list)
    {
        string[] names =
        [
            .. guide
                .SkipWhile(line => line != "## Feature folders")
                .Skip(1)
                .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
                .SkipWhile(line => line != $"### {list}")
                .Skip(1)
                .TakeWhile(line => !line.StartsWith('#'))
                .Select(line => Regex.Match(line, "^- `(\\w+)`:"))
                .Where(match => match.Success)
                .Select(match => match.Groups[1].Value),
        ];

        if (names.Length == 0)
        {
            Assert.Fail(
                $"docs/agents/CODING_PATTERNS.md holds no list to read: no \"- `Name`:\" item under \"### {list}\" of "
                    + "\"## Feature folders\""
            );
        }

        return names;
    }
}
