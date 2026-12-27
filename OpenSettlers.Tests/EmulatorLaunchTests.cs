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

    internal static string[] Emulate(params string[] commands) => EmulateIn(null, commands);

    // With a project folder, emulate.py keeps the project there (--project): the first launch imports, later ones reuse it.
    static string[] EmulateIn(string? project, params string[] commands)
    {
        var run = Launch(project, commands);
        run.Exit.Should().Be(0, because: run.Stderr);

        return run.Stdout.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    internal static ToolRun Launch(string? project, string[] commands, TimeSpan? limit = null)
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

    // A setting the command's verb drops, a setting without a value, a switches field of the wrong shape, and a flag of another player's
    // storehouse that no node of that player carries end the command in an error that names the reason, so no recording is made with a
    // setting that did nothing.
    [TestMethod]
    public void ACommandWithASettingItsVerbDropsOrCannotReadFailsWithTheReason()
    {
        (string Command, string Reason)[] cases =
        [
            ("rng:0000,0000,0000#stores=4,3//", "does not apply the stores entry 4,3//"),
            ($"supply:1:{Seed}:0:18,20:0:376#stores=@14,6//", "does not apply the stores entry @14,6//"),
            ("census:-:-:-:0,0#slots=1", "does not apply the setting slots=1"),
            ("census:-:-:-:0,0#stores=@14,6//", "does not apply the stores entry @14,6//"),
            ("search:1:1234,5678,9ABC:0:10,10:1:1#stores=4,3//", "does not apply the stores entry 4,3//"),
            (
                "actions:1:1234,5678,9ABC:0:10,10;11,12;20,5;0,0;31,31;5,28;16,16;3,3;25,25;8,20;12,1;27,14;10,10:1:1#stores=4,3//",
                "does not apply the stores entry 4,3//"
            ),
            (
                "choose:1:1234,5678,9ABC:1:10,10;20,5;0,0;31,31;31,0;0,31:1:1:-:1:0,0,0#stores=4,3//",
                "does not apply the stores entry 4,3//"
            ),
            (
                "update:1:1234,5678,9ABC:3:1111,2222,3333:1:5:flat+own:C1/00:0,0,0:20#stores=4,3//",
                "does not apply the stores entry 4,3//"
            ),
            (
                "place:2:ABCD,0123,4567:11:-:2:9:flat+own:C1/02:0,0,0:112/d=1000;1b8=f000;1a8=5;19e=0;1ba=0;19c=c;198=0:15=f5d7,26,18;9c40,17,26/0=6fc9,63,11;9c81,59,14;c424,34,2:foof:15#stores=4,3//",
                "does not apply the stores entry 4,3//"
            ),
            (
                "entry:4=6;8=fa;a=10d;e=1;12=e2;16=2;18=1c;1a=6;1c=4;1e=1;20=9a47;22=1;24=3;28=1;2c=ef;30=3;32=2;36=1;38=2;3a=2;42=1;44=1;46=2;48=2;4c=2;4e=1;50=1;52=1;54=1;56=1;5a=1;5c=2;5e=2;112/d=80;33e=d09f;344=ffff;346=c9ff;348=4d69;34a=ffff;34c=ffff;34e=bb40;350=f80a;352=9daf;354=53d;356=4073;358=7fe1;35a=ffff;35e=ffff;360=ffff;362=24ce;364=40c8;366=3;368=1;36a=3;36e=3;370=9;372=5;376=9;378=10;37a=17;37c=1;380=3;384=c;386=1;388=9;38a=2;38c=9;38e=1;390=2;392=3;394=2;396=2;398=5;39a=5;39c=28;39e=9;3a0=1;3a2=5;3a4=1;3a6=12c;3a8=1;3aa=258b;3ac=a20;3ae=12c;3b0=1;3b4=12c;3b6=5;3b8=12c;3bc=12c;3be=28;3c0=5;3c4=2;3c6=28;3c8=6e8b;3ca=5;3cc=f65f;3ce=9;3d0=c381;3dc=9aee;3de=c037;3e2=5537;3ec=a4eb;3f2=8e08;3fa=ebe3;3fc=8fae;3fe=5943;400=c4ee;402=ffff;404=6e2d;406=ffff;408=e5ed;40a=ffff;40c=ffff;40e=9e30;410=bdbb;412=a28c;414=dd44;416=6009;418=b9a1;41a=8481;41c=2561;41e=ffff;420=fea5;422=ad0d;424=4e93;426=ffff;428=afb4;42a=3241;42c=ffff;42e=8982;430=c676;432=ffff;434=80;43a=63;440=2818;446=14b9;44c=bc;458=8f23;45e=3936;4c4=1685;4ca=ccd;4d0=d3c;4dc=19f4;4e8=d88c;4ee=d9c;524=7a;52a=edda;530=dc;536=1f55;53c=14bd;542=12c;548=9a94;54e=48;554=97dc;55a=11b;560=1c23;566=155c;572=6b1;578=7fe;57e=2789;584=10f3;58a=6fb8;590=fec1;596=2bee;59c=c5e;5ae=e3;5b4=1bae;5ba=cd;5c0=e9f1;5c6=a;5d2=b090;5d8=1159;5de=18;5e4=4da8;5ea=7129;608=135d;60e=127;614=cee1;61a=28ff;620=f18a;626=bd;638=f936;644=ed2;64a=36;650=6f98;656=1fa4;65c=9;662=6687;66e=7605;674=c031;67a=1eba;680=29b8;686=3bd;68c=a7c0;692=1c7;69e=c7e;6a4=dc;6aa=109;6b6=38;6c2=20a9;6c8=95;6d4=2cea;6da=2803;6e0=8a5;6ec=a58;6f2=1620;6f8=cf9;6fe=a655;76a=9d;770=6e;776=c49f;77c=148e;782=2a;788=ebfd;78e=c2;79a=2e3e;7a6=125;7ac=cb;7b2=fa1f;7b8=28eb;7be=51;7d0=2866;7d6=15db;7dc=11a;7e2=c78;7e8=f7;7ee=7598;7f4=60f;7fa=1b1a;812=dc;818=5c;81e=95;824=cb;830=101e;836=20de;842=ab59;84e=114c;854=9a;85a=1573;860=c295;86c=68bd;878=ac;87e=2b;884=b7;88a=33;890=e7;896=1d;89c=293c;8a2=1e39;8a8=de;8ae=c23;8f0=29d6;8f6=d8c8;8fc=84e5;902=be;908=ccb4;90e=cc;914=7439;920=aaf6;92c=7d;198=f82b;1aa=c;-12=80;-80=19c5;-7e=8622;-7c=a289;-7a=9d01;-78=5e44;-76=156c;-74=438c;-72=568e;-70=12b6;162=4800;166=1;1b8=5053#stores=4,3//",
                "does not apply the stores entry 4,3//"
            ),
            (
                "cycle:1:1234,5678,9ABC:1,2,3:150:0:1/0/2/ffff;2/0/2/7#stores=4,3//",
                "does not apply the stores entry 4,3//"
            ),
            ($"capture:bare:2:{Seed}:22:0,0:14,6,11:-:0#slots", "has no ="),
            ($"capture:switches:2:{Seed}:22:0,0:14,6,11:-:0#stores=4,3///40.80", "are not FLAG42.FLAG44.ITEM1"),
            ($"capture:owner:2:{Seed}:22:0,0:14,6,11:-:0#stores=4,3,1/6=5//", "is not player 1's"),
        ];

        foreach (var (command, reason) in cases)
        {
            var run = Launch(null, [command]);

            run.Exit.Should().NotBe(0, because: command);
            run.Stdout.Should().Be("", because: command);
            run.Stderr.Should().Contain("command 1 ", because: command);
            run.Stderr.Should().Contain(reason, because: command);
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
