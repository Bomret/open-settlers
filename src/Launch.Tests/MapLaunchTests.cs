using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Launch;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class MapLaunchTests
{
    const string Project = "project";

    static LaunchArgs Args(params string[] args) => LaunchArgs.Parse(args, null, movieMaker: true, (1280, 720));

    static (int Code, Layout? Layout, string? Message) LoadsFine(string path) =>
        LayoutLoad.Run(path, out var layout, out var message) is var code && code == 0
            ? (0, layout, null)
            : (code, null, message);

    static (int Code, Layout? Layout, string? Message) LoadsNothing(string path) => (0, null, null);

    static (int Code, Layout? Layout, string? Message) Fails(string path) => (4, null, "ERROR bad layout");

    static (Install? Install, string? Problem) Opens(LaunchArgs args) =>
        LaunchInstall.TryOpen(args, out var install, out var problem) ? (install, null) : (null, problem);

    static PlayScript Script(string path) => PlayScript.Parse("wait 1", path);

    static PlayScript BadScript(string path) => PlayScript.Parse("fly 3\nfly 4", path);

    static MapLaunch Decide(
        LaunchArgs args,
        Func<string, (int Code, Layout? Layout, string? Message)>? layout = null,
        Func<string, PlayScript>? script = null
    ) => MapLaunch.Decide(args, layout ?? LoadsNothing, Opens, script ?? Script, () => Project);

    [TestMethod]
    public void ABadArgumentExitsFourOnStderr()
    {
        var outcome = Decide(Args("--map", "--bogus"));

        outcome
            .Should()
            .Be(
                new MapLaunch.Exit
                {
                    Code = 4,
                    Message = "ERROR unknown flag --bogus",
                    Stream = LaunchStream.Stderr,
                }
            );
    }

    // Sweep #244 (#264): an empty --play or --layout value is no value, as an empty --game is; the launch exits with the
    // bad-argument status and one problem before it opens an install or reads the project folder.
    [TestMethod]
    [DataRow("--map", "--play")]
    [DataRow("--game-view", "--layout")]
    public void AnEmptyPlayOrLayoutPathExitsFourOnStderrWithOneProblem(string mode, string flag)
    {
        var outcome = Decide(Args(mode, flag, ""));

        outcome
            .Should()
            .Be(
                new MapLaunch.Exit
                {
                    Code = 4,
                    Message = $"ERROR {flag} needs a value",
                    Stream = LaunchStream.Stderr,
                }
            );
    }

    [TestMethod]
    public void ALayoutFileThatFailsToLoadExitsFourOnStdoutWithItsOwnMessage()
    {
        using var fake = new FakeInstall();

        var outcome = Decide(Args("--layout", "l.jsonc", "--game", fake.Root), layout: Fails);

        outcome
            .Should()
            .Be(
                new MapLaunch.Exit
                {
                    Code = 4,
                    Message = "ERROR bad layout",
                    Stream = LaunchStream.Stdout,
                }
            );
    }

    [TestMethod]
    public void AMissingInstallExitsTwoOnStdout()
    {
        var outcome = Decide(Args("--map"));

        var exit = (MapLaunch.Exit)outcome;
        exit.Code.Should().Be(2);
        exit.Stream.Should().Be(LaunchStream.Stdout);
        exit.Message.Should().StartWith("ERROR no install given: ");
    }

    [TestMethod]
    public void TheMissingInstallMessageNamesTheBasicSetAsTheWayToRunWithoutOne()
    {
        var outcome = Decide(Args("--map"));

        ((MapLaunch.Exit)outcome).Message.Should().Contain("--content-set basic");
    }

    [TestMethod]
    public void ABadPlayScriptExitsOneOnStderrWithItsProblemsJoined()
    {
        using var fake = new FakeInstall();
        var problems = BadScript(Path.Combine(Project, "x.play")).Problems;

        var outcome = Decide(Args("--map", "--play", "x.play", "--game", fake.Root), script: BadScript);

        problems.Should().HaveCount(2);
        outcome
            .Should()
            .Be(
                new MapLaunch.Exit
                {
                    Code = 1,
                    Message = $"ERROR {string.Join("; ", problems)}",
                    Stream = LaunchStream.Stderr,
                }
            );
    }

    [TestMethod]
    public void ABadLayoutWithAMissingInstallExitsFour()
    {
        var outcome = Decide(Args("--layout", "l.jsonc"), layout: Fails);

        ((MapLaunch.Exit)outcome).Code.Should().Be(4);
    }

    [TestMethod]
    public void AMissingInstallWithABadScriptExitsTwo()
    {
        var outcome = Decide(Args("--map", "--play", "x.play"), script: BadScript);

        ((MapLaunch.Exit)outcome).Code.Should().Be(2);
    }

    [TestMethod]
    public void ABadArgumentWithABadLayoutExitsFour()
    {
        var outcome = Decide(Args("--layout", "l.jsonc", "--bogus"), layout: Fails);

        ((MapLaunch.Exit)outcome).Code.Should().Be(4);
        ((MapLaunch.Exit)outcome).Message.Should().Be("ERROR unknown flag --bogus");
    }

    [TestMethod]
    public void EveryCheckPassingOpensTheViewWithPlayOutAndTheStem()
    {
        using var fake = new FakeInstall();

        var outcome = Decide(Args("--map", "--play", "play/walk.play", "--game", fake.Root));

        var open = (MapLaunch.Open)outcome;
        open.PlayOutFolder.Should().Be(Path.Combine(Project, "play-out", "walk"));
        open.Script!.Path.Should().Be(Path.Combine(Project, "play/walk.play"));
        open.Layout.Should().BeNull();
    }

    [TestMethod]
    public void WithoutAPlayScriptTheViewOpensWithNoScriptAndNoFolder()
    {
        using var fake = new FakeInstall();

        var open = (MapLaunch.Open)Decide(Args("--game-view", "--game", fake.Root));

        open.Script.Should().BeNull();
        open.PlayOutFolder.Should().BeNull();
    }

    [TestMethod]
    public void ALoadedLayoutComesBackInTheOpenedView()
    {
        using var fake = new FakeInstall();
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".jsonc");
        File.WriteAllText(path, LayoutText.Text());
        try
        {
            var open = (MapLaunch.Open)Decide(Args("--layout", path, "--game", fake.Root), layout: LoadsFine);

            open.Layout.Should().NotBeNull();
        }
        finally
        {
            File.Delete(path);
        }
    }

    // The basic set reads no install (ADR 0018): the launch never asks for one, so no folder and no SIEDLER_DIR matter.
    static MapLaunch DecideOnTheBasicSet(
        string[] args,
        Func<string, (int Code, Layout? Layout, string? Message)>? layout = null,
        Func<string, PlayScript>? script = null,
        string? siedlerDir = null
    )
    {
        var asked = false;
        var outcome = MapLaunch.Decide(
            LaunchArgs.Parse([.. args, "--content-set", "basic"], siedlerDir, movieMaker: true, (1280, 720)),
            layout ?? LoadsNothing,
            _ =>
            {
                asked = true;

                return (null, "an install was asked for");
            },
            script ?? Script,
            () => Project
        );
        if (outcome is MapLaunch.Open)
        {
            asked.Should().BeFalse(because: "the basic set asked for an install");
        }

        return outcome;
    }

    [TestMethod]
    [DataRow("--map")]
    [DataRow("--game-view")]
    public void TheBasicSetOpensTheViewWithNoInstall(string mode)
    {
        var open = (MapLaunch.Open)DecideOnTheBasicSet([mode]);

        open.Install.Should().BeNull();
    }

    [TestMethod]
    public void TheBasicSetIgnoresSiedlerDirInTheEnvironment()
    {
        var open = (MapLaunch.Open)DecideOnTheBasicSet(["--map"], siedlerDir: "/no/such/folder");

        open.Install.Should().BeNull();
    }

    [TestMethod]
    public void TheBasicSetOpensAPlayRunWithItsScriptAndFolder()
    {
        var open = (MapLaunch.Open)DecideOnTheBasicSet(["--map", "--play", "play/walk.play"]);

        open.PlayOutFolder.Should().Be(Path.Combine(Project, "play-out", "walk"));
        open.Install.Should().BeNull();
    }

    [TestMethod]
    public void AGameFlagOnTheBasicSetExitsFourBeforeAnythingElse()
    {
        var outcome = DecideOnTheBasicSet(["--map", "--game", "/siedler"], layout: Fails);

        var exit = (MapLaunch.Exit)outcome;
        exit.Code.Should().Be(4);
        exit.Stream.Should().Be(LaunchStream.Stderr);
        exit.Message.Should().Contain("--game does not apply to --content-set basic");
    }

    [TestMethod]
    public void ALayoutThatFailsToLoadOnTheBasicSetExitsFourWithItsOwnMessage()
    {
        var outcome = DecideOnTheBasicSet(["--layout", "l.jsonc"], layout: Fails);

        outcome
            .Should()
            .Be(
                new MapLaunch.Exit
                {
                    Code = 4,
                    Message = "ERROR bad layout",
                    Stream = LaunchStream.Stdout,
                }
            );
    }

    [TestMethod]
    public void AValidLayoutOnTheBasicSetOpensWithNoInstall()
    {
        var read = Layout.Read(LayoutText.Text(), "l.jsonc");
        read.Layout.Should().NotBeNull(because: string.Join("; ", read.Problems));

        var open = (MapLaunch.Open)DecideOnTheBasicSet(["--layout", "l.jsonc"], layout: _ => (0, read.Layout, null));

        open.Layout.Should().BeSameAs(read.Layout);
        open.Install.Should().BeNull();
    }

    // A layout entry the game refuses under the basic rules exits with the layout's problem, as under the History Edition: the
    // entry stands on the castle's own node.
    [TestMethod]
    public void ALayoutEntryTheBasicRulesRefuseExitsFourWithTheLayoutsProblem()
    {
        var text = LayoutText.Text(
            extra: "\"castle\":{\"x\":15,\"y\":10},\"buildings\":[{\"type\":\"woodcutter-hut\",\"x\":15,\"y\":10}]"
        );
        var read = Layout.Read(text, "refused.jsonc");
        read.Layout.Should().NotBeNull(because: string.Join("; ", read.Problems));
        var basicFolder = LaunchInstall.BasicFolder(PythonTool.RepoRoot());
        var game = GameFactory.Create(new OpenSettlersRuleTables(basicFolder).Read(), read.Layout.BuildMap(), 0);

        var code = LayoutLoad.Start(read.Layout, game, out var started, out var message);

        code.Should().Be(4);
        started.Should().BeNull();
        message.Should().StartWith("ERROR refused.jsonc: ");
    }

    [TestMethod]
    public void ABadPlayScriptOnTheBasicSetExitsOneOnStderr()
    {
        var outcome = DecideOnTheBasicSet(["--map", "--play", "x.play"], script: BadScript);

        var exit = (MapLaunch.Exit)outcome;
        exit.Code.Should().Be(1);
        exit.Stream.Should().Be(LaunchStream.Stderr);
    }

    [TestMethod]
    public void TheCrashTextNamesTheSelectedAssetFileThenTheExceptionTypeAndMessage()
    {
        var text = CrashText.Of("a/b.dat", new InvalidOperationException("boom"));

        text.Should().Be("a/b.dat: crashed: InvalidOperationException: boom");
    }

    [TestMethod]
    public void AGuardedCrashLogsAndReturnsTheTextOfTheSubjectReadAfterTheCrash()
    {
        var subject = "kind";
        string? logged = null;

        var text = CrashText.Guard(
            () =>
            {
                subject = "file.dat";
                throw new ArgumentException("bad");
            },
            () => subject,
            line => logged = line
        );

        text.Should().Be("file.dat: crashed: ArgumentException: bad");
        logged.Should().StartWith("asset browser crashed: System.ArgumentException: bad");
    }

    [TestMethod]
    public void AGuardedActionThatCompletesReturnsNullAndLogsNothing()
    {
        string? logged = null;

        var text = CrashText.Guard(() => { }, () => "k", line => logged = line);

        text.Should().BeNull();
        logged.Should().BeNull();
    }
}
