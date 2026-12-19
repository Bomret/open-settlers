using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Import.HistoryEdition.Testing;

namespace OpenSettlers.Tests;

// The commands of one launch of the emulator harness (tools/GhidraDump/emulate.py) are independent (INV-0018): a command that
// runs after others in one launch prints the lines it prints in a launch of its own. A command that fails ends a launch that is
// not a draw batch. The runs need Ghidra and the install, and are inconclusive without them.
[TestClass]
[TestCategory(Needs.Install)]
[TestCategory(Needs.Ghidra)]
public sealed class EmulatorLaunchTests
{
    const string Seed = "1234,5678,9ABC";

    static string[] Emulate(params string[] commands) => EmulateIn(null, commands);

    // With a project folder, emulate.py keeps the project there (--project): the first launch imports, later ones reuse it.
    static string[] EmulateIn(string? project, params string[] commands)
    {
        var run = Launch(project, commands);
        run.Exit.Should().Be(0, because: run.Stderr);

        return run.Stdout.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    static ToolRun Launch(string? project, string[] commands, TimeSpan? limit = null)
    {
        if (
            !(Environment.GetEnvironmentVariable("PATH") ?? "")
                .Split(Path.PathSeparator)
                .Any(dir => File.Exists(Path.Combine(dir, "analyzeHeadless")))
        )
        {
            Assert.Inconclusive("analyzeHeadless is not on the path");
        }

        return PythonTool.Run(
            Path.GetTempPath(),
            [
                PythonTool.InRepo("tools", "GhidraDump", "emulate.py"),
                "--game",
                TestProgram.InstallRoot(),
                .. (project is null ? Array.Empty<string>() : ["--project", project]),
                .. commands,
            ],
            realHeadless: true,
            limit: limit
        );
    }

    // A supply line without its label (verb, size, seed, castle, level, rate), as settler-supply.txt holds it.
    static string Unlabelled(string line) => string.Join(' ', line.Split(' ').Skip(7));

    // The game rate-0-weapons of settler-supply.txt, recorded in a launch of its own: its start line and its lines before the
    // pass `passes`.
    static string[] Recorded(int passes) =>
        [
            .. File.ReadAllLines("settler-supply.txt")
                .SkipWhile(line => !line.StartsWith("# rate-0-weapons ", StringComparison.Ordinal))
                .Skip(1)
                .TakeWhile(line => !line.StartsWith("# ", StringComparison.Ordinal))
                .Where(line =>
                    line.StartsWith("pass=start ", StringComparison.Ordinal)
                    || int.Parse(line.Split(' ')[0][5..], CultureInfo.InvariantCulture) < passes
                ),
        ];

    // The rate-0 supply lines of a launch equal the recording's lines before the pass 376.
    static void AssertRecorded(string[] lines) =>
        lines
            .Where(line => line.StartsWith("EMU supply ") && line.Contains(" rate=0 "))
            .Select(Unlabelled)
            .ToArray()
            .Should()
            .Equal(Recorded(376));

    // A command that restores the cached map generation after an earlier command restored it and ran passes on it: the first
    // command generates the map, the second restores it and runs 400 passes, the third restores it again. The third prints the
    // recording's generator words at pass 375 only where the second's passes left the cached generation as the first made it.
    [TestMethod]
    public void ACommandThatRestoresTheCachedGenerationAfterAnotherDidPrintsItsOwnLaunchLines()
    {
        var lines = Emulate(
            $"castle:1:{Seed}:0:18,20",
            $"supply:1:{Seed}:0:18,20:40:400",
            $"supply:1:{Seed}:0:18,20:0:376"
        );

        AssertRecorded(lines);
    }

    // A command of one verb after a command of another: construct runs the phase routine 0x42965c at the last phase of each
    // cycle, and supply does not. The supply game prints the recording's generator words at pass 375 only where it runs
    // without the phase routine, which draws from the generator.
    [TestMethod]
    public void ACommandAfterACommandOfAnotherVerbRunsWithItsOwnVerbsSettingsOnly()
    {
        AssertRecorded(Emulate($"construct:1:{Seed}:0:18,20::::0:1:c@18,20", $"supply:1:{Seed}:0:18,20:0:376"));
    }

    // The scenario settings (stores, slots) belong to the command that names them: a command with a stores setting prints the lines it
    // prints alone after a command of another verb and after a command whose slots setting left the storage table full. A capture whose
    // take-down watches routines leaves none to a later command, and prints its own lines after a command of another verb.
    [TestMethod]
    public void ACommandWithAStoresSettingPrintsItsOwnLaunchLinesAfterOtherCommands()
    {
        var stand = $"capture:stand:2:{Seed}:22:0,0:14,6,11:-:0#stores=4,3/6=5+8=2/21=2+0=3/";
        var full = $"capture:full:2:{Seed}:22:0,0:14,6,11:-:0#slots=1#stores=4,3/6=5//";
        var few =
            $"capture:down-store-few:2:{Seed}:22:0,0:14,6,11:-:3:end,down@0=3/2#stores=4,3/6=5+8=2/21=2+0=3+24=1/";
        string[] OwnLines(string[] lines, string name = "stand") =>
            [.. lines.SkipWhile(line => !line.StartsWith($"# {name} ", StringComparison.Ordinal))];

        var alone = OwnLines(Emulate(stand));
        var afterAnotherVerb = OwnLines(Emulate($"supply:1:{Seed}:0:18,20:0:376", stand));
        var afterAFullTable = OwnLines(Emulate(full, stand));

        alone
            .Should()
            .Contain(line =>
                line.StartsWith("EMU stores stood=4,3 owner=0 bld=2 storage=1 ", StringComparison.Ordinal)
            );
        afterAnotherVerb.Should().Equal(alone);
        afterAFullTable.Should().Equal(alone);
        OwnLines(Emulate(few, stand))
            .Should()
            .Equal(alone, because: "the watches of the take-down end with its command");
        OwnLines(Emulate($"supply:1:{Seed}:0:18,20:0:376", few), "down-store-few")
            .Should()
            .Equal(OwnLines(Emulate(few), "down-store-few"));
    }

    // A command that throws after a command that printed a line: the call fails, prints nothing, and names the command.
    [TestMethod]
    public void ACallWithACommandThatThrowsFailsAndNamesTheCommand()
    {
        var run = Launch(null, ["rng:0000,0000,0000", "nosuchverb:1", "rng:0001,0000,0000"]);

        run.Exit.Should().NotBe(0);
        run.Stdout.Should().Be("");
        run.Stderr.Should().Contain("command 2 (nosuchverb:1) did not end");
    }

    // A setting the command's verb drops, a setting without a value, and a switches field of the wrong shape end the command in an error, so no
    // recording is made with a setting that did nothing.
    [TestMethod]
    public void ACommandWithASettingItsVerbDropsOrCannotReadFails()
    {
        string[] commands =
        [
            "rng:0000,0000,0000#stores=4,3//",
            $"capture:bare:2:{Seed}:22:0,0:14,6,11:-:0#slots",
            $"capture:switches:2:{Seed}:22:0,0:14,6,11:-:0#stores=4,3///40.80",
        ];

        foreach (var command in commands)
        {
            var run = Launch(null, [command]);

            run.Exit.Should().NotBe(0, because: command);
            run.Stdout.Should().Be("", because: command);
            run.Stderr.Should().Contain("command 1 ", because: command);
        }
    }

    // The carrier game of DrawVerbTests: a goods: game whose carrier is on its road at pass 100.
    const string Draw = $"draw:100-101:17,20:goods:1:{Seed}:0:18,20:16,20:19,21,343:16,20,2:102:0::-1:5,0,7";

    // A draw batch runs each command in a script instance of its own. The test guards state carried between the instances of a
    // batch and the batch's framing of each command's lines. It does not guard the cached generation against a command that
    // changes it: a draw line records only the settlers near the camera.
    // ACommandThatRestoresTheCachedGenerationAfterAnotherDidPrintsItsOwnLaunchLines guards that.
    [TestMethod]
    public void EachCommandOfADrawBatchPrintsTheLinesOfASingleDrawCommand()
    {
        var single = Emulate(Draw);
        var batch = Emulate(Draw, Draw, Draw);

        for (var command = 1; command <= 3; command++)
        {
            var start = Array.IndexOf(batch, $"EMU draw command={command} ended");
            (start > 0).Should().BeTrue(because: $"command {command} ended");
            batch[(start + 1)..]
                .TakeWhile(line => !line.StartsWith("EMU draw command="))
                .ToArray()
                .Should()
                .Equal(single[1..], because: $"command {command}");
        }
    }

    // A kept project (--project) after a bound ended a launch in it: Ghidra was killed during the import, or during an emulator
    // command of the call that imported, or of a later call against the import, and left its project lock behind. A later call
    // on the same folder prints the lines of a call with a fresh import, and no process of the killed launch stays.
    // The map generation of size 3 runs past a bound of 15 s; Ghidra's start and the import end within it.
    const string Supply = $"supply:1:{Seed}:0:18,20:0:376";

    [TestMethod]
    [DataRow("1", "the import", false)]
    [DataRow("15", $"command 1 (gen:3:{Seed})", false)]
    [DataRow("15", $"command 1 (gen:3:{Seed})", true)]
    public void AKeptProjectAfterABoundPrintsTheLinesOfAFreshImport(string timeout, string what, bool importedBefore)
    {
        var project = Path.Combine(Path.GetTempPath(), "emulator-launch-" + Guid.NewGuid().ToString("N"));
        try
        {
            if (importedBefore)
            {
                EmulateIn(project, "rng:0000,0000,0000");
            }

            var bounded = Launch(project, ["--timeout", timeout, $"gen:3:{Seed}"], TimeSpan.FromMinutes(3));

            bounded.Exit.Should().NotBe(0, because: bounded.Stderr);
            bounded.Stdout.Should().Be("");
            bounded.Stderr.Should().Contain($"emulate.py: {what} ran past the bound of {timeout} s");
            AssertNoProcessNames(project);
            EmulateIn(project, Supply).Should().Equal(Emulate(Supply));
        }
        finally
        {
            if (Directory.Exists(project))
            {
                Directory.Delete(project, true);
            }
        }
    }

    // No running process has the folder on its command line, as every process of a launch on it has: analyzeHeadless,
    // launch.sh, and java. The process list needs ps, which Windows lacks.
    static void AssertNoProcessNames(string folder)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var ps = new System.Diagnostics.ProcessStartInfo("ps", ["-ax", "-o", "command="])
        {
            RedirectStandardOutput = true,
        };
        using var process = System.Diagnostics.Process.Start(ps)!;
        var lines = process.StandardOutput.ReadToEnd().Split('\n');
        process.WaitForExit();
        var left = lines.Where(line => line.Contains(folder, StringComparison.Ordinal)).ToArray();
        left.Length.Should().Be(0, because: string.Join('\n', left));
    }

    // A kept project (--project) after an earlier launch ran passes against it: the second launch runs the script against the
    // imported program, and the supply game prints the recording only where no emulated write of the first launch persisted.
    [TestMethod]
    public void ACommandAgainstAKeptProjectPrintsTheLinesOfAFreshImport()
    {
        var project = Path.Combine(Path.GetTempPath(), "emulator-launch-" + Guid.NewGuid().ToString("N"));
        try
        {
            EmulateIn(project, $"supply:1:{Seed}:0:18,20:40:400");
            AssertRecorded(EmulateIn(project, $"supply:1:{Seed}:0:18,20:0:376"));
        }
        finally
        {
            if (Directory.Exists(project))
            {
                Directory.Delete(project, true);
            }
        }
    }
}
