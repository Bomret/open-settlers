using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The command line of the emulator verb draw (tools/GhidraDump/emulate.py, EmulateDraw.java): it exits non-zero and prints
// nothing, so no recording is written, where the install or its program is missing or is not the reference build, where a pass
// of a window draws no settler, or where the run reaches no window pass. A successful run prints the install line and the
// lines of the recording. The runs that need Ghidra and the install are inconclusive without them.
[TestClass]
public sealed class DrawVerbTests
{
    // The carrier game of the recordings (goods:, a log laid on the hut's flag before pass 5): the carrier is on its road at
    // pass 100, the first pass the view finds a settler in; no settler is out before pass 30.
    const string Game = "goods:1:1234,5678,9ABC:0:18,20:16,20:19,21,343:16,20,2:102:0::-1:5,0,7";

    // The wait of a run that may hang: a bound that regressed fails the case instead of blocking the test run.
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    // The bound of the hang tests. The steps before the hang finish at once in the stand-in. They are Ghidra's start
    // and the commands that end. The bound leaves each of them 3 s of slack, so a stalled host fails such a step only
    // past 3 s (#531). The bound plus end()'s wait of up to 10 s stays under Limit.
    const int HangBound = 3;

    static string _project = "";

    string _folder = "";

    // One Ghidra project for every run of the class that reaches the install: the first run imports the program, the others
    // run against the import. The Ghidra tests share one batch run in it.
    [ClassInitialize]
    public static void InitializeClass(TestContext _)
    {
        _project = NewFolder();
        _batch = new(() => Lines(Emulate(ReferenceInstall(), Commands, _project, realHeadless: true).Output));
    }

    [ClassCleanup]
    public static void CleanupClass() => Directory.Delete(_project, true);

