using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Assets;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

// The asset check's reading of the launch's ports; the launch's half of this class is in src/Launch.Tests. Each launch is
// parsed with no SIEDLER_DIR, so an install of the host does not stand in.
[TestClass]
public sealed class LaunchInstallTests
{
    [TestMethod]
    public void AnAssetCheckWithNoInstallGivenExitsTwoNamingBothWaysToGiveOne()
    {
        var args = LaunchArgs.Parse(["--check"], null);

        var report = AssetCheck.Run(args, LaunchInstall.Assets(args));

        (((int, string))((report.ExitCode, string.Join("\n", report.Lines))))
            .Should()
            .Be((2, $"ERROR no install given: {LaunchInstall.HowToGive}"));
        LaunchInstall.HowToGive.Should().Contain("pass --game <dir> or set SIEDLER_DIR");
        LaunchInstall.HowToGive.Should().Contain("--content-set basic");
    }

    [TestMethod]
    public void AnAssetCheckWithABadArgumentExitsFour()
    {
        var args = LaunchArgs.Parse(["--check", "--game"], null);

        var report = AssetCheck.Run(args, LaunchInstall.Assets(args));

        report.ExitCode.Should().Be(LaunchArgs.BadArgumentExitCode);
    }
}
