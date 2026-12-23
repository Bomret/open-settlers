using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// docs/agents/CODING_PATTERNS.md, "Common pitfalls": `partial` is for a type that code generation completes, so no
// hand-written type is spread over several files.
[TestClass]
public sealed class OneFilePerTypeTests
{
    [TestMethod]
    public void EveryTypeOfTheRepositoryLiesInOneFile()
    {
        var root = PythonTool.RepoRoot();
        var tracked = RepositoryContentTests.TrackedFiles(root);
        var files = Sources(root, tracked);
        var projects = tracked.Where(file => file.EndsWith(".csproj", StringComparison.Ordinal)).ToList();

        // The scan reaches the source and the test projects.
        files.Should().Contain(file => file.File.StartsWith("src/Domain/", StringComparison.Ordinal));
        files.Should().Contain(file => file.File.StartsWith("OpenSettlers.Tests/", StringComparison.Ordinal));
        projects.Should().HaveCountGreaterThan(10);

        var spread = SpreadTypes(projects, files);

        spread.Should().BeEmpty(because: string.Join(Environment.NewLine, spread));
    }

    // git ls-files still lists a tracked file that is deleted or moved on disk and not staged.
    [TestMethod]
    public void ATrackedFileThatIsGoneFromDiskIsNotRead()
    {
        string[] tracked = ["OpenSettlers.Tests/OneFilePerTypeTests.cs", "OpenSettlers.Tests/Gone.cs"];

        Sources(PythonTool.RepoRoot(), tracked)
            .Select(file => file.File)
            .Should()
            .Equal("OpenSettlers.Tests/OneFilePerTypeTests.cs");
    }

    [TestMethod]
    public void ATypeDeclaredInTwoFilesIsNamedWithBothFiles()
    {
        (string File, string Source)[] files =
        [
            ("src/A/One.cs", "namespace N; partial class Planted { partial class Inner { } }"),
            ("src/A/Two.cs", "namespace N; partial class Planted { partial class Inner { } }"),
        ];

        SpreadTypes(["src/A/A.csproj"], files)
            .Should()
            .Equal("N.Planted.Inner: src/A/One.cs, src/A/Two.cs", "N.Planted: src/A/One.cs, src/A/Two.cs");
    }

    [TestMethod]
    public void OneFileAnotherProjectAnotherArityAndAStringLiteralSpreadNoType()
    {
        (string File, string Source)[] files =
        [
            ("src/A/One.cs", "namespace N; partial class Twice { } partial class Twice { } class Name { }"),
            ("src/A/Two.cs", "namespace N; class Name<T> { } class Text { string s = \"class Name { }\"; }"),
            ("src/A/Deep/Nested.cs", "namespace M; class Name { class Inner { } } file class Local { }"),
            ("src/A/Deep/Local.cs", "namespace M; class Other { class Inner { } } file class Local { }"),
            ("src/B/One.cs", "namespace N; class Name { }"),
        ];

        SpreadTypes(["src/A/A.csproj", "src/B/B.csproj"], files).Should().BeEmpty();
    }

    // The tracked C# files that exist on disk, with their text.
    static List<(string File, string Source)> Sources(string root, IEnumerable<string> tracked) =>
        [
            .. tracked
                .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) && File.Exists(Path.Combine(root, file)))
                .Select(file => (File: file, Source: File.ReadAllText(Path.Combine(root, file)))),
        ];

    // One line per type that lies in more than one file: its name and those files. A type is one within its project, the
    // folder of the nearest project file above a source file.
    static string[] SpreadTypes(IEnumerable<string> projects, IEnumerable<(string File, string Source)> files)
    {
        var folders = projects.Select(FolderOf).ToHashSet(StringComparer.Ordinal);

        string ProjectOf(string file)
        {
            var folder = FolderOf(file);
            while (folder.Length > 0 && !folders.Contains(folder))
            {
                folder = FolderOf(folder);
            }

            return folder;
        }

        return
        [
            .. files
                .SelectMany(file =>
                    TypeNames(file.Source)
                        .Select(name => (Type: (Project: ProjectOf(file.File), Name: name), file.File))
                )
                .GroupBy(declaration => declaration.Type, declaration => declaration.File)
                .Select(type => (type.Key.Name, Files: type.Distinct().Order(StringComparer.Ordinal).ToList()))
                .Where(type => type.Files.Count > 1)
                .Select(type => $"{type.Name}: {string.Join(", ", type.Files)}")
                .Order(StringComparer.Ordinal),
        ];
    }

    // The folder of a repository-relative path, empty at the root.
    static string FolderOf(string path) => path[..Math.Max(path.LastIndexOf('/'), 0)];

    // The full names of the types a source declares, with their nesting and number of type parameters. A file-local type,
    // and a type nested in one, is its file's own and is left out.
    static IEnumerable<string> TypeNames(string source) =>
        CSharpSyntaxTree
            .ParseText(source)
            .GetRoot()
            .DescendantNodes()
            .OfType<BaseTypeDeclarationSyntax>()
            .Where(type =>
                !type.AncestorsAndSelf()
                    .OfType<BaseTypeDeclarationSyntax>()
                    .Any(outer => outer.Modifiers.Any(SyntaxKind.FileKeyword))
            )
            .Select(type =>
                string.Join(
                    '.',
                    type.AncestorsAndSelf()
                        .Reverse()
                        .Select(part =>
                            part switch
                            {
                                BaseNamespaceDeclarationSyntax space => space.Name.ToString(),
                                TypeDeclarationSyntax { TypeParameterList: { } list } generic =>
                                    $"{generic.Identifier.ValueText}<{new string(',', list.Parameters.Count - 1)}>",
                                BaseTypeDeclarationSyntax outer => outer.Identifier.ValueText,
                                _ => null,
                            }
                        )
                        .OfType<string>()
                )
            );
}
