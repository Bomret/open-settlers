using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class LaunchArgsTests
{
    // The start window size of a play run, which project.godot sets under Movie Maker.
    static readonly (int Width, int Height) PlayWindow = (1280, 720);

    [TestMethod]
    public void WithoutAModeFlagTheModeIsTheAssetBrowser()
    {
        var args = LaunchArgs.Parse(["--game", "/siedler"], null);

        args.Mode.Should().Be(LaunchMode.Browser);
    }

    [TestMethod]
    public void TheCheckFlagSelectsTheAssetCheck()
    {
        var args = LaunchArgs.Parse(["--check", "--game", "/siedler"], null);

        args.Mode.Should().Be(LaunchMode.Check);
    }

    [TestMethod]
    public void TheGameFlagNamesTheInstall()
    {
        var args = LaunchArgs.Parse(["--game", "/siedler"], null);

        args.Game.Should().Be("/siedler");
    }

    [TestMethod]
    public void TheEnvironmentValueStandsInWhenTheGameFlagIsAbsent()
    {
        var args = LaunchArgs.Parse(["--check"], "/from-env");

        args.Game.Should().Be("/from-env");
    }

    [TestMethod]
    public void TheGameFlagWinsOverTheEnvironmentValue()
    {
        var args = LaunchArgs.Parse(["--game", "/from-flag"], "/from-env");

        args.Game.Should().Be("/from-flag");
    }

    [TestMethod]
    public void NoGameFlagAndNoEnvironmentValueLeavesNoInstallAndNoProblem()
    {
        var args = LaunchArgs.Parse(["--check"], null);

        args.Game.Should().BeNull();
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void AnEmptyEnvironmentValueStandsInForNothing()
    {
        var args = LaunchArgs.Parse([], "");

        args.Game.Should().BeNull();
    }

    [TestMethod]
    public void AGameFlagAtTheEndIsAProblemAndNeverAPath()
    {
        var args = LaunchArgs.Parse(["--check", "--game"], "/from-env");

        args.Game.Should().BeNull();
        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--game");
    }

    [TestMethod]
    public void AGameFlagFollowedByAnotherFlagIsAProblemAndNeverAPath()
    {
        var args = LaunchArgs.Parse(["--game", "--check"], null);

        args.Game.Should().BeNull();
        args.Problems.Should().HaveCount(1);
        args.Mode.Should().Be(LaunchMode.Check);
    }

    [TestMethod]
    public void TheMapFlagSelectsTheMapView()
    {
        var args = LaunchArgs.Parse(["--map", "--game", "/siedler"], null);

        args.Mode.Should().Be(LaunchMode.Map);
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void AModeFlagAfterTheGameFlagIsNeverItsValue()
    {
        var args = LaunchArgs.Parse(["--game", "--map"], null);

        args.Game.Should().BeNull();
        args.Problems.Should().HaveCount(1);
        args.Mode.Should().Be(LaunchMode.Map);
    }

    [TestMethod]
    public void TwoModeFlagsAreAProblem()
    {
        var args = LaunchArgs.Parse(["--check", "--map", "--game", "/siedler"], null);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--check");
        args.Problems[0].Should().Contain("--map");
        args.Game.Should().Be("/siedler");
    }

    [TestMethod]
    public void ARepeatedModeFlagIsNoConflict()
    {
        var args = LaunchArgs.Parse(["--map", "--map"], null);

        args.Problems.Should().BeEmpty();
        args.Mode.Should().Be(LaunchMode.Map);
    }

    [TestMethod]
    public void AModeFlagInsideAPathIsNotAMode()
    {
        var args = LaunchArgs.Parse(["--game", "/siedler/--map"], null);

        args.Mode.Should().Be(LaunchMode.Browser);
        args.Game.Should().Be("/siedler/--map");
    }

    [TestMethod]
    public void TheGameViewFlagSelectsTheGame()
    {
        var args = LaunchArgs.Parse(["--game-view", "--game", "/siedler"], null);

        args.Mode.Should().Be(LaunchMode.GameView);
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("--map")]
    [DataRow("--game-view")]
    public void TheSeedAndSizeFlagsGiveTheMapsSeedAndSize(string mode)
    {
        var args = LaunchArgs.Parse([mode, "--seed", "1234567812345678", "--size", "2"], null);

        args.Problems.Should().BeEmpty();
        args.SeedText.Should().Be("1234567812345678");
        (args.Size?.Value).Should().Be(2);
        args.Seed.Should().NotBeNull();
    }

    [TestMethod]
    public void BothSpellingsOfOneSeedParseToTheSameSeed()
    {
        var plain = LaunchArgs.Parse(["--map", "--seed", "1234567812345678"], null);
        var grouped = LaunchArgs.Parse(["--map", "--seed", "1234 5678 1234 5678"], null);

        grouped.Problems.Should().BeEmpty();
        grouped.Seed.Should().Be(plain.Seed);
    }

    [TestMethod]
    public void WithoutSeedAndSizeFlagsTheyAreNull()
    {
        var args = LaunchArgs.Parse(["--map"], null);

        args.Seed.Should().BeNull();
        args.SeedText.Should().BeNull();
        args.Size.Should().BeNull();
    }

    [TestMethod]
    public void TheSeedInfoFlagSelectsTheSeedInfoMode()
    {
        var args = LaunchArgs.Parse(["--seed-info", "--seed", "1234567812345678", "--size", "3"], null);

        args.Mode.Should().Be(LaunchMode.SeedInfo);
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("--map")]
    [DataRow("--check")]
    public void TheGameViewFlagWithAnotherModeFlagIsAProblemAndSelectsNoMode(string other)
    {
        var args = LaunchArgs.Parse(["--game-view", other], null);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--game-view");
        args.Problems[0].Should().Contain(other);
        args.Mode.Should().Be(LaunchMode.Browser);
    }

    [TestMethod]
    public void SeedInfoWithoutASeedIsAProblem()
    {
        var args = LaunchArgs.Parse(["--seed-info", "--size", "2"], null);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--seed-info needs --seed");
    }

    [TestMethod]
    [DataRow("--seed")]
    [DataRow("--size")]
    [DataRow("--game")]
    public void AFlagWithoutAValueIsAProblem(string flag)
    {
        var args = LaunchArgs.Parse(["--map", flag], null);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain(flag);
    }

    [TestMethod]
    public void AFlagBeforeAnotherFlagHasNoValue()
    {
        var args = LaunchArgs.Parse(["--map", "--seed", "--size", "2"], null);

        args.Problems.Should().HaveCount(1);
        (args.Size?.Value).Should().Be(2);
    }

    [TestMethod]
    public void AnUnknownFlagIsAProblem()
    {
        var args = LaunchArgs.Parse(["--map", "--bogus"], null);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--bogus");
    }

    [TestMethod]
    [DataRow("1234")]
    [DataRow("")]
    [DataRow("1234567812345679")]
    [DataRow("abcdefghabcdefgh")]
    public void ABadSeedIsAProblem(string seed)
    {
        var args = LaunchArgs.Parse(["--map", "--seed", seed], null);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--seed");
        args.Seed.Should().BeNull();
    }

    [TestMethod]
    public void AnUnquotedFourGroupSeedIsOneProblemAboutTheSeed()
    {
        var args = LaunchArgs.Parse(["--map", "--seed", "1234", "5678", "1234", "5678"], null);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--seed");
    }

    [TestMethod]
    [DataRow("-1")]
    [DataRow("0")]
    [DataRow("4")]
    [DataRow("2.0")]
    [DataRow("abc")]
    [DataRow("99999999999999999999")]
    public void ABadSizeIsAProblem(string size)
    {
        var args = LaunchArgs.Parse(["--map", "--size", size], null);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--size");
        args.Size.Should().BeNull();
    }

    [TestMethod]
    [DataRow("--check", "--map")]
    [DataRow("--map", "--seed-info")]
    [DataRow("--seed-info", "--check")]
    public void TwoDifferentModeFlagsAreAProblemAndSelectNoMode(string first, string second)
    {
        var args = LaunchArgs.Parse([first, second], null);

        args.Problems.Should().HaveCount(1);
        args.Mode.Should().Be(LaunchMode.Browser);
    }

    [TestMethod]
    [DataRow("--check")]
    [DataRow("")]
    public void SeedAndSizeWithTheCheckOrTheBrowserAreProblems(string mode)
    {
        string[] flags = mode.Length > 0 ? [mode] : [];
        var seedArgs = LaunchArgs.Parse([.. flags, "--seed", "1234567812345678"], null);
        var sizeArgs = LaunchArgs.Parse([.. flags, "--size", "2"], null);

        seedArgs.Problems.Should().HaveCount(1);
        seedArgs.Problems[0].Should().Contain("--seed");
        sizeArgs.Problems.Should().HaveCount(1);
        sizeArgs.Problems[0].Should().Contain("--size");
    }

    [TestMethod]
    public void ThePlayFlagGivesTheScriptPath()
    {
        var args = LaunchArgs.Parse(["--map", "--play", "play/zoom.play"], null, movieMaker: true, PlayWindow);

        args.Problems.Should().BeEmpty();
        args.Play.Should().Be("play/zoom.play");
    }

    [TestMethod]
    public void ThePlayFlagWithTheGameViewFlagGivesTheGameViewAndTheScriptPath()
    {
        var args = LaunchArgs.Parse(["--game-view", "--play", "play/loop.play"], null, movieMaker: true, PlayWindow);

        args.Problems.Should().BeEmpty();
        args.Mode.Should().Be(LaunchMode.GameView);
        args.Play.Should().Be("play/loop.play");
    }

    [TestMethod]
    public void ThePlayFlagWithTheGameViewFlagKeepsTheSeedAndSize()
    {
        var args = LaunchArgs.Parse(
            ["--game-view", "--play", "play/loop.play", "--seed", "1234567812345678", "--size", "2"],
            null,
            movieMaker: true,
            PlayWindow
        );

        args.Problems.Should().BeEmpty();
        args.SeedText.Should().Be("1234567812345678");
        args.Size!.Value.Should().Be(2);
    }

    [TestMethod]
    [DataRow(["--play", "play/zoom.play"])]
    [DataRow(["--check", "--play", "play/zoom.play"])]
    [DataRow(["--seed-info", "--seed", "1234567812345678", "--play", "play/zoom.play"])]
    public void ThePlayFlagWithoutTheMapOrGameViewFlagIsAProblemNamingBoth(string[] given)
    {
        var args = LaunchArgs.Parse(given, null, movieMaker: true, PlayWindow);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--play");
        args.Problems[0].Should().Contain("--map");
        args.Problems[0].Should().Contain("--game-view");
    }

    [TestMethod]
    public void ThePlayFlagWithTheGameViewFlagWithoutMovieMakerIsAProblem()
    {
        var args = LaunchArgs.Parse(["--game-view", "--play", "play/loop.play"], null);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--write-movie");
    }

    [TestMethod]
    public void ThePlayFlagWithoutAValueIsAProblem()
    {
        var args = LaunchArgs.Parse(["--map", "--play"], null, movieMaker: true, PlayWindow);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--play needs a value");
        args.Play.Should().BeNull();
    }

    [TestMethod]
    [DataRow("--seed", "1", "9")]
    [DataRow("--seed", "1", "bad")]
    [DataRow("--size", "1", "2")]
    [DataRow("--size", "1", "9")]
    [DataRow("--play", "play/a.play", "play/b.play")]
    public void ARepeatedValueFlagIsAProblem(string flag, string first, string second)
    {
        var args = LaunchArgs.Parse(["--map", flag, first, flag, second], null, movieMaker: true, PlayWindow);

        string.Join("; ", args.Problems).Should().Contain($"repeated {flag}");
    }

    [TestMethod]
    [DataRow(["--map", "--play", "play/zoom.play", "--minimized"])]
    [DataRow(["--minimized", "--layout", "layouts/carrier.jsonc", "--play", "play/zoom.play"])]
    public void TheMinimizedFlagWithThePlayFlagMinimizesThePlayRun(string[] given)
    {
        var args = LaunchArgs.Parse(given, null, movieMaker: true, PlayWindow);

        args.Problems.Should().BeEmpty();
        args.Minimized.Should().BeTrue();
        args.Play.Should().NotBeNull();
    }

    [TestMethod]
    public void WithoutTheMinimizedFlagAPlayRunIsNotMinimized() =>
        LaunchArgs
            .Parse(["--map", "--play", "play/zoom.play"], null, movieMaker: true, PlayWindow)
            .Minimized.Should()
            .BeFalse();

    [TestMethod]
    [DataRow(["--map", "--minimized"])]
    [DataRow(["--minimized"])]
    [DataRow(["--game-view", "--minimized", "--seed", "1234567812345678"])]
    public void TheMinimizedFlagWithoutThePlayFlagIsAProblem(string[] given)
    {
        var args = LaunchArgs.Parse(given, null, movieMaker: true, PlayWindow);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--minimized needs --play");
    }

    [TestMethod]
    public void ARepeatedMinimizedFlagIsAProblem()
    {
        var args = LaunchArgs.Parse(
            ["--map", "--minimized", "--play", "play/zoom.play", "--minimized"],
            null,
            true,
            PlayWindow
        );

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("repeated --minimized");
    }

    // The flag takes no value, so a path after it is no value of it, and a value flag before it lacks its value.
    [TestMethod]
    public void TheMinimizedFlagTakesNoValueAndIsNoneOfAnotherFlag()
    {
        var after = LaunchArgs.Parse(
            ["--map", "--minimized", "--play", "play/zoom.play"],
            null,
            movieMaker: true,
            PlayWindow
        );
        var before = LaunchArgs.Parse(["--map", "--play", "--minimized"], null, movieMaker: true, PlayWindow);

        after.Play.Should().Be("play/zoom.play");
        after.Problems.Should().BeEmpty();
        before.Play.Should().BeNull();
        before.Problems.ToList().Should().Contain("--play needs a value");
    }

    [TestMethod]
    public void ThePlayFlagWithoutMovieMakerIsAProblem()
    {
        var args = LaunchArgs.Parse(["--map", "--play", "play/zoom.play"], null);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--write-movie");
    }

    [TestMethod]
    [DataRow(1152, 648)]
    [DataRow(1280, 700)]
    [DataRow(1280, 648)]
    [DataRow(1152, 720)]
    [DataRow(0, 0)]
    [DataRow(2560, 1440)]
    [DataRow(1600, 900)]
    [DataRow(1281, 720)]
    public void APlayRunWhoseWindowStartsAtAnotherSizeIsAProblemNamingTheProjectSetting(int width, int height)
    {
        var args = LaunchArgs.Parse(["--map", "--play", "play/zoom.play"], null, movieMaker: true, (width, height));

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("window_width_override.movie");
        args.Problems[0].Should().Contain($"{width} x {height}");
    }

    [TestMethod]
    public void APlayRunWithoutAStartWindowSizeIsAProblemNamingTheProjectSetting()
    {
        var args = LaunchArgs.Parse(["--map", "--play", "play/zoom.play"], null, movieMaker: true);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("window_width_override.movie");
    }

    [TestMethod]
    [DataRow(["--map", "--play"])]
    [DataRow(["--map", "--play", ""])]
    [DataRow(["--map", "--play", "play/a.play", "--play", "play/b.play"])]
    [DataRow(["--layout", "a.jsonc", "--play", "play/a.play"])]
    [DataRow(["--game-view", "--play", "play/a.play"])]
    [DataRow(["--check", "--play", "play/a.play"])]
    public void EveryFormOfAPlayLaunchRefusesAnotherStartWindowSize(string[] given)
    {
        var args = LaunchArgs.Parse(given, null, movieMaker: true, (1152, 648));

        args.Problems.Any(p => p.Contains("window_width_override.movie"))
            .Should()
            .BeTrue(because: string.Join("; ", args.Problems));
    }

    [TestMethod]
    public void APlayRunWithoutMovieMakerReportsTheMovieMakerProblemAlone()
    {
        var args = LaunchArgs.Parse(["--map", "--play", "play/zoom.play"], null, movieMaker: false, (1152, 648));

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--write-movie");
    }

    [TestMethod]
    [DataRow(["--game", "/siedler"])]
    [DataRow(["--map"])]
    [DataRow(["--game-view"])]
    [DataRow(["--check"])]
    [DataRow(["--seed-info", "--seed", "1234567812345678"])]
    [DataRow(["--layout", "a.jsonc"])]
    public void ALaunchWithoutAPlayScriptHasNoProblemAtAnyStartWindowSize(string[] given)
    {
        LaunchArgs.Parse(given, null, movieMaker: true, (1152, 648)).Problems.Should().BeEmpty();
        LaunchArgs.Parse(given, null, movieMaker: false, (0, 0)).Problems.Should().BeEmpty();
        LaunchArgs.Parse(given, null).Problems.Should().BeEmpty();
    }

    // Movie Maker takes its frame size from these project settings and starts the window at it; the movie feature tag
    // keeps every launch without Movie Maker at the default window size.
    [TestMethod]
    public void TheProjectStartsAMovieMakerWindowAtThePlayWindowSize()
    {
        var lines = File.ReadAllLines(Path.Combine(PythonTool.RepoRoot(), "project.godot"));

        lines.Should().Contain($"window/size/window_width_override.movie={LaunchArgs.PlayWindowWidth}");
        lines.Should().Contain($"window/size/window_height_override.movie={LaunchArgs.PlayWindowHeight}");
        lines
            .Any(l => l.StartsWith("window/size/") && !l.Contains(".movie="))
            .Should()
            .BeFalse(because: "a window size key without the movie tag");
    }

    [TestMethod]
    public void AStartWindowSizeProblemJoinsTheOtherProblemsInOneBadArgumentReport()
    {
        var args = LaunchArgs.Parse(
            ["--map", "--play", "play/zoom.play", "--bogus"],
            null,
            movieMaker: true,
            (1152, 648)
        );

        var bad = MapLaunch.BadArgument(args)!;

        args.Problems.Should().HaveCount(2);
        bad.Code.Should().Be(LaunchArgs.BadArgumentExitCode);
        bad.Message.Should().Contain("unknown flag --bogus; ");
        bad.Message.Should().Contain("window_width_override.movie");
    }

    [TestMethod]
    public void TheLayoutFlagSelectsTheGameViewAndNamesTheFile()
    {
        var args = LaunchArgs.Parse(["--layout", "layouts/a.jsonc", "--game", "/siedler"], null);

        args.Mode.Should().Be(LaunchMode.GameView);
        args.Layout.Should().Be("layouts/a.jsonc");
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void TheLayoutFlagWithTheGameViewFlagGivesTheGameViewAndNoProblem()
    {
        var args = LaunchArgs.Parse(["--game-view", "--layout", "a.jsonc"], null);

        args.Mode.Should().Be(LaunchMode.GameView);
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void TheLayoutFlagWithAPlayScriptIsNoProblem()
    {
        var args = LaunchArgs.Parse(
            ["--layout", "a.jsonc", "--play", "play/a.play"],
            null,
            movieMaker: true,
            PlayWindow
        );

        args.Play.Should().Be("play/a.play");
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void TheGameViewFlagWithoutALayoutHasNoLayout()
    {
        var args = LaunchArgs.Parse(["--game-view", "--seed", "1234567812345678"], null);

        args.Layout.Should().BeNull();
        args.Mode.Should().Be(LaunchMode.GameView);
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("--seed", "1234567812345678")]
    [DataRow("--size", "2")]
    public void TheLayoutFlagWithTheSeedOrSizeFlagIsAProblem(string flag, string value)
    {
        var args = LaunchArgs.Parse(["--layout", "a.jsonc", flag, value], null);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain(flag);
        args.Problems[0].Should().Contain("--layout");
    }

    [TestMethod]
    [DataRow("--map")]
    [DataRow("--check")]
    [DataRow("--seed-info")]
    public void TheLayoutFlagWithAnotherModeFlagIsAProblem(string other)
    {
        var args = LaunchArgs.Parse(["--layout", "a.jsonc", other], null);

        args.Problems.ToList().Should().Contain($"--layout starts the game view, it does not go with {other}");
    }

    [TestMethod]
    public void ARepeatedLayoutFlagIsAProblem()
    {
        var args = LaunchArgs.Parse(["--layout", "a.jsonc", "--layout", "b.jsonc"], null);

        string.Join("; ", args.Problems).Should().Contain("repeated --layout");
    }

    [TestMethod]
    public void TheLayoutFlagAtTheEndWithoutAValueIsAProblem()
    {
        var args = LaunchArgs.Parse(["--layout"], null);

        string.Join("; ", args.Problems).Should().Contain("--layout needs a value");
    }

    [TestMethod]
    [DataRow("--map")]
    [DataRow("--game-view")]
    public void TheLayoutFlagBeforeAnotherFlagWithoutAValueIsAProblem(string next)
    {
        var args = LaunchArgs.Parse(["--layout", next], null);

        string.Join("; ", args.Problems).Should().Contain("--layout needs a value");
    }

    [TestMethod]
    public void WithoutTheContentSetFlagTheSetIsTheHistoryEdition()
    {
        var args = LaunchArgs.Parse(["--map"], null);

        args.ContentSet.Should().Be(ContentSetName.HistoryEdition);
    }

    [TestMethod]
    [DataRow("history-edition", ContentSetName.HistoryEdition)]
    [DataRow("basic", ContentSetName.Basic)]
    public void TheContentSetFlagNamesTheSet(string name, ContentSetName set)
    {
        var args = LaunchArgs.Parse(["--map", "--content-set", name], null);

        args.ContentSet.Should().Be(set);
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow(new[] { "--map", "--content-set", "retro" }, "bad --content-set 'retro'")]
    [DataRow(new[] { "--map", "--content-set" }, "--content-set needs a value")]
    [DataRow(new[] { "--content-set", "--map" }, "--content-set needs a value")]
    [DataRow(new[] { "--map", "--content-set", "basic", "--content-set", "basic" }, "repeated --content-set")]
    [DataRow(new[] { "--content-set", "basic" }, "--content-set does not apply to the asset browser")]
    [DataRow(new[] { "--content-set", "history-edition" }, "--content-set does not apply to the asset browser")]
    [DataRow(new[] { "--check", "--content-set", "basic" }, "--content-set does not apply to --check")]
    [DataRow(new[] { "--check", "--content-set", "history-edition" }, "--content-set does not apply to --check")]
    public void ABadContentSetArgumentIsAProblemThatNamesTheKnownSets(string[] flags, string reason)
    {
        var args = LaunchArgs.Parse(flags, null);

        var problems = string.Join("; ", args.Problems);
        problems.Should().Contain(reason);
        problems.Should().Contain("basic, history-edition");
    }

    [TestMethod]
    public void TheGraphicsFlagIsRefusedWithAMessageThatNamesTheContentSetFlag()
    {
        var args = LaunchArgs.Parse(["--map", "--graphics", "basic"], null);

        string.Join("; ", args.Problems).Should().Contain("--graphics is gone, use --content-set");
    }

    [TestMethod]
    [DataRow("--game-view")]
    [DataRow("--map")]
    public void TheContentSetFlagGoesWithTheMapViewAndTheGameView(string mode)
    {
        var args = LaunchArgs.Parse([mode, "--content-set", "basic"], null);

        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("basic")]
    [DataRow("history-edition")]
    public void TheContentSetFlagGoesWithSeedInfo(string set)
    {
        var args = LaunchArgs.Parse(["--seed-info", "--seed", "1234567812345678", "--content-set", set], null);

        args.Problems.Should().BeEmpty();
        args.Mode.Should().Be(LaunchMode.SeedInfo);
    }

    [TestMethod]
    [DataRow("--map")]
    [DataRow("--game-view")]
    [DataRow("--layout")]
    public void SiedlerDirInTheEnvironmentIsIgnoredOnTheBasicSet(string mode)
    {
        var args = LaunchArgs.Parse(
            mode == "--layout" ? [mode, "a.jsonc", "--content-set", "basic"] : [mode, "--content-set", "basic"],
            "/env/install"
        );

        args.Game.Should().BeNull();
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("--game", "/siedler")]
    [DataRow("--game", "/siedler", "--game", "/other")]
    [DataRow("--game", "")]
    [DataRow("--game")]
    public void AnExplicitGameFlagIsABadArgumentOnTheBasicSet(params string[] game)
    {
        var args = LaunchArgs.Parse(["--map", "--content-set", "basic", .. game], "/env/install");

        string.Join("; ", args.Problems)
            .Should()
            .Contain("--game does not apply to --content-set basic, which reads no install");
        args.Game.Should().BeNull();
    }

    [TestMethod]
    public void TheGameFlagStillNamesTheInstallOnTheHistoryEdition()
    {
        var args = LaunchArgs.Parse(["--map", "--content-set", "history-edition", "--game", "/siedler"], null);

        args.Problems.Should().BeEmpty();
        args.Game.Should().Be("/siedler");
    }

    [TestMethod]
    public void TheContentSetFlagGoesWithALayout()
    {
        var args = LaunchArgs.Parse(["--layout", "a.jsonc", "--content-set", "basic"], null);

        args.Problems.Should().BeEmpty();
        args.Mode.Should().Be(LaunchMode.GameView);
    }

    // Sweep #244 F90-F93. The rule is the one LaunchArgs documents: an empty --game value is no value, a repeated --game
    // keeps the first, a stray argument is ignored, a size is digits only.
    [TestMethod]
    [DataRow(null)]
    [DataRow("/env/install")]
    public void AnEmptyGameValueIsOneProblemAndNoInstallWhateverTheEnvironmentHolds(string? env)
    {
        var args = LaunchArgs.Parse(["--game", ""], env);

        args.Problems.ToArray().Should().Equal(["--game needs a value"]);
        args.Game.Should().BeNull();
    }

    [TestMethod]
    [DataRow("--play")]
    [DataRow("--layout")]
    public void AnEmptyPlayOrLayoutValueIsOneProblemLikeAnEmptyGame(string flag)
    {
        var args = LaunchArgs.Parse(["--map", flag, ""], null, movieMaker: true, PlayWindow);

        args.Problems.Contains($"{flag} needs a value").Should().BeTrue();
        (flag == "--play" ? args.Play : args.Layout).Should().BeNull();
    }

    [TestMethod]
    public void ARepeatedGameFlagKeepsTheFirstAndIsNoProblem()
    {
        var args = LaunchArgs.Parse(["--game", "a", "--game", "b"], "/env/install");

        args.Game.Should().Be("a");
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void AnEmptyFirstGameFlagIsKeptAndTheSecondIsIgnored()
    {
        var args = LaunchArgs.Parse(["--game", "", "--game", "x"], "/env/install");

        args.Problems.ToArray().Should().Equal(["--game needs a value"]);
        args.Game.Should().BeNull();
    }

    [TestMethod]
    public void AStrayPositionalArgumentIsIgnored()
    {
        var args = LaunchArgs.Parse(["stray", "--map", "other"], null);

        args.Problems.Should().BeEmpty();
        args.Mode.Should().Be(LaunchMode.Map);
    }

    [TestMethod]
    [DataRow("+1")]
    [DataRow(" 1")]
    [DataRow("1 ")]
    [DataRow("-1")]
    public void ASignedOrSpacedSizeIsOneProblemNamingIt(string size)
    {
        var args = LaunchArgs.Parse(["--map", "--size", size], null);

        args.Problems.ToArray().Should().Equal([$"bad --size '{size}': not a size number, use 1, 2 or 3"]);
        args.Size.Should().BeNull();
    }

    // The free-game screen's bar sets the human's start stock level from 0 to 40 (docs/rules/castle.md); --stock stands in for it.
    [TestMethod]
    [DataRow("0", 0)]
    [DataRow("40", 40)]
    public void AStockLevelFrom0To40IsTakenByTheGameView(string value, int level)
    {
        var args = LaunchArgs.Parse(["--game-view", "--stock", value], null);

        args.Problems.Should().BeEmpty();
        args.Stock.Should().Be(level);
    }

    [TestMethod]
    public void NoStockFlagLeavesTheLevelToTheSeed()
    {
        LaunchArgs.Parse(["--game-view"], null).Stock.Should().BeNull();
    }

    [TestMethod]
    [DataRow("41")]
    [DataRow("-1")]
    [DataRow("ten")]
    public void AStockOutside0To40IsOneProblemNamingIt(string value)
    {
        var args = LaunchArgs.Parse(["--game-view", "--stock", value], null);

        args.Problems.ToArray().Should().Equal([$"bad --stock '{value}': not a start stock level, use 0 to 40"]);
        args.Stock.Should().BeNull();
    }

    [TestMethod]
    [DataRow("--game-view --stock")]
    [DataRow("--stock --game-view")]
    public void AStockWithoutAValueIsOneProblem(string arguments)
    {
        var args = LaunchArgs.Parse(arguments.Split(' '), null);

        args.Problems.ToArray().Should().Equal(["--stock needs a value"]);
        args.Mode.Should().Be(LaunchMode.GameView);
    }

    [TestMethod]
    [DataRow("--map")]
    [DataRow("--check")]
    [DataRow("--layout x.layout")]
    [DataRow("--seed-info --seed 1234567812345678")]
    [DataRow("")]
    public void AStockOutsideTheGameViewIsAProblem(string mode)
    {
        var args = LaunchArgs.Parse([.. mode.Split(' ', StringSplitOptions.RemoveEmptyEntries), "--stock", "10"], null);

        args.Problems.Contains("--stock applies to --game-view without --layout only").Should().BeTrue();
    }

    [TestMethod]
    public void AStockWithTwoModeFlagsGivesOnlyTheConflict()
    {
        var args = LaunchArgs.Parse(["--game-view", "--map", "--stock", "10"], null);

        args.Problems.ToArray().Should().Equal(["--game-view and --map are different modes, give only one"]);
    }

    [TestMethod]
    public void ARepeatedStockIsAProblem()
    {
        var args = LaunchArgs.Parse(["--game-view", "--stock", "10", "--stock", "20"], null);

        args.Problems.ToArray().Should().Equal(["repeated --stock"]);
    }

    // The free-game screen's bar sets the human's settler rate from 0 to 40 (docs/rules/new-settlers.md); --rate stands in for it.
    [TestMethod]
    [DataRow("0", 0)]
    [DataRow("40", 40)]
    public void ASettlerRateFrom0To40IsTakenByTheGameView(string value, int rate)
    {
        var args = LaunchArgs.Parse(["--game-view", "--rate", value], null);

        args.Problems.Should().BeEmpty();
        args.Rate.Should().Be(rate);
    }

    [TestMethod]
    public void NoRateFlagLeavesTheRateToTheSeed()
    {
        LaunchArgs.Parse(["--game-view"], null).Rate.Should().BeNull();
    }

    [TestMethod]
    [DataRow("41")]
    [DataRow("-1")]
    [DataRow("+3")]
    [DataRow("x")]
    public void ARateOutside0To40IsOneProblemNamingIt(string value)
    {
        var args = LaunchArgs.Parse(["--game-view", "--rate", value], null);

        args.Problems.ToArray().Should().Equal([$"bad --rate '{value}': not a settler rate, use 0 to 40"]);
        args.Rate.Should().BeNull();
    }

    [TestMethod]
    [DataRow("--game-view --rate")]
    [DataRow("--rate --game-view")]
    public void ARateWithoutAValueIsOneProblem(string arguments)
    {
        var args = LaunchArgs.Parse(arguments.Split(' '), null);

        args.Problems.ToArray().Should().Equal(["--rate needs a value"]);
        args.Mode.Should().Be(LaunchMode.GameView);
    }

    [TestMethod]
    [DataRow("--map")]
    [DataRow("--check")]
    [DataRow("--layout x.layout")]
    [DataRow("--seed-info --seed 1234567812345678")]
    [DataRow("")]
    public void ARateOutsideTheGameViewIsAProblem(string mode)
    {
        var args = LaunchArgs.Parse([.. mode.Split(' ', StringSplitOptions.RemoveEmptyEntries), "--rate", "10"], null);

        args.Problems.Contains("--rate applies to --game-view without --layout only").Should().BeTrue();
    }

    [TestMethod]
    public void ARepeatedRateIsAProblem()
    {
        var args = LaunchArgs.Parse(["--game-view", "--rate", "10", "--rate", "20"], null);

        args.Problems.ToArray().Should().Equal(["repeated --rate"]);
    }

    [TestMethod]
    public void ARateAndAStockTogetherAreTaken()
    {
        var args = LaunchArgs.Parse(["--game-view", "--stock", "5", "--rate", "30"], null);

        args.Problems.Should().BeEmpty();
        ((args.Stock, args.Rate)).Should().Be((5, 30));
    }
}
