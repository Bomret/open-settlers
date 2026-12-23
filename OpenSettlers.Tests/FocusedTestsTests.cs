using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The selection of tools/focused-tests.py, run with --list on a stand-in repository in a temporary folder. No case
// runs dotnet: the listing prints the selection, and a run that selects nothing exits before it starts dotnet.
[TestClass]
public sealed class FocusedTestsTests
{
    string _folder = "";

    [TestInitialize]
    public void Initialize()
    {
        _folder = Path.Combine(Path.GetTempPath(), "focused-tests-" + Guid.NewGuid().ToString("N"));
        Write("src/Domain/Hut.cs", "namespace D;\n// A class HutSite stands beside it.\npublic sealed class Hut { }\n");
        Write("src/Domain/HutSite.cs", "namespace D;\npublic sealed record struct HutSite(int X);\n");
        Write("src/Domain/Mill.cs", "namespace D;\npublic sealed class Mill { }\n");
        Write("tools/play-run.sh", "echo run\n");
        Write("content/open-settlers/manifest.json", "{}\n");
        Write("src/Domain.Tests/Needs.cs", "namespace OpenSettlers.Tests;\nstatic class Needs { }\n");
        Write("src/Domain.Tests/Huts.cs", "namespace OpenSettlers.Tests;\nstatic class Huts { Hut A; }\n");
        Test("HutTests", "new Hut();");
        Test("HutSiteTests", "new HutSite(1);");
        Test("HelperTests", "Huts.A;");
        Test("WrapperTests", "Run(\"tools/play-run.sh\");");
        Test("ContentTests", "Path.Combine(root, \"content\", \"open-settlers\");");
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_folder, true);

