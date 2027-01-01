using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Launch;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class MapLaunchTests
{
    const string Project = "project";

    static LaunchArgs Args(params string[] args) => LaunchArgs.Parse(args, movieMaker: true, (1280, 720));

    static string BasicFolder() => PythonTool.InRepo("content", "basic");

    static string MissingFolder() => Path.Combine(Path.GetTempPath(), "open-settlers-tests-missing-folder");

    static (int Code, Layout? Layout, string? Message) LoadsFine(string path) =>
        LayoutLoad.Run(path, out var layout, out var message) is var code && code == 0
            ? (0, layout, null)
            : (code, null, message);

    static (int Code, Layout? Layout, string? Message) LoadsNothing(string path) => (0, null, null);

    static (int Code, Layout? Layout, string? Message) Fails(string path) => (4, null, "ERROR bad layout");

    static (ContentSet? Content, string? Problem) Opens(LaunchArgs args) =>
        LaunchInstall.TryOpen(args, out var content, out var problem) ? (content, null) : (null, problem);

    static PlayScript Script(string path) => PlayScript.Parse("wait 1", path);

    static PlayScript BadScript(string path) => PlayScript.Parse("fly 3\nfly 4", path);

    static MapLaunch Decide(
        LaunchArgs args,
        Func<string, (int Code, Layout? Layout, string? Message)>? layout = null,
        Func<string, PlayScript>? script = null,
        Func<LaunchArgs, (ContentSet? Content, string? Problem)>? open = null
    ) => MapLaunch.Decide(args, layout ?? LoadsNothing, open ?? Opens, script ?? Script, () => Project, () => "user");

    // A play run never saves into the person's own slots.
    [TestMethod]
    public void TheSaveSlotsLieInTheUserFolderAPlayRunsInItsOutputAndTheFlagsFolderWins()
    {
        string[] content = ["--content", BasicFolder()];

        SavesOf("--game-view").Should().Be(Path.Combine("user", "saves"));
        SavesOf("--load", "1").Should().Be(Path.Combine("user", "saves"));
        SavesOf("--game-view", "--play", "play/walk.play")
            .Should()
            .Be(Path.Combine(Project, "play-out", "walk", "saves"));
        SavesOf("--load", "1", "--saves", "mine").Should().Be(Path.GetFullPath("mine"));
        SavesOf("--load", "1", "--saves", "mine", "--play", "play/walk.play").Should().Be(Path.GetFullPath("mine"));

        string SavesOf(params string[] args) => ((MapLaunch.Open)Decide(Args([.. args, .. content]))).SavesFolder;
    }

    [TestMethod]
    public void ABadArgumentExitsFourOnStderr()
    {
        var outcome = Decide(Args("--map", "--bogus", "--content", BasicFolder()));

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

    // Sweep #244 (#264): an empty --play or --layout value is no value, as an empty --content is; the launch exits with the
    // bad-argument status and one problem before it opens a folder or reads the project folder.
    [TestMethod]
    [DataRow("--map", "--play")]
    [DataRow("--game-view", "--layout")]
    public void AnEmptyPlayOrLayoutPathExitsFourOnStderrWithOneProblem(string mode, string flag)
    {
        var outcome = Decide(Args(mode, flag, "", "--content", BasicFolder()));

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

    // An argument error exits before any folder is opened: a folder with no marker never reaches the opening.
    [TestMethod]
    public void ABadArgumentWithAFolderOfNoMarkerExitsFourAndOpensNoFolder()
    {
        using var empty = new FakeInstall(withProgram: false);
        var asked = false;

        var outcome = Decide(
            Args("--map", "--bogus", "--content", empty.Root),
            open: args =>
            {
                asked = true;

                return Opens(args);
            }
        );

        ((MapLaunch.Exit)outcome).Code.Should().Be(4);
        asked.Should().BeFalse();
    }

    [TestMethod]
    public void ALayoutFileThatFailsToLoadExitsFourOnStdoutWithItsOwnMessage()
    {
        using var fake = new FakeInstall();

        var outcome = Decide(Args("--layout", "l.jsonc", "--content", fake.Root), layout: Fails);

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
    public void AMissingFolderExitsTwoOnStdoutNamingTheFolderAndTheContentFlag()
    {
        var outcome = Decide(Args("--map", "--content", MissingFolder()));

        var exit = (MapLaunch.Exit)outcome;
        exit.Code.Should().Be(2);
        exit.Stream.Should().Be(LaunchStream.Stdout);
        exit.Message.Should().StartWith($"ERROR content folder not found: {MissingFolder()}");
        exit.Message.Should().Contain("--content <folder>");
    }

    [TestMethod]
    public void ABadPlayScriptExitsOneOnStderrWithItsProblemsJoined()
    {
        using var fake = new FakeInstall();
        var problems = BadScript(Path.GetFullPath("x.play")).Problems;

        var outcome = Decide(Args("--map", "--play", "x.play", "--content", fake.Root), script: BadScript);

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

    // The layout load stays before the content step, so a bad layout keeps its own exit over unusable content.
    [TestMethod]
    public void ABadLayoutWithAMissingFolderExitsWithTheLayoutsCode()
    {
        var outcome = Decide(
            Args("--layout", "l.jsonc", "--content", MissingFolder()),
            layout: _ => (3, null, "ERROR bad layout")
        );

        ((MapLaunch.Exit)outcome).Code.Should().Be(3);
    }

    [TestMethod]
    public void AMissingFolderWithABadScriptExitsTwo()
    {
        var outcome = Decide(Args("--map", "--play", "x.play", "--content", MissingFolder()), script: BadScript);

        ((MapLaunch.Exit)outcome).Code.Should().Be(2);
    }

    [TestMethod]
    public void ABadArgumentWithABadLayoutExitsFour()
    {
        var outcome = Decide(Args("--layout", "l.jsonc", "--bogus", "--content", BasicFolder()), layout: Fails);

        ((MapLaunch.Exit)outcome).Code.Should().Be(4);
        ((MapLaunch.Exit)outcome).Message.Should().Be("ERROR unknown flag --bogus");
    }

    // ADR 0025: a relative play script path resolves against the working directory, as every path a user types does; the
    // shots still go to play-out under the project folder.
    [TestMethod]
    public void EveryCheckPassingOpensTheViewWithTheScriptFromTheWorkingDirectoryAndPlayOutInTheProject()
    {
        using var fake = new FakeInstall();

        var outcome = Decide(Args("--map", "--play", "play/walk.play", "--content", fake.Root));

        var open = (MapLaunch.Open)outcome;
        open.PlayOutFolder.Should().Be(Path.Combine(Project, "play-out", "walk"));
        open.Script!.Path.Should().Be(Path.GetFullPath("play/walk.play"));
        open.Layout.Should().BeNull();
    }

    [TestMethod]
    public void AnAbsolutePlayScriptPathStaysAsGiven()
    {
        using var fake = new FakeInstall();
        var script = Path.Combine(fake.Root, "walk.play");

        var open = (MapLaunch.Open)Decide(Args("--map", "--play", script, "--content", fake.Root));

        open.Script!.Path.Should().Be(script);
    }

    [TestMethod]
    public void WithoutAPlayScriptTheViewOpensWithNoScriptAndNoFolder()
    {
        using var fake = new FakeInstall();

        var open = (MapLaunch.Open)Decide(Args("--game-view", "--content", fake.Root));

        open.Script.Should().BeNull();
        open.PlayOutFolder.Should().BeNull();
        open.Content.Should().BeOfType<ContentSet.HistoryEdition>();
    }

    [TestMethod]
    public void ALoadedLayoutComesBackInTheOpenedView()
    {
        using var fake = new FakeInstall();
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".jsonc");
        File.WriteAllText(path, LayoutText.Text());
        try
        {
            var open = (MapLaunch.Open)Decide(Args("--layout", path, "--content", fake.Root), layout: LoadsFine);

            open.Layout.Should().NotBeNull();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    [DataRow("--map")]
    [DataRow("--game-view")]
    public void TheBasicSetOpensTheViewInTheContentFormat(string mode)
    {
        var open = (MapLaunch.Open)Decide(Args(mode, "--content", BasicFolder()));

        open.Content.Should().BeOfType<ContentSet.ContentFormat>();
        open.Content.Folder.Should().Be(Path.GetFullPath(BasicFolder()));
    }

    [TestMethod]
    public void TheBasicSetOpensAPlayRunWithItsScriptAndFolder()
    {
        var open = (MapLaunch.Open)Decide(Args("--map", "--play", "play/walk.play", "--content", BasicFolder()));

        open.PlayOutFolder.Should().Be(Path.Combine(Project, "play-out", "walk"));
        open.Content.Should().BeOfType<ContentSet.ContentFormat>();
    }

    [TestMethod]
    public void ALayoutThatFailsToLoadOnTheBasicSetExitsFourWithItsOwnMessage()
    {
        var outcome = Decide(Args("--layout", "l.jsonc", "--content", BasicFolder()), layout: Fails);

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
    public void AValidLayoutOnTheBasicSetOpensInTheContentFormat()
    {
        var read = Layout.Read(LayoutText.Text(), "l.jsonc");
        read.Layout.Should().NotBeNull(because: string.Join("; ", read.Problems));

        var open = (MapLaunch.Open)Decide(
            Args("--layout", "l.jsonc", "--content", BasicFolder()),
            layout: _ => (0, read.Layout, null)
        );

        open.Layout.Should().BeSameAs(read.Layout);
        open.Content.Should().BeOfType<ContentSet.ContentFormat>();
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
        var game = GameFactory.Create(new OpenSettlersRuleTables(BasicFolder()).Read(), read.Layout.BuildMap(), 0);

        var code = LayoutLoad.Start(read.Layout, game, out var started, out var message);

        code.Should().Be(4);
        started.Should().BeNull();
        message.Should().StartWith("ERROR refused.jsonc: ");
    }

    [TestMethod]
    public void ABadPlayScriptOnTheBasicSetExitsOneOnStderr()
    {
        var outcome = Decide(Args("--map", "--play", "x.play", "--content", BasicFolder()), script: BadScript);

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
