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

    // The content flag every mode needs; a test of another flag appends it, and the parse never opens the folder.
    static readonly string[] Content = ["--content", "/sets/any"];

    [TestMethod]
    public void WithoutAModeFlagTheModeIsTheAssetBrowser()
    {
        var args = LaunchArgs.Parse([.. Content]);

        args.Mode.Should().Be(LaunchMode.Browser);
    }

    [TestMethod]
    public void TheCheckFlagSelectsTheAssetCheck()
    {
        var args = LaunchArgs.Parse(["--check", .. Content]);

        args.Mode.Should().Be(LaunchMode.Check);
    }

    [TestMethod]
    public void TheContentFlagNamesTheContentFolder()
    {
        var args = LaunchArgs.Parse(["--map", "--content", "/sets/mine"]);

        args.Content.Should().Be("/sets/mine");
        args.Problems.Should().BeEmpty();
    }

    // ADR 0025: every mode opens content, so every mode needs the folder; the launch reads no environment variable for it.
    [TestMethod]
    [DataRow(["stray"])]
    [DataRow(["--check"])]
    [DataRow(["--map"])]
    [DataRow(["--game-view"])]
    [DataRow(["--layout", "a.jsonc"])]
    [DataRow(["--seed-info", "--seed", "1234567812345678"])]
    public void EveryModeWithoutTheContentFlagIsOneProblemNamingIt(string[] mode)
    {
        var args = LaunchArgs.Parse(mode);

        args.Content.Should().BeNull();
        args.Problems.ToArray()
            .Should()
            .Equal(["--content <folder> is missing: it names the folder of the content set"]);
    }

    [TestMethod]
    [DataRow(new[] { "--map", "--content" }, "--content needs a value")]
    [DataRow(new[] { "--content", "--map" }, "--content needs a value")]
    [DataRow(new[] { "--map", "--content", "" }, "--content needs a value")]
    [DataRow(new[] { "--map", "--content", "a", "--content", "b" }, "repeated --content")]
    [DataRow(new[] { "--map", "--content", "a", "--content", "a" }, "repeated --content")]
    public void ABadContentFlagIsOneProblemAndNeverAPath(string[] given, string problem)
    {
        var args = LaunchArgs.Parse(given);

        args.Problems.ToArray().Should().Equal([problem]);
    }

    [TestMethod]
    public void AContentFlagBeforeAModeFlagLeavesTheModeSelected()
    {
        var args = LaunchArgs.Parse(["--content", "--check"]);

        args.Content.Should().BeNull();
        args.Mode.Should().Be(LaunchMode.Check);
    }

    // The retired flags of ADR 0018 and before are unknown flags: no alias maps them, and no message points from them.
    [TestMethod]
    [DataRow("--content-set", "basic")]
    [DataRow("--game", "/siedler")]
    [DataRow("--graphics", "x")]
    public void ARetiredFlagIsAnUnknownFlag(string flag, string value)
    {
        var args = LaunchArgs.Parse(["--map", flag, value, .. Content]);

        args.Problems.ToArray().Should().Equal([$"unknown flag {flag}"]);
    }

    [TestMethod]
    public void TheMapFlagSelectsTheMapView()
    {
        var args = LaunchArgs.Parse(["--map", .. Content]);

        args.Mode.Should().Be(LaunchMode.Map);
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void AModeFlagAfterTheContentFlagIsNeverItsValue()
    {
        var args = LaunchArgs.Parse(["--content", "--map"]);

        args.Content.Should().BeNull();
        args.Problems.Should().HaveCount(1);
        args.Mode.Should().Be(LaunchMode.Map);
    }

    [TestMethod]
    public void TwoModeFlagsAreAProblem()
    {
        var args = LaunchArgs.Parse(["--check", "--map", "--content", "/sets/mine"]);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--check");
        args.Problems[0].Should().Contain("--map");
        args.Content.Should().Be("/sets/mine");
    }

    [TestMethod]
    public void ARepeatedModeFlagIsNoConflict()
    {
        var args = LaunchArgs.Parse(["--map", "--map", .. Content]);

        args.Problems.Should().BeEmpty();
        args.Mode.Should().Be(LaunchMode.Map);
    }

    [TestMethod]
    public void AModeFlagInsideAPathIsNotAMode()
    {
        var args = LaunchArgs.Parse(["--content", "/siedler/--map"]);

        args.Mode.Should().Be(LaunchMode.Browser);
        args.Content.Should().Be("/siedler/--map");
    }

    [TestMethod]
    public void TheGameViewFlagSelectsTheGame()
    {
        var args = LaunchArgs.Parse(["--game-view", .. Content]);

        args.Mode.Should().Be(LaunchMode.GameView);
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("--map")]
    [DataRow("--game-view")]
    public void TheSeedAndSizeFlagsGiveTheMapsSeedAndSize(string mode)
    {
        var args = LaunchArgs.Parse([mode, "--seed", "1234567812345678", "--size", "2", .. Content]);

        args.Problems.Should().BeEmpty();
        args.SeedText.Should().Be("1234567812345678");
        (args.Size?.Value).Should().Be(2);
        args.Seed.Should().NotBeNull();
    }

    [TestMethod]
    public void BothSpellingsOfOneSeedParseToTheSameSeed()
    {
        var plain = LaunchArgs.Parse(["--map", "--seed", "1234567812345678", .. Content]);
        var grouped = LaunchArgs.Parse(["--map", "--seed", "1234 5678 1234 5678", .. Content]);

        grouped.Problems.Should().BeEmpty();
        grouped.Seed.Should().Be(plain.Seed);
    }

    [TestMethod]
    public void WithoutSeedAndSizeFlagsTheyAreNull()
    {
        var args = LaunchArgs.Parse(["--map", .. Content]);

        args.Seed.Should().BeNull();
        args.SeedText.Should().BeNull();
        args.Size.Should().BeNull();
    }

    [TestMethod]
    public void TheSeedInfoFlagSelectsTheSeedInfoMode()
    {
        var args = LaunchArgs.Parse(["--seed-info", "--seed", "1234567812345678", "--size", "3", .. Content]);

        args.Mode.Should().Be(LaunchMode.SeedInfo);
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("--map")]
    [DataRow("--check")]
    public void TheGameViewFlagWithAnotherModeFlagIsAProblemAndSelectsNoMode(string other)
    {
        var args = LaunchArgs.Parse(["--game-view", other, .. Content]);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--game-view");
        args.Problems[0].Should().Contain(other);
        args.Mode.Should().Be(LaunchMode.Browser);
    }

    [TestMethod]
    public void SeedInfoWithoutASeedIsAProblem()
    {
        var args = LaunchArgs.Parse(["--seed-info", "--size", "2", .. Content]);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--seed-info needs --seed");
    }

    [TestMethod]
    [DataRow("--seed")]
    [DataRow("--size")]
    public void AFlagWithoutAValueIsAProblem(string flag)
    {
        var args = LaunchArgs.Parse(["--map", flag, .. Content]);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain(flag);
    }

    [TestMethod]
    public void AFlagBeforeAnotherFlagHasNoValue()
    {
        var args = LaunchArgs.Parse(["--map", "--seed", "--size", "2", .. Content]);

        args.Problems.Should().HaveCount(1);
        (args.Size?.Value).Should().Be(2);
    }

    [TestMethod]
    public void AnUnknownFlagIsAProblem()
    {
        var args = LaunchArgs.Parse(["--map", "--bogus", .. Content]);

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
        var args = LaunchArgs.Parse(["--map", "--seed", seed, .. Content]);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--seed");
        args.Seed.Should().BeNull();
    }

    [TestMethod]
    public void AnUnquotedFourGroupSeedIsOneProblemAboutTheSeed()
    {
        var args = LaunchArgs.Parse(["--map", "--seed", "1234", "5678", "1234", "5678", .. Content]);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--seed");
    }

    [TestMethod]
    [DataRow("4", 128, 64)]
    [DataRow("8", 512, 256)]
    public void TheSizeFlagTakesALargeSize(string size, int width, int height)
    {
        var args = LaunchArgs.Parse(["--game-view", "--size", size, .. Content]);

        args.Problems.Should().BeEmpty();
        ((args.Size!.Width, args.Size.Height)).Should().Be((width, height));
    }

    [TestMethod]
    [DataRow("-1")]
    [DataRow("0")]
    [DataRow("9")]
    [DataRow("2.0")]
    [DataRow("abc")]
    [DataRow("99999999999999999999")]
    public void ABadSizeIsAProblem(string size)
    {
        var args = LaunchArgs.Parse(["--map", "--size", size, .. Content]);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--size").And.Contain("1 to 8");
        args.Size.Should().BeNull();
    }

    [TestMethod]
    [DataRow("--check", "--map")]
    [DataRow("--map", "--seed-info")]
    [DataRow("--seed-info", "--check")]
    public void TwoDifferentModeFlagsAreAProblemAndSelectNoMode(string first, string second)
    {
        var args = LaunchArgs.Parse([first, second, .. Content]);

        args.Problems.Should().HaveCount(1);
        args.Mode.Should().Be(LaunchMode.Browser);
    }

    [TestMethod]
    [DataRow("--check")]
    [DataRow("")]
    public void SeedAndSizeWithTheCheckOrTheBrowserAreProblems(string mode)
    {
        string[] flags = mode.Length > 0 ? [mode] : [];
        var seedArgs = LaunchArgs.Parse([.. flags, "--seed", "1234567812345678", .. Content]);
        var sizeArgs = LaunchArgs.Parse([.. flags, "--size", "2", .. Content]);

        seedArgs.Problems.Should().HaveCount(1);
        seedArgs.Problems[0].Should().Contain("--seed");
        sizeArgs.Problems.Should().HaveCount(1);
        sizeArgs.Problems[0].Should().Contain("--size");
    }

    [TestMethod]
    public void ThePlayFlagGivesTheScriptPath()
    {
        var args = LaunchArgs.Parse(["--map", "--play", "play/zoom.play", .. Content], movieMaker: true, PlayWindow);

        args.Problems.Should().BeEmpty();
        args.Play.Should().Be("play/zoom.play");
    }

    [TestMethod]
    public void ThePlayFlagWithTheGameViewFlagGivesTheGameViewAndTheScriptPath()
    {
        var args = LaunchArgs.Parse(
            ["--game-view", "--play", "play/loop.play", .. Content],
            movieMaker: true,
            PlayWindow
        );

        args.Problems.Should().BeEmpty();
        args.Mode.Should().Be(LaunchMode.GameView);
        args.Play.Should().Be("play/loop.play");
    }

    [TestMethod]
    public void ThePlayFlagWithTheGameViewFlagKeepsTheSeedAndSize()
    {
        var args = LaunchArgs.Parse(
            ["--game-view", "--play", "play/loop.play", "--seed", "1234567812345678", "--size", "2", .. Content],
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
        var args = LaunchArgs.Parse([.. given, .. Content], movieMaker: true, PlayWindow);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--play");
        args.Problems[0].Should().Contain("--map");
        args.Problems[0].Should().Contain("--game-view");
    }

    [TestMethod]
    public void ThePlayFlagWithTheGameViewFlagWithoutMovieMakerIsAProblem()
    {
        var args = LaunchArgs.Parse(["--game-view", "--play", "play/loop.play", .. Content]);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--write-movie");
    }

    [TestMethod]
    public void ThePlayFlagWithoutAValueIsAProblem()
    {
        var args = LaunchArgs.Parse(["--map", "--play", .. Content], movieMaker: true, PlayWindow);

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
        var args = LaunchArgs.Parse(["--map", flag, first, flag, second, .. Content], movieMaker: true, PlayWindow);

        string.Join("; ", args.Problems).Should().Contain($"repeated {flag}");
    }

    [TestMethod]
    [DataRow(["--map", "--play", "play/zoom.play", "--minimized"])]
    [DataRow(["--minimized", "--layout", "layouts/carrier.jsonc", "--play", "play/zoom.play"])]
    public void TheMinimizedFlagWithThePlayFlagMinimizesThePlayRun(string[] given)
    {
        var args = LaunchArgs.Parse([.. given, .. Content], movieMaker: true, PlayWindow);

        args.Problems.Should().BeEmpty();
        args.Minimized.Should().BeTrue();
        args.Play.Should().NotBeNull();
    }

    [TestMethod]
    public void WithoutTheMinimizedFlagAPlayRunIsNotMinimized() =>
        LaunchArgs
            .Parse(["--map", "--play", "play/zoom.play", .. Content], movieMaker: true, PlayWindow)
            .Minimized.Should()
            .BeFalse();

    [TestMethod]
    [DataRow(["--map", "--minimized"])]
    [DataRow(["--minimized"])]
    [DataRow(["--game-view", "--minimized", "--seed", "1234567812345678"])]
    public void TheMinimizedFlagWithoutThePlayFlagIsAProblem(string[] given)
    {
        var args = LaunchArgs.Parse([.. given, .. Content], movieMaker: true, PlayWindow);

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--minimized needs --play");
    }

    [TestMethod]
    public void ARepeatedMinimizedFlagIsAProblem()
    {
        var args = LaunchArgs.Parse(
            ["--map", "--minimized", "--play", "play/zoom.play", "--minimized", .. Content],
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
            ["--map", "--minimized", "--play", "play/zoom.play", .. Content],
            movieMaker: true,
            PlayWindow
        );
        var before = LaunchArgs.Parse(["--map", "--play", "--minimized", .. Content], movieMaker: true, PlayWindow);

        after.Play.Should().Be("play/zoom.play");
        after.Problems.Should().BeEmpty();
        before.Play.Should().BeNull();
        before.Problems.ToList().Should().Contain("--play needs a value");
    }

    [TestMethod]
    public void ThePlayFlagWithoutMovieMakerIsAProblem()
    {
        var args = LaunchArgs.Parse(["--map", "--play", "play/zoom.play", .. Content]);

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
        var args = LaunchArgs.Parse(
            ["--map", "--play", "play/zoom.play", .. Content],
            movieMaker: true,
            (width, height)
        );

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("window_width_override.movie");
        args.Problems[0].Should().Contain($"{width} x {height}");
    }

    [TestMethod]
    public void APlayRunWithoutAStartWindowSizeIsAProblemNamingTheProjectSetting()
    {
        var args = LaunchArgs.Parse(["--map", "--play", "play/zoom.play", .. Content], movieMaker: true);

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
        var args = LaunchArgs.Parse([.. given, .. Content], movieMaker: true, (1152, 648));

        args.Problems.Any(p => p.Contains("window_width_override.movie"))
            .Should()
            .BeTrue(because: string.Join("; ", args.Problems));
    }

    [TestMethod]
    public void APlayRunWithoutMovieMakerReportsTheMovieMakerProblemAlone()
    {
        var args = LaunchArgs.Parse(["--map", "--play", "play/zoom.play", .. Content], movieMaker: false, (1152, 648));

        args.Problems.Should().HaveCount(1);
        args.Problems[0].Should().Contain("--write-movie");
    }

    [TestMethod]
    [DataRow(["stray"])]
    [DataRow(["--map"])]
    [DataRow(["--game-view"])]
    [DataRow(["--check"])]
    [DataRow(["--seed-info", "--seed", "1234567812345678"])]
    [DataRow(["--layout", "a.jsonc"])]
    public void ALaunchWithoutAPlayScriptHasNoProblemAtAnyStartWindowSize(string[] given)
    {
        LaunchArgs.Parse([.. given, .. Content], movieMaker: true, (1152, 648)).Problems.Should().BeEmpty();
        LaunchArgs.Parse([.. given, .. Content], movieMaker: false, (0, 0)).Problems.Should().BeEmpty();
        LaunchArgs.Parse([.. given, .. Content]).Problems.Should().BeEmpty();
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
            ["--map", "--play", "play/zoom.play", "--bogus", .. Content],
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
        var args = LaunchArgs.Parse(["--layout", "layouts/a.jsonc", .. Content]);

        args.Mode.Should().Be(LaunchMode.GameView);
        args.Layout.Should().Be("layouts/a.jsonc");
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void TheLayoutFlagWithTheGameViewFlagGivesTheGameViewAndNoProblem()
    {
        var args = LaunchArgs.Parse(["--game-view", "--layout", "a.jsonc", .. Content]);

        args.Mode.Should().Be(LaunchMode.GameView);
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void TheLayoutFlagWithAPlayScriptIsNoProblem()
    {
        var args = LaunchArgs.Parse(
            ["--layout", "a.jsonc", "--play", "play/a.play", .. Content],
            movieMaker: true,
            PlayWindow
        );

        args.Play.Should().Be("play/a.play");
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void TheGameViewFlagWithoutALayoutHasNoLayout()
    {
        var args = LaunchArgs.Parse(["--game-view", "--seed", "1234567812345678", .. Content]);

        args.Layout.Should().BeNull();
        args.Mode.Should().Be(LaunchMode.GameView);
        args.Problems.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("--seed", "1234567812345678")]
    [DataRow("--size", "2")]
    public void TheLayoutFlagWithTheSeedOrSizeFlagIsAProblem(string flag, string value)
    {
        var args = LaunchArgs.Parse(["--layout", "a.jsonc", flag, value, .. Content]);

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
        var args = LaunchArgs.Parse(["--layout", "a.jsonc", other, .. Content]);

        args.Problems.ToList().Should().Contain($"--layout starts the game view, it does not go with {other}");
    }

    [TestMethod]
    public void ARepeatedLayoutFlagIsAProblem()
    {
        var args = LaunchArgs.Parse(["--layout", "a.jsonc", "--layout", "b.jsonc", .. Content]);

        string.Join("; ", args.Problems).Should().Contain("repeated --layout");
    }

    [TestMethod]
    public void TheLayoutFlagAtTheEndWithoutAValueIsAProblem()
    {
        var args = LaunchArgs.Parse(["--layout", .. Content]);

        string.Join("; ", args.Problems).Should().Contain("--layout needs a value");
    }

    [TestMethod]
    [DataRow("--map")]
    [DataRow("--game-view")]
    public void TheLayoutFlagBeforeAnotherFlagWithoutAValueIsAProblem(string next)
    {
        var args = LaunchArgs.Parse(["--layout", next, .. Content]);

        string.Join("; ", args.Problems).Should().Contain("--layout needs a value");
    }

    // Sweep #244 F90-F93. The rule is the one LaunchArgs documents: an empty value is no value, a stray argument is
    // ignored, a size is digits only.
    [TestMethod]
    [DataRow("--play")]
    [DataRow("--layout")]
    public void AnEmptyPlayOrLayoutValueIsOneProblemLikeAnEmptyContent(string flag)
    {
        var args = LaunchArgs.Parse(["--map", flag, "", .. Content], movieMaker: true, PlayWindow);

        args.Problems.Contains($"{flag} needs a value").Should().BeTrue();
        (flag == "--play" ? args.Play : args.Layout).Should().BeNull();
    }

    [TestMethod]
    public void AStrayPositionalArgumentIsIgnored()
    {
        var args = LaunchArgs.Parse(["stray", "--map", "other", .. Content]);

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
        var args = LaunchArgs.Parse(["--map", "--size", size, .. Content]);

        args.Problems.ToArray().Should().Equal([$"bad --size '{size}': not a size number, use 1 to 8"]);
        args.Size.Should().BeNull();
    }

    // The free-game screen's bar sets the human's start stock level from 0 to 40 (docs/rules/castle.md); --stock stands in for it.
    [TestMethod]
    [DataRow("0", 0)]
    [DataRow("40", 40)]
    public void AStockLevelFrom0To40IsTakenByTheGameView(string value, int level)
    {
        var args = LaunchArgs.Parse(["--game-view", "--stock", value, .. Content]);

        args.Problems.Should().BeEmpty();
        args.Stock.Should().Be(level);
    }

    [TestMethod]
    public void NoStockFlagLeavesTheLevelToTheSeed()
    {
        LaunchArgs.Parse(["--game-view", .. Content]).Stock.Should().BeNull();
    }

    [TestMethod]
    [DataRow("41")]
    [DataRow("-1")]
    [DataRow("ten")]
    public void AStockOutside0To40IsOneProblemNamingIt(string value)
    {
        var args = LaunchArgs.Parse(["--game-view", "--stock", value, .. Content]);

        args.Problems.ToArray().Should().Equal([$"bad --stock '{value}': not a start stock level, use 0 to 40"]);
        args.Stock.Should().BeNull();
    }

    [TestMethod]
    [DataRow("--game-view --stock")]
    [DataRow("--stock --game-view")]
    public void AStockWithoutAValueIsOneProblem(string arguments)
    {
        var args = LaunchArgs.Parse([.. arguments.Split(' '), .. Content]);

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
        var args = LaunchArgs.Parse([
            .. mode.Split(' ', StringSplitOptions.RemoveEmptyEntries),
            "--stock",
            "10",
            .. Content,
        ]);

        args.Problems.Contains("--stock applies to --game-view without --layout only").Should().BeTrue();
    }

    [TestMethod]
    public void AStockWithTwoModeFlagsGivesOnlyTheConflict()
    {
        var args = LaunchArgs.Parse(["--game-view", "--map", "--stock", "10", .. Content]);

        args.Problems.ToArray().Should().Equal(["--game-view and --map are different modes, give only one"]);
    }

    [TestMethod]
    public void ARepeatedStockIsAProblem()
    {
        var args = LaunchArgs.Parse(["--game-view", "--stock", "10", "--stock", "20", .. Content]);

        args.Problems.ToArray().Should().Equal(["repeated --stock"]);
    }

    // The free-game screen's bar sets the human's settler rate from 0 to 40 (docs/rules/new-settlers.md); --rate stands in for it.
    [TestMethod]
    [DataRow("0", 0)]
    [DataRow("40", 40)]
    public void ASettlerRateFrom0To40IsTakenByTheGameView(string value, int rate)
    {
        var args = LaunchArgs.Parse(["--game-view", "--rate", value, .. Content]);

        args.Problems.Should().BeEmpty();
        args.Rate.Should().Be(rate);
    }

    [TestMethod]
    public void NoRateFlagLeavesTheRateToTheSeed()
    {
        LaunchArgs.Parse(["--game-view", .. Content]).Rate.Should().BeNull();
    }

    [TestMethod]
    [DataRow("41")]
    [DataRow("-1")]
    [DataRow("+3")]
    [DataRow("x")]
    public void ARateOutside0To40IsOneProblemNamingIt(string value)
    {
        var args = LaunchArgs.Parse(["--game-view", "--rate", value, .. Content]);

        args.Problems.ToArray().Should().Equal([$"bad --rate '{value}': not a settler rate, use 0 to 40"]);
        args.Rate.Should().BeNull();
    }

    [TestMethod]
    [DataRow("--game-view --rate")]
    [DataRow("--rate --game-view")]
    public void ARateWithoutAValueIsOneProblem(string arguments)
    {
        var args = LaunchArgs.Parse([.. arguments.Split(' '), .. Content]);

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
        var args = LaunchArgs.Parse([
            .. mode.Split(' ', StringSplitOptions.RemoveEmptyEntries),
            "--rate",
            "10",
            .. Content,
        ]);

        args.Problems.Contains("--rate applies to --game-view without --layout only").Should().BeTrue();
    }

    [TestMethod]
    public void ARepeatedRateIsAProblem()
    {
        var args = LaunchArgs.Parse(["--game-view", "--rate", "10", "--rate", "20", .. Content]);

        args.Problems.ToArray().Should().Equal(["repeated --rate"]);
    }

    [TestMethod]
    public void ARateAndAStockTogetherAreTaken()
    {
        var args = LaunchArgs.Parse(["--game-view", "--stock", "5", "--rate", "30", .. Content]);

        args.Problems.Should().BeEmpty();
        ((args.Stock, args.Rate)).Should().Be((5, 30));
    }

    // The free-game screen sets each opponent's character and three bars from 0 to 40; --opponents stands in for it, in the order of the seats.
    [TestMethod]
    public void TheOpponentsTakeTheSeats1To3InTurn()
    {
        var args = LaunchArgs.Parse(["--game-view", "--opponents", "1:0:40:20,10:40:0:40,3:15:20:0", .. Content]);

        args.Problems.Should().BeEmpty();
        args.Opponents!.Select(seat =>
                (
                    seat.Player,
                    seat.Computer!.Value.Character.Value,
                    seat.Computer.Value.Intelligence.Value,
                    seat.StockLevel,
                    seat.SettlerRate
                )
            )
            .Should()
            .Equal((1, 1, 0, (byte?)40, (byte?)20), (2, 10, 40, (byte?)0, (byte?)40), (3, 3, 15, (byte?)20, (byte?)0));
    }

    // Null opponents are those of each game's world number, as a null stock level and rate are.
    [TestMethod]
    public void TheOpponentsComeFromTheWorldNumberOnlyWhereTheFlagSaysSeed()
    {
        var derived = LaunchArgs.Parse(["--game-view", "--opponents", "seed", .. Content]);

        derived.Problems.Should().BeEmpty();
        derived.Opponents.Should().BeNull();
        LaunchArgs.Parse(["--game-view", .. Content]).Opponents.Should().BeEmpty();
    }

    const string OpponentForm =
        "use seed alone, or for each opponent <character>:<intelligence>:<stock>:<rate>, a character from 1 to 10 and the others from 0 to 40";

    [TestMethod]
    [DataRow("--game-view --opponents 0:0:0:0", "bad --opponents '0:0:0:0': " + OpponentForm)]
    [DataRow("--game-view --opponents 11:0:0:0", "bad --opponents '11:0:0:0': " + OpponentForm)]
    [DataRow("--game-view --opponents 1:41:0:0", "bad --opponents '1:41:0:0': " + OpponentForm)]
    [DataRow("--game-view --opponents 1:0:41:0", "bad --opponents '1:0:41:0': " + OpponentForm)]
    [DataRow("--game-view --opponents 1:0:0:41", "bad --opponents '1:0:0:41': " + OpponentForm)]
    [DataRow("--game-view --opponents 1:0:0", "bad --opponents '1:0:0': " + OpponentForm)]
    [DataRow("--game-view --opponents 1:0:0:0:0", "bad --opponents '1:0:0:0:0': " + OpponentForm)]
    [DataRow("--game-view --opponents 1:x:0:0", "bad --opponents '1:x:0:0': " + OpponentForm)]
    [DataRow("--game-view --opponents 1:-1:0:0", "bad --opponents '1:-1:0:0': " + OpponentForm)]
    [DataRow("--game-view --opponents 1:0:0:0,2:0:0", "bad --opponents '2:0:0': " + OpponentForm)]
    [DataRow("--game-view --opponents seed,1:0:0:0", "bad --opponents 'seed': " + OpponentForm)]
    [DataRow("--map --opponents seed", "--opponents applies to --game-view without --layout only")]
    [DataRow("--game-view --opponents 1:0:0:0,", "bad --opponents '': " + OpponentForm)]
    [DataRow(
        "--game-view --opponents 1:0:0:0,2:0:0:0,3:0:0:0,4:0:0:0",
        "bad --opponents: 4 opponents, a game holds 1 to 3"
    )]
    [DataRow("--game-view --opponents 1:0:0:0 --opponents 2:0:0:0", "repeated --opponents")]
    [DataRow("--game-view --opponents", "--opponents needs a value")]
    [DataRow("--opponents --game-view", "--opponents needs a value")]
    [DataRow("--map --opponents 1:0:0:0", "--opponents applies to --game-view without --layout only")]
    [DataRow("--check --opponents 1:0:0:0", "--opponents applies to --game-view without --layout only")]
    [DataRow("--opponents 1:0:0:0", "--opponents applies to --game-view without --layout only")]
    [DataRow("--layout x.layout --opponents 1:0:0:0", "--opponents applies to --game-view without --layout only")]
    [DataRow("--game-view --map --opponents 1:0:0:0", "--game-view and --map are different modes, give only one")]
    public void ABadUseOfTheOpponentsFlagIsOneProblem(string arguments, string problem)
    {
        var args = LaunchArgs.Parse([.. arguments.Split(' '), .. Content]);

        args.Problems.ToArray().Should().Equal([problem]);
    }

    [TestMethod]
    [DataRow("--load 1", 1, null)]
    [DataRow("--game-view --load 10", 10, null)]
    [DataRow("--load 7 --saves /my/saves", 7, "/my/saves")]
    [DataRow("--game-view --saves /my/saves", null, "/my/saves")]
    [DataRow("--layout x.layout --saves /my/saves", null, "/my/saves")]
    public void TheLoadAndSavesFlagsSelectTheGameViewWithASlotAndAFolder(string arguments, int? slot, string? folder)
    {
        var args = LaunchArgs.Parse(
            [.. arguments.Split(' '), "--play", "x.play", .. Content],
            movieMaker: true,
            startWindow: PlayWindow
        );

        args.Problems.Should().BeEmpty();
        args.Mode.Should().Be(LaunchMode.GameView);
        ((args.Load, args.Saves)).Should().Be((slot, folder));
    }

    [TestMethod]
    [DataRow("--game-view --size 8 --saves a --measure 60", 60)]
    [DataRow("--game-view --saves a --measure 1", 1)]
    [DataRow("--load 1 --saves a --measure 600", 600)]
    [DataRow("--game-view --saves a", null)]
    public void TheMeasureFlagGivesTheSecondsAZoomLevelShows(string arguments, int? seconds)
    {
        var args = LaunchArgs.Parse([.. arguments.Split(' '), .. Content]);

        args.Problems.Should().BeEmpty();
        args.Mode.Should().Be(LaunchMode.GameView);
        args.Measure.Should().Be(seconds);
    }

    [TestMethod]
    [DataRow("--game-view --saves a --measure 0", "bad --measure '0': not a number of seconds, use 1 to 600")]
    [DataRow("--game-view --saves a --measure 601", "bad --measure '601': not a number of seconds, use 1 to 600")]
    [DataRow("--game-view --saves a --measure x", "bad --measure 'x': not a number of seconds, use 1 to 600")]
    [DataRow("--game-view --saves a --measure", "--measure needs a value")]
    [DataRow("--game-view --saves a --measure 1 --measure 2", "repeated --measure")]
    [DataRow(
        "--game-view --measure 1",
        "--measure needs --saves <folder>: it saves the measured game over the first slot there"
    )]
    [DataRow("--map --measure 1", "--measure applies to the game view only")]
    [DataRow("--measure 1", "--measure applies to the game view only")]
    [DataRow("--layout x --saves a --measure 1", "--measure does not apply to --layout")]
    public void ABadUseOfTheMeasureFlagIsOneProblem(string arguments, string problem)
    {
        var args = LaunchArgs.Parse([.. arguments.Split(' '), .. Content]);

        args.Problems.ToArray().Should().Equal([problem]);
    }

    // Movie Maker's frames run on a fixed step, so they tell nothing of the time a frame takes.
    [TestMethod]
    [DataRow("--game-view --saves a --measure 1")]
    [DataRow("--game-view --saves a --measure 1 --play x.play")]
    public void AMeasurementUnderMovieMakerIsOneProblem(string arguments)
    {
        var args = LaunchArgs.Parse([.. arguments.Split(' '), .. Content], movieMaker: true, startWindow: PlayWindow);

        args.Problems.ToArray()
            .Should()
            .Equal(["--measure does not run under Movie Maker, whose frames run on a fixed step"]);
    }

    [TestMethod]
    [DataRow("--load 0", "bad --load '0': not a save slot, use 1 to 10")]
    [DataRow("--load 11", "bad --load '11': not a save slot, use 1 to 10")]
    [DataRow("--load -1", "bad --load '-1': not a save slot, use 1 to 10")]
    [DataRow("--load one", "bad --load 'one': not a save slot, use 1 to 10")]
    [DataRow("--load ", "bad --load '': not a save slot, use 1 to 10")]
    [DataRow("--load", "--load needs a value")]
    [DataRow("--load --game-view", "--load needs a value")]
    [DataRow("--load 1 --load 2", "repeated --load")]
    [DataRow("--map --load 1", "--load starts the game view, it does not go with --map")]
    [DataRow("--check --load 1", "--load starts the game view, it does not go with --check")]
    [DataRow("--load 1 --seed 1234567812345678", "--seed does not apply to --load, the save holds a whole game")]
    [DataRow(
        "--game-view --load 1 --seed 1234567812345678",
        "--seed does not apply to --load, the save holds a whole game"
    )]
    [DataRow("--load 1 --size 3", "--size does not apply to --load, the save holds a whole game")]
    [DataRow("--load 1 --layout x", "--layout does not apply to --load, the save holds a whole game")]
    [DataRow("--game-view --load 1 --stock 3", "--stock does not apply to --load, the save holds a whole game")]
    [DataRow("--load 1 --rate 3", "--rate does not apply to --load, the save holds a whole game")]
    [DataRow("--load 1 --opponents seed", "--opponents does not apply to --load, the save holds a whole game")]
    [DataRow("--game-view --saves", "--saves needs a value")]
    [DataRow("--game-view --saves ", "--saves needs a value")]
    [DataRow("--game-view --saves a --saves b", "repeated --saves")]
    [DataRow("--map --saves a", "--saves applies to the game view only")]
    [DataRow("--saves a", "--saves applies to the game view only")]
    public void ABadUseOfTheLoadOrSavesFlagIsOneProblem(string arguments, string problem)
    {
        var args = LaunchArgs.Parse([.. arguments.Split(' '), .. Content]);

        args.Problems.ToArray().Should().Equal([problem]);
    }
}
