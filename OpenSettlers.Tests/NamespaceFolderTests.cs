using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// docs/agents/CODING.md, "What the build enforces": a namespace is the project's root namespace followed by the folder
// path. IDE0130 judges some declarations only, so this test judges the namespace of every type of every tracked file.
[TestClass]
public sealed class NamespaceFolderTests
{
    static readonly Dictionary<string, string> Roots = new()
    {
        [""] = "Root",
        ["src/A"] = "N.A",
        ["src/Viewer.Tests"] = "N.Tests",
        ["src/Generators"] = "N.Generators",
    };

    [TestMethod]
    public void EveryTypeOfTheRepositoryIsInTheNamespaceOfItsFolder()
    {
        var root = PythonTool.RepoRoot();
        var tracked = RepositoryContentTests.TrackedFiles(root);
        var files = SourceTree.Sources(root, tracked);
        var projects = SourceTree
            .Projects(tracked)
            .ToDictionary(
                SourceTree.FolderOf,
                project => RootNamespace(project, File.ReadAllText(Path.Combine(root, project)))
            );

        // The scan reaches the source and the test projects, and the exempt places are still there.
        files.Should().Contain(file => file.File.StartsWith("src/Domain/", StringComparison.Ordinal));
        files.Should().Contain(file => file.File.StartsWith("OpenSettlers.Tests/", StringComparison.Ordinal));
        files.Should().Contain(file => file.File.StartsWith("src/Viewer/", StringComparison.Ordinal));
        files.Should().Contain(file => file.File == "src/Generators/IsExternalInit.cs");

        var offences = Offences(projects, files);

        offences.Should().BeEmpty(because: string.Join(Environment.NewLine, offences));
    }

    [TestMethod]
    public void AFileWithoutANamespaceIsNamed() =>
        Offences(
                Roots,
                [
                    ("src/A/Class.cs", "class Planted { }"),
                    ("src/A/Delegate.cs", "delegate void Planted();"),
                    ("src/A/Beside.cs", "class Outside { } namespace N.A { class Inside { } }"),
                ]
            )
            .Should()
            .Equal(
                "src/A/Beside.cs: no namespace, expected N.A",
                "src/A/Class.cs: no namespace, expected N.A",
                "src/A/Delegate.cs: no namespace, expected N.A"
            );

    [TestMethod]
    public void AFolderThatIsNoIdentifierIsNamed() =>
        Offences(
                Roots,
                [
                    ("src/A/no-name/Dash.cs", "namespace N.A; class Planted { }"),
                    ("src/A/Two.Parts/Dot.cs", "namespace N.A.Two.Parts; class Planted { }"),
                ]
            )
            .Should()
            .Equal(
                "src/A/Two.Parts/Dot.cs: the folder Two.Parts is no C# identifier",
                "src/A/no-name/Dash.cs: the folder no-name is no C# identifier"
            );

    [TestMethod]
    public void NestedNamespaceDeclarationsAreJudgedAsOneNamespace()
    {
        (string File, string Source)[] files =
        [
            ("src/A/Deep/Wrong.cs", "namespace N.A { namespace Planted { class Type { } } }"),
            ("src/A/Deep/Right.cs", "namespace N { namespace A.Deep { class Type { } } }"),
        ];

        Offences(Roots, files).Should().Equal("src/A/Deep/Wrong.cs: namespace N.A.Planted, expected N.A.Deep");
    }

    [TestMethod]
    public void APartialTypeWithSeveralDeclarationsIsNamed() =>
        Offences(
                Roots,
                [
                    ("src/A/Twice.cs", "namespace N.Planted; partial class Type { } partial class Type { }"),
                    (
                        "src/A/Generated.cs",
                        "namespace N.Planted; partial class Job { [GeneratedRegex(\"a\")] static partial Regex A(); }"
                    ),
                ]
            )
            .Should()
            .Equal(
                "src/A/Generated.cs: namespace N.Planted, expected N.A",
                "src/A/Twice.cs: namespace N.Planted, expected N.A"
            );

