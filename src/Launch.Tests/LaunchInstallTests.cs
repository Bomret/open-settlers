using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Launch;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The ports the launch builds from its arguments (LaunchInstall.Assets, LaunchInstall.RuleTables) through the commands that read
// them. The launch reads the folder --content names and no environment variable.
[TestClass]
public sealed class LaunchInstallTests
{
    const string SeedText = "1234567812345678";

    static int SeedInfoOn(string folder, out string text)
    {
        Seed.TryParse(SeedText, out var seed, out _);

        return SeedInfo.Run(
            LaunchInstall.RuleTables(LaunchArgs.Parse(["--seed-info", "--seed", SeedText, "--content", folder])),
            SeedText,
            seed,
            MapSize.Offered[0],
            out text
        );
    }

    // A copy of the basic set in a temp folder: the folder outside content/basic/ a modder's set stands in.
    static string CopyOfTheBasicSet()
    {
        var copy = Path.Combine(Path.GetTempPath(), "open-settlers-set-" + Guid.NewGuid().ToString("N"));
        var basic = PythonTool.InRepo("content", "basic");
        foreach (var file in Directory.EnumerateFiles(basic, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(copy, Path.GetRelativePath(basic, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        return copy;
    }

    // Seed info on the basic set reads the rule files of content/basic/ and nothing else: no install is named anywhere.
    [TestMethod]
    public void SeedInfoOnTheBasicSetReadsTheRuleFilesAndNoInstall()
    {
        var code = SeedInfoOn(PythonTool.InRepo("content", "basic"), out var text);

        code.Should().Be(0, because: text);
        text.Should().Contain(SeedText);
    }

    [TestMethod]
    public void SeedInfoOnACopyOfTheBasicSetReadsTheCopysRuleFiles()
    {
        var copy = CopyOfTheBasicSet();
        File.WriteAllText(Path.Combine(copy, OpenSettlersRuleTables.WorldFile), "{ \"objectClasses\": 3 }");
        try
        {
            var code = SeedInfoOn(copy, out var text);

            code.Should().Be(SeedInfo.NoTablesExitCode);
            text.Should().Contain("rules/world.jsonc: ");
        }
        finally
        {
            Directory.Delete(copy, true);
        }
    }

    [TestMethod]
    public void SeedInfoOnAMissingFolderExitsWithNoTablesAndNamesTheFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        var code = SeedInfoOn(folder, out var text);

        code.Should().Be(SeedInfo.NoTablesExitCode);
        text.Should().Contain($"content folder not found: {folder}");
    }
}
