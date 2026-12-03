using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class RuleTablesPortTests
{
    [TestMethod]
    public void NoInstallGivenFailsTheReadWithTheProblemOfTheLaunch()
    {
        var args = LaunchArgs.Parse([], null);
        LaunchInstall.TryOpen(args, out _, out var problem);

        var port = LaunchInstall.RuleTables(args, "project");

        var failure = FluentActions.Invoking(port.Read).Should().ThrowExactly<IOException>().Which;
        failure.Message.Should().Be(problem);
    }

    [TestMethod]
    public void AnInstallWhoseProgramIsNoPeFileIsRefusedWithTheImportersText()
    {
        using var fake = new FakeInstall();
        Install.TryOpen(fake.Root, out var install, out _).Should().BeTrue();
        var expected = FluentActions
            .Invoking(new HistoryEditionRuleTables(install!).Read)
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        var port = LaunchInstall.RuleTables(LaunchArgs.Parse(["--game", fake.Root], null), "project");

        var refusal = FluentActions.Invoking(port.Read).Should().ThrowExactly<InvalidDataException>().Which;
        refusal.Message.Should().Be(expected.Message);
    }

    [TestMethod]
    public void AnInstallWithNoProgramFailsTheReadWithAnIoException()
    {
        using var fake = new FakeInstall();
        Install.TryOpen(fake.Root, out var install, out _).Should().BeTrue();
        // The program is gone after the install opened.
        File.Delete(Path.Combine(fake.Root, "Siedler1.exe"));

        FluentActions
            .Invoking(new HistoryEditionRuleTables(install!).Read)
            .Should()
            .ThrowExactly<FileNotFoundException>();
    }
}
