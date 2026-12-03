using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The unit-test command (mise.toml, tasks.test), the full command (tasks.check), and the focused command
// (tools/focused-tests.py) filter out exactly the categories of Needs; the integration command
// (tasks."test:integration") selects exactly them.
[TestClass]
public sealed class NeedsTests
{
    static string MiseToml()
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "mise.toml")))
        {
            dir = Path.GetDirectoryName(dir) ?? throw new InvalidOperationException("mise.toml not found");
        }

        return File.ReadAllText(Path.Combine(dir, "mise.toml"));
    }

    [TestMethod]
    public void TheUnitTestFilterNamesExactlyTheCategoriesOfNeeds()
    {
        var expected = typeof(Needs)
            .GetFields()
            .Select(f => $"TestCategory!={f.GetRawConstantValue()}")
            .Order()
            .ToArray();
        var filter = Regex.Match(MiseToml(), @"\[tasks\.test\][^\[]*?--filter ""([^""]*)""").Groups[1].Value;

        filter.Split('&').Order().ToArray().Should().Equal(expected);
    }

    // The --filter of the task's section, which ends at the next line that opens a section. The filter stands in double
    // quotes: cmd.exe, which runs the tasks on Windows, splits a command at an & outside double quotes.
    static string Filter(string task) =>
        Regex.Match(MiseToml().Split($"[tasks.{task}]")[1].Split("\n[")[0], "--filter \"([^\"]*)\"").Groups[1].Value;

    static string[] Categories(string prefix) =>
        [.. typeof(Needs).GetFields().Select(f => $"{prefix}{f.GetRawConstantValue()}").Order()];

    [TestMethod]
    public void TheFullCommandRunsTheUnitTestFilter()
    {
        Filter("check").Split('&').Order().ToArray().Should().Equal(Categories("TestCategory!="));
    }

    // The CATEGORIES constant of tools/focused-tests.py, the focused command's filter.
    [TestMethod]
    public void TheFocusedFilterNamesExactlyTheCategoriesOfNeeds()
    {
        var selector = File.ReadAllText(PythonTool.InRepo("tools", "focused-tests.py"));
        var constant = Regex.Match(selector, "^CATEGORIES = \"([^\"]*)\"$", RegexOptions.Multiline);
        constant.Success.Should().BeTrue(because: "tools/focused-tests.py holds no CATEGORIES constant");

        constant.Groups[1].Value.Split('&').Order().ToArray().Should().Equal(Categories("TestCategory!="));
    }

    // Every test project of the solution runs (ADR 0019). A project with no test of the selected categories makes the
    // test host exit 8, which the run tolerates.
    [TestMethod]
    [DataRow("test")]
    [DataRow("\"test:integration\"")]
    [DataRow("check")]
    public void ATestCommandRunsEveryTestProjectOfTheSolutionAndToleratesAProjectWithoutTests(string task)
    {
        var section = MiseToml().Split($"[tasks.{task}]")[1].Split("\n[")[0];
        var command = section.Split('\n').Single(line => line.Contains("dotnet test"));

        command.Should().Contain("dotnet test --solution OpenSettlers.slnx ");
        command.Should().Contain(" --ignore-exit-code 8");
        command.Should().NotContain("--project");
    }

    [TestMethod]
    public void TheIntegrationFilterSelectsExactlyTheCategoriesOfNeeds()
    {
        Filter("\"test:integration\"").Split('|').Order().ToArray().Should().Equal(Categories("TestCategory="));
    }
}