    static string NewFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "draw-verb-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        return folder;
    }

    [TestInitialize]
    public void Initialize()
    {
        _folder = NewFolder();
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_folder, true);

    // realHeadless: the runs that reach the real Ghidra keep the host's path; the others see only the stand-in on the path.
    static (int Exit, string Output) Emulate(
        string game,
        string command,
        string? project = null,
        string? path = null,
        bool realHeadless = false
    ) => Emulate(game, [command], project, path, realHeadless);

    static (int Exit, string Output) Emulate(
        string game,
        string[] commands,
        string? project = null,
        string? path = null,
        bool realHeadless = false
    )
    {
        var run = EmulateRun(game, commands, project, path, realHeadless);

        return (run.Exit, run.Stdout);
    }

    static ToolRun EmulateRun(
        string game,
        string[] commands,
        string? project = null,
        string? path = null,
        bool realHeadless = false,
        TimeSpan? limit = null
    )
    {
        string[] projectArguments = project is null ? [] : ["--project", project];

        return PythonTool.Run(
            Path.GetTempPath(),
            [PythonTool.InRepo("tools", "GhidraDump", "emulate.py"), "--game", game, .. projectArguments, .. commands],
            path,
            realHeadless: realHeadless,
            limit: limit
        );
    }

    // Ghidra on the path and the reference install: the runs that reach the emulator need both.
    static string ReferenceInstall()
    {
        if (
            !(Environment.GetEnvironmentVariable("PATH") ?? "")
                .Split(Path.PathSeparator)
                .Any(dir => File.Exists(Path.Combine(dir, "analyzeHeadless")))
        )
        {
            Assert.Inconclusive("analyzeHeadless is not on the path");
        }

        return TestProgram.InstallRoot();
    }

    [TestMethod]
    public void ARunWithNoInstallExitsNonZeroAndPrintsNothing()
    {
        var (exit, output) = Emulate(Path.Combine(_folder, "missing"), $"draw:100-101:17,20:{Game}");

        exit.Should().NotBe(0);
        output.Should().Be("");
    }

    [TestMethod]
    public void ARunOnAnInstallWithNoProgramExitsNonZeroAndPrintsNothing()
    {
        var bin = PythonTool.StandInHeadless(Path.Combine(_folder, "bin"), "exit 0\n");

        var run = EmulateRun(_folder, [$"draw:100-101:17,20:{Game}"], path: bin);

        run.Exit.Should().NotBe(0);
        run.Stdout.Should().Be("");
        run.Stderr.Should().Contain("no Siedler1.exe in");
    }

    [TestMethod]
    public void ARunOnAProgramOfAnotherBuildExitsNonZeroAndPrintsNothing()
    {
        File.WriteAllText(Path.Combine(_folder, "Siedler1.exe"), "not the history edition");
        var bin = PythonTool.StandInHeadless(Path.Combine(_folder, "bin"), "exit 0\n");

        var run = EmulateRun(_folder, [$"draw:100-101:17,20:{Game}"], path: bin);

        run.Exit.Should().NotBe(0);
        run.Stdout.Should().Be("");
        run.Stderr.Should().Contain("is not the reference build");
    }

    // The commands of the Ghidra tests, run as one batch the first time a test that reaches the install asks for it.
    const string NoSettlerAtPass3 = $"draw:3-4:17,20:{Game}";
    const string BeyondTheLastPass = $"draw:500-501:17,20:{Game}";
    const string Reference = $"draw:100-101:17,20:{Game}";

    static readonly string[] Commands = [NoSettlerAtPass3, BeyondTheLastPass, Reference];

    // Started by the first test that reaches the install, at most once per class run.
    static Lazy<string[]> _batch = null!;

    // The command's result in the class's batch: whether it ended, and its lines under the install line.
    static (bool Ended, string[] Lines) BatchResult(string command)
    {
        ReferenceInstall();
        var lines = _batch.Value;
        var index = Array.IndexOf(Commands, command) + 1;
        var start = Array.FindIndex(lines, line => line.StartsWith($"EMU draw command={index} "));
        if (start < 0)
        {
            Assert.Fail($"the batch gave no result for {command}");
        }

        var rest = lines.Skip(start + 1).TakeWhile(line => !line.StartsWith("EMU draw command=")).ToArray();

        return (lines[start].EndsWith(" ended"), [lines[0], .. rest]);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    [TestCategory(Needs.Ghidra)]
    public void ARunWhoseWindowHoldsAPassWithNoSettlerDrawExitsNonZeroAndPrintsNothing()
    {
        var (ended, lines) = BatchResult(NoSettlerAtPass3);

        ended.Should().BeFalse(because: "no settler is out at pass 3");
        lines.Length.Should().Be(1, because: "no recording under the install line");
        BatchResult(Reference).Ended.Should().BeTrue(because: "the batch itself ran");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    [TestCategory(Needs.Ghidra)]
    public void ARunWhoseWindowsAreBeyondItsLastPassReachesNoDrawPathAndExitsNonZero()
    {
        var (ended, lines) = BatchResult(BeyondTheLastPass);

        ended.Should().BeFalse();
        lines.Length.Should().Be(1, because: "no recording under the install line");
        BatchResult(Reference).Ended.Should().BeTrue(because: "the batch itself ran");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    [TestCategory(Needs.Ghidra)]
    public void ARunOnTheReferenceInstallPrintsTheInstallLineAndOneLineForEachPassOfItsWindow()
    {
        var (ended, lines) = BatchResult(Reference);

        ended.Should().BeTrue();
        File.Exists(Path.Combine(_project, "program.sha256"))
            .Should()
            .BeTrue(because: "the first real run records the import (Ghidra's \"REPORT: Import succeeded\" line)");
        lines[0].Should().StartWith("EMU draw install=History Edition ");
        lines
            .Where(line => line.Contains(" pass="))
            .Select(line => string.Join(' ', line.Split(' ').Take(4)))
            .ToArray()
            .Should()
            .Equal(["EMU draw pass=100 clock=808", "EMU draw pass=101 clock=816"]);
        lines.All(line => !line.Contains(" pass=") || line.Contains(" d=")).Should().BeTrue();
        lines[^1].Should().StartWith("EMU draw end");
    }

    // A stand-in for analyzeHeadless that logs its arguments, makes the project file an import makes, and prints a line the
    // script's output filter keeps. Without Ghidra these runs show which program the project holds.
    string FakeHeadless()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("the stand-in is a shell script");
        }

        var bin = Path.Combine(_folder, "bin");
        Directory.CreateDirectory(bin);
        var script = Path.Combine(bin, "analyzeHeadless");
        var log = Path.Combine(_folder, "calls.log");
        File.WriteAllText(
            script,
            $"#!/bin/sh\necho \"$*\" >> \"{log}\"\nfor a in \"$@\"; do [ \"$a\" = -import ] && {{ touch \"$1/Emu.gpr\"; echo 'INFO  REPORT: Import succeeded (HeadlessAnalyzer)'; }}; done\necho 'EmulateMapStart.java> EMU ok'\necho 'EmulateMapStart.java> EMU command=1 ended'\n"
        );
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return bin;
    }

    string[] Calls() => File.ReadAllLines(Path.Combine(_folder, "calls.log"));

    string Install(string content)
    {
        var install = Path.Combine(_folder, "install");
        Directory.CreateDirectory(install);
        File.WriteAllText(Path.Combine(install, "Siedler1.exe"), content);

        return install;
    }

    [TestMethod]
    public void ARunWithoutAProjectImportsIntoATemporaryProjectAndDeletesIt()
    {
        var bin = FakeHeadless();

        var (exit, output) = Emulate(Install("a"), "rng:0000,0000,0000", path: bin);

        exit.Should().Be(0);
        output.Replace("\r", "").Should().Be("EMU ok\n");
        var call = Calls().Single();
        call.Should().Contain("-import");
        call.Should().Contain("-deleteProject");
    }

    [TestMethod]
    public void ASecondRunInAProjectRunsAgainstTheImportedProgram()
    {
        var bin = FakeHeadless();
        var install = Install("a");
        var project = Path.Combine(_folder, "project");

        var (firstExit, firstOutput) = Emulate(install, "rng:0000,0000,0000", project, bin);
        var (exit, output) = Emulate(install, "rng:0000,0000,0000", project, bin);

        firstExit.Should().Be(0);
        firstOutput.Replace("\r", "").Should().Be("EMU ok\n");
        exit.Should().Be(0);
        output.Replace("\r", "").Should().Be("EMU ok\n");
        var calls = Calls();
        calls.Length.Should().Be(2);
        calls[0].Should().Contain("-import");
        calls[1].Should().Contain("-process Siedler1.exe");
        calls[1].Contains("-import").Should().BeFalse();
        calls[1].Contains("-deleteProject").Should().BeFalse();
        calls[0].Contains("-deleteProject").Should().BeFalse();
    }

    [TestMethod]
    public void AProjectOfAnotherProgramIsImportedAgain()
    {
        var bin = FakeHeadless();
        var project = Path.Combine(_folder, "project");

        Emulate(Install("a"), "rng:0000,0000,0000", project, bin);
        Emulate(Install("b"), "rng:0000,0000,0000", project, bin);

        var calls = Calls();
        calls.Length.Should().Be(2);
        calls.All(call => call.Contains("-import") && !call.Contains("-process")).Should().BeTrue();
    }

    [TestMethod]
    public void AFirstRunInAFolderWithOtherFilesKeepsThem()
    {
        var bin = FakeHeadless();
        var project = Path.Combine(_folder, "project");
        Directory.CreateDirectory(project);
        var other = Path.Combine(project, "notes.txt");
        File.WriteAllText(other, "mine");

        Emulate(Install("a"), "rng:0000,0000,0000", project, bin);

        File.Exists(other).Should().BeTrue();
    }

    [TestMethod]
    public void AProjectWithTheMarkerButNoProjectFileIsImportedAgain()
    {
        var bin = FakeHeadless();
        var project = Path.Combine(_folder, "project");

        Emulate(Install("a"), "rng:0000,0000,0000", project, bin);
        File.Delete(Path.Combine(project, "Emu.gpr"));
        Emulate(Install("a"), "rng:0000,0000,0000", project, bin);

        var calls = Calls();
        calls.Length.Should().Be(2);
        calls.All(call => call.Contains("-import") && !call.Contains("-process")).Should().BeTrue();
    }

    // A stand-in for analyzeHeadless in a draw batch: it logs its arguments and, for each -postScript, prints the line Ghidra
    // opens a script run with, then a recording that ends, or, for a command holding "fail", a partial one that does not.
    // For a command holding "hang", it prints a partial recording and a line of Ghidra's log, then hangs in a foreground
    // grandchild that writes its pid to grandchild.pid, as launch.sh runs java. For a command holding "slow", it takes 4 s
    // before the recording that ends and 4 s after it. That is a long draw command followed by a slow script teardown.
    // Every other step ends at once. The bound of each case leaves it 3 s of slack (#531), so a stalled host does not
    // fail it.
    // With crashes, it exits 1 after the first script run, as a Ghidra that dies part-way.
    string FakeDrawHeadless(bool importFails = false, bool crashes = false)
    {
        var hang = $"/bin/sh -c 'echo $$ > \"{Path.Combine(_folder, "grandchild.pid")}\"; exec /bin/sleep 60'";
        var bin = FakeHeadless();
        var log = Path.Combine(_folder, "calls.log");
        var run = importFails
            ? "echo 'ERROR REPORT: Import failed for file' \nexit 1\n"
            : "for a in \"$@\"; do [ \"$a\" = -import ] && { touch \"$1/Emu.gpr\"; echo 'INFO  REPORT: Import succeeded (HeadlessAnalyzer)'; }; done\n"
                + "while [ $# -gt 0 ]; do\n"
                + "  if [ \"$1\" = -postScript ]; then\n"
                + "    echo \"INFO  SCRIPT: /scripts/$2 (HeadlessAnalyzer)  \"\n"
                + "    case \"$3\" in\n"
                + "      *fail*) echo \"INFO  $2> EMU draw pass=1 partial (GhidraScript)\" ;;\n"
                + $"      *hang*) echo \"INFO  $2> EMU draw pass=1 partial (GhidraScript)\"; echo STANDIN-LOG; {hang} ;;\n"
                + "      *slow*) /bin/sleep 4; echo \"INFO  $2> EMU draw pass=1 $3 (GhidraScript)\"; echo \"INFO  $2> EMU draw end passes=1 (GhidraScript)\"; /bin/sleep 4 ;;\n"
                + "      *) echo \"INFO  $2> EMU draw pass=1 $3 (GhidraScript)\"; echo \"INFO  $2> EMU draw end passes=1 (GhidraScript)\" ;;\n"
                + "    esac\n"
                + (crashes ? "    exit 1\n" : "")
                + "    shift 3\n"
                + "  else shift; fi\n"
                + "done\n";
        File.WriteAllText(Path.Combine(bin, "analyzeHeadless"), $"#!/bin/sh\necho \"$*\" >> \"{log}\"\n" + run);

        return bin;
    }

    static string[] Lines(string output) => output.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void ABatchOfDrawCommandsStartsOneLaunchWithOneScriptPerCommandInArgumentOrder()
    {
        var bin = FakeDrawHeadless();

        var (exit, _) = Emulate(TestProgram.InstallRoot(), ["draw:1-1:0,0:a", "draw:2-2:0,0:b"], path: bin);

        exit.Should().Be(0);
        var call = Calls().Single();
        call.TrimEnd()
            .Should()
            .EndWith("-postScript EmulateDraw.java draw:1-1:0,0:a -postScript EmulateDraw.java draw:2-2:0,0:b");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void ABatchGivesEachCommandItsOwnResultInArgumentOrderAndExitsNonZeroWhenOneFails()
    {
        var bin = FakeDrawHeadless();

        var (exit, output) = Emulate(
            TestProgram.InstallRoot(),
            ["draw:1-1:0,0:a", "draw:2-2:0,0:fail", "draw:1-1:0,0:a"],
            path: bin
        );

        exit.Should().NotBe(0);
        var lines = Lines(output);
        lines[0].Should().StartWith("EMU draw install=History Edition ");
        lines[1..]
            .Should()
            .Equal([
                "EMU draw command=1 ended",
                "EMU draw pass=1 draw:1-1:0,0:a",
                "EMU draw end passes=1",
                "EMU draw command=2 failed",
                "EMU draw command=3 ended",
                "EMU draw pass=1 draw:1-1:0,0:a",
                "EMU draw end passes=1",
            ]);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void EachCommandOfABatchRunsInAScriptRunOfItsOwn()
    {
        var bin = FakeDrawHeadless();
        string[] commands = ["draw:1-1:0,0:a", "draw:2-2:0,0:b", "draw:3-3:0,0:c"];

        Emulate(TestProgram.InstallRoot(), commands, path: bin);

        var scripts = Calls().Single().Split("-postScript ")[1..].Select(part => part.Trim()).ToArray();
        scripts.Should().Equal([.. commands.Select(command => $"EmulateDraw.java {command}")]);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void ABatchWhoseLaunchCrashesPartWayReportsTheRestFailed()
    {
        var bin = FakeDrawHeadless(crashes: true);

        var (exit, output) = Emulate(TestProgram.InstallRoot(), ["draw:1-1:0,0:a", "draw:2-2:0,0:b"], path: bin);

        exit.Should().NotBe(0);
        Lines(output)[1..]
            .Should()
            .Equal([
                "EMU draw command=1 ended",
                "EMU draw pass=1 draw:1-1:0,0:a",
                "EMU draw end passes=1",
                "EMU draw command=2 failed",
            ]);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void ABatchWhoseImportFailsReportsEveryCommandFailed()
    {
        var bin = FakeDrawHeadless(importFails: true);

        var (exit, output) = Emulate(TestProgram.InstallRoot(), ["draw:1-1:0,0:a", "draw:2-2:0,0:b"], path: bin);

        exit.Should().NotBe(0);
        Lines(output)[1..].Should().Equal(["EMU draw command=1 failed", "EMU draw command=2 failed"]);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void ABatchInAProjectImportsOnceAndThenRunsAgainstTheImport()
    {
        var bin = FakeDrawHeadless();
        var project = Path.Combine(_folder, "project");
        string[] commands = ["draw:1-1:0,0:a", "draw:2-2:0,0:b"];

        var (firstExit, _) = Emulate(TestProgram.InstallRoot(), commands, project, bin);
        var (exit, output) = Emulate(TestProgram.InstallRoot(), commands, project, bin);

        firstExit.Should().Be(0);
        exit.Should().Be(0);
        Lines(output).Length.Should().Be(7, because: "the install line, then two ended results of three lines each");
        var calls = Calls();
        calls[0].Should().Contain("-import");
        calls[1].Should().Contain("-process Siedler1.exe");
        calls.All(call => call.Split("-postScript").Length == 3).Should().BeTrue();
    }

    // A draw command past the bound: the call ends shortly after it, names the command and the bound on stderr, and leaves
    // no process of the launch running.
    void AssertBound(ToolRun run, int command, string text)
    {
        run.Exit.Should().NotBe(0, because: run.Stderr);
        run.Stderr.Should().Contain($"emulate.py: command {command} ({text}) ran past the bound of {HangBound} s");
        run.Stderr.Should().Contain("STANDIN-LOG");
        run.Stderr.Contains("Traceback").Should().BeFalse(because: run.Stderr);
        var pidFile = Path.Combine(_folder, "grandchild.pid");
        File.Exists(pidFile).Should().BeTrue(because: $"the stand-in never wrote {pidFile}");
        var pidText = File.ReadAllText(pidFile).Trim();
        pidText.Should().NotBeEmpty(because: $"{pidFile} is empty");
        var pid = int.Parse(pidText);
        PythonTool.Gone(pid).Should().BeTrue(because: $"the grandchild {pid} of the launch still runs");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void ABatchWhoseCommandRunsPastTheBoundPrintsEarlierResultsAndFailsTheRest(int hung)
    {
        var bin = FakeDrawHeadless();
        var commands = new[] { "draw:1-1:0,0:a", "draw:2-2:0,0:b", "draw:3-3:0,0:c" };
        commands[hung - 1] = $"draw:{hung}-{hung}:0,0:hang";

        var run = EmulateRun(
            TestProgram.InstallRoot(),
            ["--timeout", $"{HangBound}", .. commands],
            path: bin,
            limit: Limit
        );

        AssertBound(run, hung, commands[hung - 1]);
        var lines = Lines(run.Stdout);
        lines[0].Should().StartWith("EMU draw install=History Edition ", because: run.Stderr);
        var expected = Enumerable
            .Range(1, 3)
            .SelectMany(command =>
                command < hung
                    ? new[]
                    {
                        $"EMU draw command={command} ended",
                        $"EMU draw pass=1 {commands[command - 1]}",
                        "EMU draw end passes=1",
                    }
                    : [$"EMU draw command={command} failed"]
            )
            .ToArray();
        lines[1..].Should().Equal(expected, because: run.Stderr);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void ASingleDrawCommandThatRunsPastTheBoundPrintsNothing()
    {
        var bin = FakeDrawHeadless();

        var run = EmulateRun(
            TestProgram.InstallRoot(),
            ["--timeout", $"{HangBound}", "draw:1-1:0,0:hang"],
            path: bin,
            limit: Limit
        );

        AssertBound(run, 1, "draw:1-1:0,0:hang");
        run.Stdout.Should().Be("", because: run.Stderr);
    }

    // A draw command ends at its "EMU draw end" line: what Ghidra does after it runs under a bound of its own, so a last
    // command that ends late in its bound leaves Ghidra the whole bound to exit. The slow command takes 4 s to its end
    // line and Ghidra 4 s after it, under a bound of 7 s. Each step keeps 3 s of slack (#531). The 8 s together run
    // past the bound, so the case fails where the clock does not restart at the end line.
    [TestMethod]
    [TestCategory(Needs.Install)]
    public void GhidraAfterTheLastDrawCommandRunsUnderABoundOfItsOwn()
    {
        var bin = FakeDrawHeadless();

        var run = EmulateRun(
            TestProgram.InstallRoot(),
            ["--timeout", "7", "draw:1-1:0,0:slow"],
            path: bin,
            limit: Limit
        );

        run.Exit.Should().Be(0, because: run.Stderr);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    [DataRow("draw:1-1:0,0:a", "draw:2-2:0,0:fail", "draw:1-1:0,0:a")]
    [DataRow("draw:1-1:0,0:a")]
    [DataRow("draw:1-1:0,0:fail")]
    public void ADrawCallThatEndsWithinAShortBoundPrintsWhatItPrintsWithoutOne(params string[] commands)
    {
        var bin = FakeDrawHeadless();

        var bounded = EmulateRun(TestProgram.InstallRoot(), ["--timeout", "5", .. commands], path: bin, limit: Limit);
        var unbounded = EmulateRun(TestProgram.InstallRoot(), commands, path: bin, limit: Limit);

        bounded.Exit.Should().Be(unbounded.Exit);
        bounded.Stdout.Should().Be(unbounded.Stdout);
    }

    [TestMethod]
    public void ABatchOnAProgramOfAnotherBuildExitsNonZeroAndPrintsNothing()
    {
        var bin = FakeDrawHeadless();

        var (exit, output) = Emulate(
            Install("not the history edition"),
            ["draw:1-1:0,0:a", "draw:2-2:0,0:b"],
            path: bin
        );

        exit.Should().NotBe(0);
        output.Should().Be("");
        File.Exists(Path.Combine(_folder, "calls.log")).Should().BeFalse(because: "no launch");
    }
}
