using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Launch;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class LayoutLoadTests
{
    [TestMethod]
    public void AMissingLayoutFileExitsFourAndNamesTheFile()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "layout-load-no-such-dir", "none.jsonc");

        var code = LayoutLoad.Run(path, out var layout, out var message);

        code.Should().Be(LaunchArgs.BadArgumentExitCode);
        code.Should().Be(4);
        layout.Should().BeNull();
        message.Should().StartWith("ERROR " + path + ": ");
    }

    [TestMethod]
    public void ALayoutThatFailsToLoadExitsFourAndNamesTheFileAndTheEntry()
    {
        var folder = System.IO.Directory.CreateTempSubdirectory("layout-load").FullName;
        try
        {
            var bad = System.IO.Path.Combine(folder, "bad.jsonc");
            System.IO.File.WriteAllText(bad, LayoutText.Text(size: "9"));

            var code = LayoutLoad.Run(bad, out var layout, out var message);

            code.Should().Be(4);
            layout.Should().BeNull();
            message.Should().StartWith("ERROR " + bad + ": size: ");
        }
        finally
        {
            System.IO.Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public void AGoodLayoutFileLoadsWithExitZero()
    {
        var folder = System.IO.Directory.CreateTempSubdirectory("layout-load").FullName;
        try
        {
            var good = System.IO.Path.Combine(folder, "good.jsonc");
            System.IO.File.WriteAllText(good, LayoutText.Text());

            var code = LayoutLoad.Run(good, out var layout, out var message);

            code.Should().Be(0);
            layout.Should().NotBeNull();
            message.Should().BeNull();
        }
        finally
        {
            System.IO.Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public void AnEmptyPathExitsFourWithOneProblem()
    {
        var code = LayoutLoad.Run("", out var layout, out var message);

        code.Should().Be(4);
        layout.Should().BeNull();
        message.Should().Be("ERROR '': file: the path is empty");
    }

    [TestMethod]
    public void ADirectoryPathExitsFourWithOneProblemNamingIt()
    {
        // A directory cannot be read as a file whoever runs the test, root included.
        var folder = System.IO.Directory.CreateTempSubdirectory("layout-load").FullName;
        try
        {
            var code = LayoutLoad.Run(folder, out var layout, out var message);

            code.Should().Be(4);
            layout.Should().BeNull();
            message.Should().StartWith("ERROR " + folder + ": ");
            message.Should().NotContain("; ");
        }
        finally
        {
            System.IO.Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public void SeveralProblemsAreJoinedWithSemicolonAndSpace()
    {
        var folder = System.IO.Directory.CreateTempSubdirectory("layout-load").FullName;
        try
        {
            var bad = System.IO.Path.Combine(folder, "bad.jsonc");
            System.IO.File.WriteAllText(bad, LayoutText.Text(size: "9", seed: "5"));

            var code = LayoutLoad.Run(bad, out _, out var message);

            code.Should().Be(4);
            message.Should().StartWith("ERROR " + bad + ": size: ");
            message.Should().Contain("; " + bad + ": seed: ");
            message!.Split("; ").Length.Should().Be(2);
        }
        finally
        {
            System.IO.Directory.Delete(folder, true);
        }
    }

    static Game NewGame(Layout layout) => GameFactory.Create(MadeProgram.Made(), layout.BuildMap());

    [TestMethod]
    public void AStartWithARefusedEntryExitsFourWithTheFullMessageAndNoGame()
    {
        var layout = Layout.Read(LayoutText.Text(extra: "\n\"flags\": [{\"x\": 14, \"y\": 11}]"), "test.jsonc").Layout!;

        var code = LayoutLoad.Start(layout, NewGame(layout), out var game, out var message);

        code.Should().Be(4);
        game.Should().BeNull();
        message
            .Should()
            .Be(
                "ERROR test.jsonc: flags[0]: the original's flag button does not allow a flag on the node: the castle must stand, "
                    + "and the node must hold no flag, no building, and no object that blocks it"
            );
    }

    [TestMethod]
    public void AStartWithABuiltLayoutGivesTheGameWithExitZero()
    {
        var layout = Layout.Read(LayoutText.Text(extra: "\n\"castle\": {\"x\": 10, \"y\": 10}"), "test.jsonc").Layout!;
        var made = NewGame(layout);

        var code = LayoutLoad.Start(layout, made, out var game, out var message);

        code.Should().Be(0);
        game.Should().BeSameAs(made);
        message.Should().BeNull();
        game!.CastleStock.Castle.Should().NotBeNull();
    }

    [TestMethod]
    public void AStartWithNoLayoutGivesTheGameUntouched()
    {
        var made = GameFactory.Create(MadeProgram.Made(), Layout.Read(LayoutText.Text(), "t").Layout!.BuildMap());

        var code = LayoutLoad.Start(null, made, out var game, out _);

        code.Should().Be(0);
        game.Should().BeSameAs(made);
    }
}