    void Write(string path, string text)
    {
        var full = Path.Combine(_folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    void Test(string name, string body, string project = "src/Domain.Tests") =>
        Write(
            $"{project}/{name}.cs",
            $"namespace OpenSettlers.Tests;\n[TestClass]\npublic sealed class {name}\n{{\n    void Case() {{ {body} }}\n}}\n"
        );

    ToolRun Run(params string[] arguments) =>
        PythonTool.Run(_folder, [PythonTool.InRepo("tools", "focused-tests.py"), .. arguments]);

    string[] List(params string[] paths)
    {
        var run = Run(["--list", .. paths]);
        run.Exit.Should().Be(0, because: run.Stderr);

        return run.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    static string[] Classes(params string[] names) => Array.ConvertAll(names, name => "OpenSettlers.Tests." + name);

    [TestMethod]
    public void AChangedTestFileSelectsItsOwnClass() =>
        List("src/Domain.Tests/HutSiteTests.cs").Should().Equal(Classes("HutSiteTests"));

    [TestMethod]
    public void ASourceFileSelectsTheClassesNamingItsTypesAsAWholeWord() =>
        List("src/Domain/HutSite.cs").Should().Equal(Classes("HutSiteTests"));

    // Hut.cs names HutSite after the word class in a comment, which declares nothing.
    [TestMethod]
    public void AHelperOfTheTestProjectThatNamesATypeAddsTheClassesUsingTheHelper() =>
        List("./src/Domain/Hut.cs").Should().Equal(Classes("HelperTests", "HutTests"));

    [TestMethod]
    public void ADeletedSourceFileStandsForTheTypeNamedAsTheFile()
    {
        File.Delete(Path.Combine(_folder, "src", "Domain", "HutSite.cs"));

        List("src/Domain/HutSite.cs").Should().Equal(Classes("HutSiteTests"));
    }

    [TestMethod]
    public void AnotherFileSelectsTheClassesNamingItsPath() =>
        List("tools/play-run.sh").Should().Equal(Classes("WrapperTests"));

    [TestMethod]
    public void AFileNoClassNamesSelectsTheClassesNamingItsFolderAsQuotedSegments() =>
        List("content/open-settlers/manifest.json").Should().Equal(Classes("ContentTests"));

    [TestMethod]
    [DataRow("mise.toml")]
    [DataRow("Directory.Build.props")]
    [DataRow("src/Domain/OpenSettlers.Domain.csproj")]
    [DataRow("src/Generators/Place.cs")]
    [DataRow("src/Domain.Tests/Needs.cs")]
    [DataRow("Directory.Packages.props")]
    public void ASharedFileSelectsTheWholeSuite(string path) => List("docs/notes.md", path).Should().Equal(["all"]);

    [TestMethod]
    public void AChangedTestFileInASubfolderSelectsItsOwnClass()
    {
        Test("DeepTests", "new Hut();", "src/Domain.Tests/Huts/Walks");

        List("src/Domain.Tests/Huts/Walks/DeepTests.cs").Should().Equal(Classes("DeepTests"));
    }

    [TestMethod]
    public void AHelperFileInASubfolderOfATestProjectSelectsTheWholeSuite()
    {
        Write("src/Domain.Tests/Huts/Walks/Paces.cs", "namespace OpenSettlers.Tests;\nstatic class Paces { }\n");
        Test("PaceTests", "Paces.A;");

        List("src/Domain.Tests/Huts/Walks/Paces.cs").Should().Equal(["all"]);

        Directory.Delete(Path.Combine(_folder, "src", "Domain.Tests", "Huts"), true);

        List("src/Domain.Tests/Huts/Walks/Paces.cs").Should().Equal(["all"]);
    }

    [TestMethod]
    [DataRow("src/Domain/Mill.cs")]
    [DataRow("./src/Domain/Mill.cs")]
    public void ASourceFileNoTestNamesSelectsTheWholeSuite(string path) => List(path).Should().Equal(["all"]);

    [TestMethod]
    public void ASourceFileNoTestNamesSelectsTheWholeSuiteByItsAbsolutePath() =>
        List(Path.Combine(_folder, "src", "Domain", "Mill.cs")).Should().Equal(["all"]);

    [TestMethod]
    public void ADeletedSourceFileNoTestNamesSelectsTheWholeSuite()
    {
        File.Delete(Path.Combine(_folder, "src", "Domain", "Mill.cs"));

        List("src/Domain/Mill.cs").Should().Equal(["all"]);
    }

    // The test project does not compile src/Viewer/.
    [TestMethod]
    public void AGodotOnlySourceFileNoTestNamesSelectsNothing() => List("src/Viewer/Panel.cs").Should().Equal([]);

    [TestMethod]
    [DataRow("docs/rules/notes.md")]
    [DataRow("NOTES.md")]
    public void AMarkdownFileNoTestNamesSelectsNothingWhereATestNamesItsFolder(string path)
    {
        Write(path, "# Notes\n");
        Test("RulesTests", "Path.Combine(root, \"docs\", \"rules\"); Path.Combine(root, \"docs/\");");

        List(path).Should().Equal([]);
    }

    [TestMethod]
    public void AMarkdownFileATestNamesSelectsThatTest()
    {
        Test("RulesTests", "Path.Combine(root, \"docs\", \"rules\", \"map-form.md\");");

        List("docs/rules/map-form.md").Should().Equal(Classes("RulesTests"));
    }

    [TestMethod]
    [DataRow("layouts/new.jsonc", "layouts")]
    [DataRow("play/new.play", "play")]
    public void ANewFileSelectsTheClassesNamingItsFolder(string path, string folder)
    {
        Test("ReadsEveryFileTests", $"Path.Combine(root, \"{folder}\");");

        List(path).Should().Equal(Classes("ReadsEveryFileTests"));
    }

    [TestMethod]
    [DataRow]
    [DataRow("--list")]
    public void NoPathRefusesWithAUsageLine(params string[] arguments)
    {
        var run = Run(arguments);

        run.Exit.Should().Be(2);
        run.Stdout.Should().Be("");
        run.Stderr.Should().StartWith("usage: ");
    }

    // Every test project of the repository takes part in the selection: a *.Tests folder at any depth.
    [TestMethod]
    [DataRow("OpenSettlers.Tests")]
    [DataRow("src/Import.Tests")]
    [DataRow("src/Import/Import.Tests")]
    [DataRow("src/Import/Deep/Import.Tests")]
    public void AChangedTestFileOfAnotherTestProjectSelectsItsClass(string project)
    {
        Test("ElsewhereTests", "new Hut();", project);

        List($"{project}/ElsewhereTests.cs").Should().Equal(Classes("ElsewhereTests"));
        List("src/Domain/Hut.cs").Should().Equal(Classes("ElsewhereTests", "HelperTests", "HutTests"));
    }

    [TestMethod]
    [DataRow("src/Testing/Rigs.cs")]
    [DataRow("src/Testing/Huts/Rigs.cs")]
    public void AHelperProjectFileNamingATypeSelectsTheClassesNamingTheHelper(string helper)
    {
        Write("src/Testing/OpenSettlers.Testing.csproj", "<Project />");
        Write(helper, "namespace OpenSettlers.Testing;\npublic static class Rigs { Hut A; }\n");
        Test("RigTests", "Rigs.A;");

        List("src/Domain/Hut.cs").Should().Equal(Classes("HelperTests", "HutTests", "RigTests"));
    }

    [TestMethod]
    public void AChangedRecordingInASubfolderSelectsTheClassesNamingItsBareFileName()
    {
        Write("src/Domain.Tests/Huts/Walks/hut-walks.txt", "# walk\n");
        Test("WalkTests", "Load(\"hut-walks.txt\");", "src/Domain.Tests/Huts/Walks");

        List("src/Domain.Tests/Huts/Walks/hut-walks.txt").Should().Equal(Classes("WalkTests"));
    }

    [TestMethod]
    public void ClassesListsAClassTwoFoldersDeepAndNothingFromBuildOrHiddenFolders()
    {
        Test("DeepTests", "new Hut();", "OpenSettlers.Tests/Huts/Walks");
        foreach (var folder in new[] { "bin/Debug", "obj", "Huts/obj", ".hidden" })
        {
            Test("BuiltTests", "new Hut();", $"OpenSettlers.Tests/{folder}");
        }

        var run = Run("--classes", "OpenSettlers.Tests");

        run.Exit.Should().Be(0, because: run.Stderr);
        run.Stdout.Should().Be("OpenSettlers.Tests.DeepTests\n");
    }

    [TestMethod]
    [DataRow("src/Domain.Tests/Huts/Inner.Tests")]
    [DataRow("src/Domain.Tests/Huts/Inner.Testing")]
    [DataRow("src/Domain.Tests/Huts/Tool")]
    public void AProjectNestedInATestProjectKeepsItsFilesToItself(string nested)
    {
        Write($"{nested}/Inner.csproj", "<Project />");
        Test("InnerTests", "new Hut();", nested);
        var run = Run("--classes");

        run.Exit.Should().Be(0, because: run.Stderr);
        var listed = run.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        listed
            .Count(name => name == "OpenSettlers.Tests.InnerTests")
            .Should()
            .Be(nested.EndsWith(".Tests", StringComparison.Ordinal) ? 1 : 0);
        Run("--classes", "src/Domain.Tests").Stdout.Should().NotContain("InnerTests");
    }

    // The nested helper project owns the file, so the test project around it does not count it as shared.
    [TestMethod]
    public void AHelperFileOfANestedHelperProjectSelectsByItsNames()
    {
        var helper = "src/Domain.Tests/Huts/Inner.Testing/Rigs.cs";
        Write(helper, "namespace OpenSettlers.Testing;\npublic static class Rigs { }\n");
        Test("RigTests", "Rigs.A;");

        List(helper).Should().Equal(Classes("RigTests"));
    }

    [TestMethod]
    public void ClassesWithAProjectNameOnlyTheClassesOfThatProject()
    {
        Test("ElsewhereTests", "new Hut();", "OpenSettlers.Tests");
        var run = Run("--classes", "OpenSettlers.Tests");

        run.Exit.Should().Be(0, because: run.Stderr);
        run.Stdout.Should().Be("OpenSettlers.Tests.ElsewhereTests\n");
    }

    // Run with a stand-in dotnet that prints its arguments: a selection runs each test project that holds a selected
    // class, and the whole suite runs the solution. A filter that selects no test of a project is no failure.
    ToolRun RunWithStandInDotnet(params string[] arguments)
    {
        var bin = PythonTool.StandIn(Path.Combine(_folder, "bin"), "dotnet", "echo \"dotnet $*\"\n");

        return PythonTool.RunOnPath(
            _folder,
            [PythonTool.InRepo("tools", "focused-tests.py"), .. arguments],
            [bin, "/bin", "/usr/bin"],
            null
        );
    }

    [TestMethod]
    public void ASelectionRunsEachTestProjectHoldingASelectedClass()
    {
        Test("ElsewhereTests", "new Hut();", "OpenSettlers.Tests");
        var run = RunWithStandInDotnet("src/Domain/HutSite.cs", "OpenSettlers.Tests/ElsewhereTests.cs");

        run.Exit.Should().Be(0, because: run.Stderr);
        run.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Should()
            .Equal([
                "dotnet test --project OpenSettlers.Tests --filter "
                    + "(ClassName=OpenSettlers.Tests.ElsewhereTests)&TestCategory!=Install&TestCategory!=Ghidra --ignore-exit-code 8",
                "dotnet test --project src/Domain.Tests --filter "
                    + "(ClassName=OpenSettlers.Tests.HutSiteTests)&TestCategory!=Install&TestCategory!=Ghidra --ignore-exit-code 8",
            ]);
    }

    // A class may be split across two test projects under one full name, as JobCatalogTests is.
    [TestMethod]
    public void AClassSplitAcrossTwoProjectsSelectsBothHalves()
    {
        Test("SplitTests", "new Hut();", "src/Domain.Tests");
        Test("SplitTests", "new Hut();", "src/Import.Tests");
        var run = RunWithStandInDotnet("src/Domain/Hut.cs");

        run.Exit.Should().Be(0, because: run.Stderr);
        var commands = run.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        commands
            .Should()
            .Contain(
                "dotnet test --project src/Domain.Tests --filter "
                    + "(ClassName=OpenSettlers.Tests.HelperTests|ClassName=OpenSettlers.Tests.HutTests|ClassName=OpenSettlers.Tests.SplitTests)"
                    + "&TestCategory!=Install&TestCategory!=Ghidra --ignore-exit-code 8"
            );
        commands
            .Should()
            .Contain(
                "dotnet test --project src/Import.Tests --filter "
                    + "(ClassName=OpenSettlers.Tests.SplitTests)&TestCategory!=Install&TestCategory!=Ghidra --ignore-exit-code 8"
            );
        List("src/Domain/Hut.cs").Should().Equal(Classes("HelperTests", "HutTests", "SplitTests"));
    }

    [TestMethod]
    public void AChangedTestFileOfASplitClassSelectsTheClassInBothProjects()
    {
        Test("SplitTests", "new Hut();", "src/Domain.Tests");
        Test("SplitTests", "new Hut();", "src/Import.Tests");
        var run = RunWithStandInDotnet("src/Import.Tests/SplitTests.cs");

        run.Exit.Should().Be(0, because: run.Stderr);
        run.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Should()
            .Equal([
                "dotnet test --project src/Domain.Tests --filter "
                    + "(ClassName=OpenSettlers.Tests.SplitTests)&TestCategory!=Install&TestCategory!=Ghidra --ignore-exit-code 8",
                "dotnet test --project src/Import.Tests --filter "
                    + "(ClassName=OpenSettlers.Tests.SplitTests)&TestCategory!=Install&TestCategory!=Ghidra --ignore-exit-code 8",
            ]);
    }

    // A failing project does not stop the later projects: every selected project runs, and the run fails.
    [TestMethod]
    public void AFailingTestProjectDoesNotStopTheLaterOnes()
    {
        Test("SplitTests", "new Hut();", "src/Domain.Tests");
        Test("SplitTests", "new Hut();", "src/Import.Tests");
        var bin = PythonTool.StandIn(Path.Combine(_folder, "bin"), "dotnet", "echo \"dotnet $*\"\nexit 1\n");

        var run = PythonTool.RunOnPath(
            _folder,
            [PythonTool.InRepo("tools", "focused-tests.py"), "src/Import.Tests/SplitTests.cs"],
            [bin, "/bin", "/usr/bin"],
            null
        );

        run.Exit.Should().Be(1);
        run.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length.Should().Be(2);
    }

    [TestMethod]
    public void TheWholeSuiteRunsTheSolution()
    {
        var run = RunWithStandInDotnet("mise.toml");

        run.Exit.Should().Be(0, because: run.Stderr);
        run.Stdout.Should()
            .Be(
                "dotnet test --solution OpenSettlers.slnx --filter TestCategory!=Install&TestCategory!=Ghidra --ignore-exit-code 8\n"
            );
    }

    // The selector run on this repository knows exactly the test classes of this assembly, by the names the test
    // host matches (ClassName=<Type.FullName>).
    [TestMethod]
    public void TheSelectorKnowsExactlyTheTestClassesOfTheAssembly()
    {
        var run = PythonTool.Run(
            PythonTool.RepoRoot(),
            [PythonTool.InRepo("tools", "focused-tests.py"), "--classes", "OpenSettlers.Tests"]
        );
        run.Exit.Should().Be(0, because: run.Stderr);
        var expected = typeof(FocusedTestsTests)
            .Assembly.GetTypes()
            .Where(type => type.GetCustomAttribute<TestClassAttribute>() is not null)
            .Select(type => type.FullName!)
            .Order(StringComparer.Ordinal)
            .ToArray();

        run.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Order(StringComparer.Ordinal)
            .ToArray()
            .Should()
            .Equal(expected);
    }

    [TestMethod]
    public void AChangeNamedOnlyInCommentsRunsNothingAndPasses()
    {
        Write("docs/notes.md", "# Notes\n");
        Test("CitingTests", "// docs/notes.md\n/* docs/notes.md */");

        var run = Run("docs/notes.md", "src/Viewer/Panel.cs");

        run.Exit.Should().Be(0, because: run.Stderr);
        run.Stdout.Should().Be("focused-tests: no unit-test class names a changed path; nothing to run\n");
    }
}
