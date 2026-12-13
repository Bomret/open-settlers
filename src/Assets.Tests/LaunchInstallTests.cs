using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Assets;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

// The asset check's and the browser's reading of the launch's ports; the launch's half of this class is in src/Launch.Tests.
[TestClass]
public sealed class LaunchInstallTests
{
    [TestMethod]
    public void AnAssetCheckOnAMissingFolderExitsTwoNamingTheFolderAndTheWayToGiveContent()
    {
        var args = LaunchArgs.Parse(["--check", "--content", "/no/such/folder"]);

        var report = AssetCheck.Run(args, LaunchInstall.Assets(args));

        (((int, string))((report.ExitCode, string.Join("\n", report.Lines))))
            .Should()
            .Be(
                (
                    2,
                    $"ERROR content folder not found: {Path.GetFullPath("/no/such/folder")} ({LaunchInstall.HowToGive})"
                )
            );
        LaunchInstall.HowToGive.Should().Contain("--content <folder>");
    }

    [TestMethod]
    public void AnAssetCheckWithABadArgumentExitsFour()
    {
        var args = LaunchArgs.Parse(["--check", "--content"]);

        var report = AssetCheck.Run(args, LaunchInstall.Assets(args));

        report.ExitCode.Should().Be(LaunchArgs.BadArgumentExitCode);
    }

    [TestMethod]
    public void TheBrowserOnAContentSetInTheContentFormatIsRefusedAndItsPortShowsTheRefusal()
    {
        var basic = PythonTool.InRepo("content", "basic");
        var args = LaunchArgs.Parse(["--content", basic]);

        var refusal = LaunchInstall.KindRefusal(args);
        var state = AssetBrowserState.Open(LaunchInstall.Assets(args));

        refusal
            .Should()
            .Be(
                $"the asset browser reads only an install, and {Path.GetFullPath(basic)} is a content set in the content format"
            );
        state.Message.Should().Be(refusal);
        state.Categories.Should().BeEmpty();
    }

    [TestMethod]
    public void OneOpenGivesThePortTheKindRefusalAndTheCheckItsRefusal()
    {
        var basic = PythonTool.InRepo("content", "basic");
        var args = LaunchArgs.Parse(["--check", "--content", basic]);

        var assets = LaunchInstall.Assets(args, out var opened);
        var report = AssetCheck.Run(args, assets, LaunchInstall.KindRefusal(args, opened));

        opened.Should().BeOfType<ContentSet.ContentFormat>();
        LaunchInstall.KindRefusal(args, opened).Should().Be(LaunchInstall.KindRefusal(args)).And.NotBeNull();
        report.ExitCode.Should().Be(LaunchArgs.BadArgumentExitCode);
        report.Lines.Should().Equal([$"ERROR {LaunchInstall.KindRefusal(args)}"]);
    }

    [TestMethod]
    public void TheAssetCheckAndTheBrowserAcceptAnInstall()
    {
        using var fake = new FakeInstall();

        LaunchInstall.KindRefusal(LaunchArgs.Parse(["--check", "--content", fake.Root])).Should().BeNull();
        LaunchInstall.KindRefusal(LaunchArgs.Parse(["--content", fake.Root])).Should().BeNull();
    }
}