    [TestMethod]
    public void TheViewsAndTheInitMarkerAloneAreExempt()
    {
        (string File, string Source)[] files =
        [
            ("src/Viewer/Deep/View.cs", "namespace Other; class Type { }"),
            ("src/Generators/IsExternalInit.cs", "namespace System.Runtime.CompilerServices; class IsExternalInit { }"),
            ("src/Viewer.Tests/View.cs", "namespace Other; class Type { }"),
            ("src/Generators/Other.cs", "namespace Other; class Type { }"),
        ];

        Offences(Roots, files)
            .Should()
            .Equal(
                "src/Generators/Other.cs: namespace Other, expected N.Generators",
                "src/Viewer.Tests/View.cs: namespace Other, expected N.Tests"
            );
    }

    // A namespace holds types: global usings and assembly attributes need none.
    [TestMethod]
    public void AFileThatDeclaresNoTypeNeedsNoNamespace() =>
        Offences(Roots, [("src/A/Usings.cs", "global using System; [assembly: CLSCompliant(true)]")])
            .Should()
            .BeEmpty();

    [TestMethod]
    public void TheRootNamespaceIsTheOneTheProjectStatesElseItsFileName()
    {
        RootNamespace("src/A/N.A.csproj", "<Project />").Should().Be("N.A");
        RootNamespace(
                "src/A/N.A.csproj",
                "<Project><PropertyGroup><rootnamespace>N.B</rootnamespace></PropertyGroup></Project>"
            )
            .Should()
            .Be("N.B");
    }

    // MSBuild matches a property name in any case. A project that states none takes its file name.
    static string RootNamespace(string project, string content) =>
        XDocument
            .Parse(content)
            .Descendants()
            .LastOrDefault(element =>
                element.Name.LocalName.Equals("RootNamespace", StringComparison.OrdinalIgnoreCase)
            )
            ?.Value
        ?? Path.GetFileNameWithoutExtension(project);

    // One line per file and namespace that does not follow the folder. The keys of roots are the project folders.
    static string[] Offences(IReadOnlyDictionary<string, string> roots, IEnumerable<(string File, string Source)> files)
    {
        var folders = roots.Keys.ToHashSet(StringComparer.Ordinal);

        return
        [
            .. files
                .Where(file => !IsExempt(file.File))
                .SelectMany(file =>
                {
                    var project = SourceTree.ProjectFolderOf(folders, file.File);

                    return OffencesOf(file.File, file.Source, project, roots[project]);
                })
                .Order(StringComparer.Ordinal),
        ];
    }

    static bool IsExempt(string file) =>
        file.StartsWith("src/Viewer/", StringComparison.Ordinal) || file == "src/Generators/IsExternalInit.cs";

    static IEnumerable<string> OffencesOf(string file, string source, string project, string root)
    {
        var types = CSharpSyntaxTree
            .ParseText(source)
            .GetRoot()
            .DescendantNodes(node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
            .Where(node => node is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)
            .ToList();
        if (types.Count == 0)
        {
            return [];
        }

        var folders = SourceTree.FolderOf(file)[project.Length..].Split('/', StringSplitOptions.RemoveEmptyEntries);
        var unusable = folders.FirstOrDefault(folder => !SyntaxFacts.IsValidIdentifier(folder));
        if (unusable is not null)
        {
            return [$"{file}: the folder {unusable} is no C# identifier"];
        }

        var expected = string.Join('.', [root, .. folders]);

        return types
            .Select(type =>
                string.Join(
                    '.',
                    type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(space => space.Name)
                )
            )
            .Where(declared => declared != expected)
            .Distinct()
            .Select(declared =>
                $"{file}: {(declared.Length == 0 ? "no namespace" : $"namespace {declared}")}, expected {expected}"
            );
    }
}
