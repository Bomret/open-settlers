using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// docs/agents/CODING.md, "What the build enforces": the build fails on a violation of each rule the table lists. The rules
// live in the repository's configuration, so these tests pin that configuration: each listed rule ID at warning severity
// for every C# file, the options the rules read, and code style enforced in the build with warnings as errors.
[TestClass]
public sealed class CodeStyleBuildTests
{
    // The options whose value decides what a rule reports. when_types_exactly_match keeps the type the code creates.
    static readonly Dictionary<string, string> OptionPins = new()
    {
        ["dotnet_style_require_accessibility_modifiers"] = "omit_if_default",
        ["dotnet_style_prefer_collection_expression"] = "when_types_exactly_match",
        ["dotnet_style_namespace_match_folder"] = "true",
    };

    const string NamespaceRule = "dotnet_diagnostic.IDE0130.severity";

    // The places whose namespace cannot follow their folder: the Godot views, which compile in the root project, and the
    // init marker of the generators, whose namespace the compiler fixes.
    static readonly string[] NamespaceExemptions = ["[src/Viewer/**.cs]", "[src/Generators/IsExternalInit.cs]"];

    static readonly string[] GeneratedFolders = ["bin", "obj", ".godot", ".git", ".superdev", "node_modules"];

    [TestMethod]
    public void TheEditorConfigSetsEveryBuildEnforcedRuleAndItsOptions()
    {
        var settings = CSharpSection(File.ReadAllLines(Path.Combine(RootOf(), ".editorconfig")));
        var pins = EditorConfigPins().Select(pin => $"{pin.Key} = {pin.Value}").ToList();

        pins.Except(settings).Should().BeEmpty(because: string.Join(Environment.NewLine, pins.Except(settings)));
    }

    [TestMethod]
    public void TheViewsAndTheInitMarkerAreExemptFromTheNamespaceRuleAlone()
    {
        var settings = Settings(File.ReadAllLines(Path.Combine(RootOf(), ".editorconfig"))).ToList();

        foreach (var place in NamespaceExemptions)
        {
            settings.Where(s => s.Section == place).Select(s => s.Line).Should().Equal([$"{NamespaceRule} = none"]);
        }
    }

    // The pins come from the table, so a row deleted together with its severity line would switch its rule off unseen.
    // The table must therefore list every rule the build enforces.
    [TestMethod]
    public void TheCodingGuideListsTheBuildEnforcedRules()
    {
        (
            new[]
            {
                "IDE0040",
                "IDE0007",
                "IDE0044",
                "IDE0011",
                "IDE1006",
                "IDE0028",
                "IDE0300",
                "IDE0301",
                "IDE0302",
                "IDE0303",
                "IDE0304",
                "IDE0305",
                "IDE0290",
                "IDE0130",
            }
        )
            .Should()
            .BeSubsetOf(BuildEnforcedRuleIds());
    }

    [TestMethod]
    public void TheBuildEnforcesCodeStyleWithWarningsAsErrors()
    {
        var properties = XDocument.Load(Path.Combine(RootOf(), "Directory.Build.props")).Descendants("PropertyGroup");
        var values = new[] { "EnforceCodeStyleInBuild", "TreatWarningsAsErrors" }
            .Select(name => $"{name}={properties.Elements(name).Select(e => e.Value.Trim()).LastOrDefault()}")
            .ToArray();

        values.Should().Equal(["EnforceCodeStyleInBuild=true", "TreatWarningsAsErrors=true"]);
    }

    // docs/agents/CODING.md, "Document": every source project generates a documentation file, so the compiler reports the
    // doc-comment diagnostics. Test projects (*.Tests) and helper projects (*.Testing) are left out, by the pattern of
    // the project name, so a new one needs no change to the rule. MSBuild evaluates the rule for stand-in projects.
    [TestMethod]
    [DataRow("OpenSettlers.Domain", "true")]
    [DataRow("OpenSettlers.Import.HistoryEdition", "true")]
    [DataRow("OpenSettlers.Tests", "false")]
    [DataRow("OpenSettlers.Domain.Tests", "false")]
    [DataRow("OpenSettlers.Testing", "false")]
    [DataRow("OpenSettlers.Domain.Testing", "false")]
    public void OnlySourceProjectsGenerateADocumentationFile(string project, string expected)
    {
        var folder = Path.Combine(Path.GetTempPath(), "doc-file-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.Copy(Path.Combine(RootOf(), "Directory.Build.props"), Path.Combine(folder, "Directory.Build.props"));
            var file = Path.Combine(folder, project + ".csproj");
            File.WriteAllText(file, "<Project Sdk=\"Microsoft.NET.Sdk\" />");

            var info = new ProcessStartInfo("dotnet", ["msbuild", file, "-getProperty:GenerateDocumentationFile"])
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var process = Process.Start(info)!;
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            process.WaitForExit();

            process.ExitCode.Should().Be(0, because: stdout.Result + stderr.Result);
            stdout.Result.Trim().Should().Be(expected);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    // The Godot project compiles every .cs file of its folder but those its Compile Remove names, so the test projects
    // and the helper projects are named by pattern, wherever they sit.
    [TestMethod]
    public void TheGodotProjectLeavesOutEveryTestAndHelperProjectByPattern()
    {
        var removed = XDocument
            .Load(Path.Combine(RootOf(), "OpenSettlers.csproj"))
            .Descendants("Compile")
            .Select(e => e.Attribute("Remove")?.Value ?? "")
            .SelectMany(value => value.Split(';'))
            .ToArray();

        (new[] { "**/*.Tests/**", "**/*.Testing/**", "src/Testing/**" }).Should().BeSubsetOf(removed);
    }

    // One test framework version for every test project, set in global.json's msbuild-sdks: no project file pins it.
    [TestMethod]
    public void EveryTestProjectTakesTheMsTestSdkVersionFromGlobalJson()
    {
        var root = RootOf();
        var pinned = File.ReadAllText(Path.Combine(root, "global.json"));
        pinned.Should().MatchRegex(new Regex("\"msbuild-sdks\"\\s*:\\s*\\{[^}]*\"MSTest\\.Sdk\"\\s*:\\s*\"[\\d.]+\""));

        var projects = ConfigFiles(root, file => Path.GetExtension(file) == ".csproj")
            .Select(relative => (relative, document: XDocument.Load(Path.Combine(root, relative))))
            .Where(project => project.document.Root!.Attribute("Sdk")?.Value.StartsWith("MSTest.Sdk") == true)
            .ToArray();
        var versioned = projects
            .Where(project => project.document.Root!.Attribute("Sdk")!.Value != "MSTest.Sdk")
            .Select(project => project.relative)
            .ToArray();

        projects.Should().NotBeEmpty();
        versioned.Should().BeEmpty(because: string.Join(Environment.NewLine, versioned));
    }

    // A NoWarn that names a build-enforced rule or a doc-comment diagnostic switches it off for a whole project.
    [TestMethod]
    public void NoMsBuildFileSuppressesABuildEnforcedRule()
    {
        var root = RootOf();
        var guarded = BuildEnforcedRuleIds().Concat(DocCommentDiagnosticIds()).ToHashSet();
        var suppressions = ConfigFiles(root, file => Path.GetExtension(file) is ".csproj" or ".props" or ".targets")
            .SelectMany(relative =>
                XDocument
                    .Load(Path.Combine(root, relative))
                    .Descendants()
                    .Where(e => IsProperty(e, "NoWarn"))
                    .SelectMany(e => e.Value.Split(';', ',').Select(id => id.Trim()))
                    .Where(guarded.Contains)
                    .Select(id => $"{relative}: NoWarn {id}")
            )
            .ToList();

        suppressions.Should().BeEmpty(because: string.Join(Environment.NewLine, suppressions));
    }

    [TestMethod]
    public void AnMsBuildPropertyIsNamedInAnyCase()
    {
        IsProperty(new XElement("Nowarn"), "NoWarn").Should().BeTrue();
        IsProperty(new XElement("NoWarnings"), "NoWarn").Should().BeFalse();
    }

    // The guide must list the doc-comment diagnostics, or the NoWarn check would miss them.
    [TestMethod]
    public void TheCodingGuideListsTheDocCommentDiagnostics()
    {
        (new[] { "CS1591", "CS1570", "CS1572", "CS1573", "CS1574", "CS1587", "CS1734", "CS0419" })
            .Should()
            .BeSubsetOf(DocCommentDiagnosticIds());
    }

    // A later section, a nested .editorconfig, or a project file could switch a rule off past the pins above, so every
    // place that sets one of the pinned settings must set it to the pinned value.
    [TestMethod]
    public void NoEditorConfigSectionOverridesAPinnedSetting()
    {
        var root = RootOf();
        var pins = EditorConfigPins();
        var overrides = ConfigFiles(root, file => Path.GetFileName(file) == ".editorconfig")
            .SelectMany(relative => Overrides(relative, File.ReadAllLines(Path.Combine(root, relative)), pins))
            .ToList();

        overrides.Should().BeEmpty(because: string.Join(Environment.NewLine, overrides));
    }

    [TestMethod]
    public void OnlyTheTwoExemptPlacesMaySwitchTheNamespaceRuleOff()
    {
        var off = $"{NamespaceRule} = none";
        string[] lines =
        [
            "[src/Viewer/**.cs]",
            off,
            "dotnet_diagnostic.IDE0040.severity = none",
            "[src/Domain/**.cs]",
            off,
        ];

        Overrides(".editorconfig", lines, EditorConfigPins())
            .Should()
            .Equal(
                ".editorconfig [src/Viewer/**.cs]: dotnet_diagnostic.IDE0040.severity = none",
                $".editorconfig [src/Domain/**.cs]: {off}"
            );
        Overrides("src/Domain/.editorconfig", ["[src/Viewer/**.cs]", off], EditorConfigPins())
            .Should()
            .Equal($"src/Domain/.editorconfig [src/Viewer/**.cs]: {off}");
    }

    // The compiler reads a key in any case, and a colon as well as an equals sign.
    [TestMethod]
    [DataRow("dotnet_diagnostic.ide0130.severity = none")]
    [DataRow("dotnet_diagnostic.IDE0130.severity: none")]
    public void AnOverrideIsNamedHoweverItIsSpelled(string line)
    {
        Overrides(".editorconfig", ["[*.cs]", line], EditorConfigPins()).Should().ContainSingle();
    }

    [TestMethod]
    public void NoMsBuildFileSwitchesCodeStyleEnforcementOff()
    {
        var root = RootOf();
        var overrides = ConfigFiles(root, file => Path.GetExtension(file) is ".csproj" or ".props" or ".targets")
            .SelectMany(relative =>
                XDocument
                    .Load(Path.Combine(root, relative))
                    .Descendants()
                    .Where(e =>
                        IsProperty(e, "EnforceCodeStyleInBuild")
                        || IsProperty(e, "TreatWarningsAsErrors")
                        || IsProperty(e, "GenerateDocumentationFile")
                    )
                    .Where(e => e.Value.Trim() != "true")
                    .Select(e => $"{relative}: {e.Name.LocalName} = {e.Value.Trim()}")
            )
            .ToList();

        overrides.Should().BeEmpty(because: string.Join(Environment.NewLine, overrides));
    }

    // MSBuild reads a property name in any case.
    static bool IsProperty(XElement element, string name) =>
        element.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase);

    // One line per pinned setting that an .editorconfig sets to another value. The root file may switch the namespace
    // rule off for the two exempt places.
    static IEnumerable<string> Overrides(string file, IEnumerable<string> lines, Dictionary<string, string> pins)
    {
        foreach (var (section, line) in Settings(lines))
        {
            var pair = line.Split(['=', ':'], 2, StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || !pins.TryGetValue(pair[0], out var pinned) || pair[1] == pinned)
            {
                continue;
            }

            var exempt =
                file == ".editorconfig" && NamespaceExemptions.Contains(section) && pair is [NamespaceRule, "none"];
            if (!exempt)
            {
                yield return $"{file} {section}: {pair[0]} = {pair[1]}";
            }
        }
    }

    // Each rule ID of the table under "What the build enforces" at warning severity, beside the option pins.
    static Dictionary<string, string> EditorConfigPins() =>
        BuildEnforcedRuleIds()
            .Select(id => new KeyValuePair<string, string>($"dotnet_diagnostic.{id}.severity", "warning"))
            .Concat(OptionPins)
            .ToDictionary(pin => pin.Key, pin => pin.Value, StringComparer.OrdinalIgnoreCase);

    // The rule IDs of the table, a range such as IDE0300–IDE0305 expanded to each ID in it.
    static string[] BuildEnforcedRuleIds() =>
        [
            .. CodingGuideSection("What the build enforces")
                .Where(line => line.StartsWith('|'))
                .SelectMany(line => Regex.Matches(line, @"IDE(\d{4})(?:–IDE(\d{4}))?"))
                .SelectMany(match =>
                {
                    var first = int.Parse(match.Groups[1].Value);
                    var last = match.Groups[2].Success ? int.Parse(match.Groups[2].Value) : first;
                    return Enumerable.Range(first, last - first + 1).Select(n => $"IDE{n:D4}");
                }),
        ];

    // The compiler diagnostics that "Document" names as failing the build of a source project.
    static string[] DocCommentDiagnosticIds() =>
        [.. CodingGuideSection("Document").SelectMany(line => Regex.Matches(line, @"CS\d{4}")).Select(m => m.Value)];

    static IEnumerable<string> CodingGuideSection(string heading) =>
        File.ReadAllLines(Path.Combine(RootOf(), "docs", "agents", "CODING.md"))
            .SkipWhile(line => line.Trim() != $"### {heading}")
            .Skip(1)
            .TakeWhile(line => !line.StartsWith('#'));

    static IEnumerable<string> ConfigFiles(string root, Func<string, bool> matches) =>
        FolderWalk
            .Files(root, GeneratedFolders.Contains)
            .Where(matches)
            .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'));

    static string[] CSharpSection(string[] lines) =>
        [.. Settings(lines).Where(setting => setting.Section == "[*.cs]").Select(setting => setting.Line)];

    // Each setting of an .editorconfig beside the section header above it, empty before the first one.
    static IEnumerable<(string Section, string Line)> Settings(IEnumerable<string> lines)
    {
        var section = "";
        foreach (var line in lines.Select(line => line.Trim()))
        {
            if (line.StartsWith('['))
            {
                section = line;
            }
            else if (line.Length > 0 && !line.StartsWith('#') && !line.StartsWith(';'))
            {
                yield return (section, line);
            }
        }
    }

    static string RootOf()
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "tools", "play-run.sh")))
        {
            dir = Path.GetDirectoryName(dir) ?? throw new InvalidOperationException("tools/play-run.sh not found");
        }

        return dir;
    }
}
