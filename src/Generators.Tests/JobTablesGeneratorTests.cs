using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Generators;

namespace OpenSettlers.Tests;

// The job tables generator (ADR 0016) writes the registry of the tables modules and fails the build on a malformed module.
[TestClass]
public sealed class JobTablesGeneratorTests
{
    const string Base = """
        using System;
        using System.Collections.Generic;
        namespace OpenSettlers.Domain
        {
            public abstract partial record Job { public abstract int Code { get; } }
            public sealed record Alpha : Job { public const int Number = 1; public override int Code => Number; }
            public sealed record Beta : Job { public const int Number = 2; public override int Code => Number; }
        }
        namespace OpenSettlers.Import.HistoryEdition.Tables
        {
            using OpenSettlers.Domain;
            internal interface IJobTables
            {
                Job Job { get; }
                void Read(byte[] exe, ICollection<(Job Job, object Data)> data);
            }
            public abstract class JobTables<TJob> : IJobTables where TJob : Job, new()
            {
                public Job Job { get; } = new TJob();
                public virtual void Read(byte[] exe, ICollection<(Job Job, object Data)> data) { }
            }
            [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
            public sealed class StateNameAttribute(int code, string name, string evidence) : Attribute { }
            [AttributeUsage(AttributeTargets.Assembly)]
            public sealed class CoreStateCodesAttribute(params int[] codes) : Attribute { }
        }
        """;

    // The assembly that holds the core states 2 and 3 of the made-up name table.
    const string Core = "[assembly: OpenSettlers.Import.HistoryEdition.Tables.CoreStateCodes(2, 3)]";

    static readonly MetadataReference[] References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    static (ImmutableArray<Diagnostic> Diagnostics, string Text, Compilation Output) Run(params string[] modules) =>
        Run([.. modules.Prepend(Base).Prepend(Core)], References);

    static (ImmutableArray<Diagnostic> Diagnostics, string Text, Compilation Output) Run(
        string[] sources,
        MetadataReference[] references
    )
    {
        var trees = sources
            .Select(source => CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest)))
            .ToArray();
        var compilation = CSharpCompilation.Create(
            "Adapters",
            trees,
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new JobTablesGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        var text = string.Concat(driver.GetRunResult().GeneratedTrees.Select(tree => tree.ToString()));
        return (diagnostics, text, output);
    }

    static string Module(string name, string job, string attributes = "", string body = "") =>
        $$"""
            namespace OpenSettlers.Import.HistoryEdition.Tables.Jobs;
            {{attributes}}
            public sealed class {{name}} : JobTables<OpenSettlers.Domain.{{job}}> { {{body}} }
            """;

    static readonly string[] WellFormed =
    [
        Module("AlphaTables", "Alpha", "[StateName(0x11, \"acts\", \"why acts\")]"),
        Module("BetaTables", "Beta", "[StateName(0x12, \"rests\", \"why rests\")]"),
    ];

    [TestMethod]
    public void WellFormedModulesGiveARegistryThatBuildsEachAndListsTheirNames()
    {
        var (diagnostics, text, output) = Run(WellFormed);

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
        output
            .GetDiagnostics()
            .Count(d => d.Severity == DiagnosticSeverity.Error)
            .Should()
            .Be(0, because: string.Join("; ", output.GetDiagnostics()));
        text.Should().Contain("new global::OpenSettlers.Import.HistoryEdition.Tables.Jobs.AlphaTables()");
        text.Should().Contain("new global::OpenSettlers.Import.HistoryEdition.Tables.Jobs.BetaTables()");
        text.Contains("JobNames").Should().BeFalse(because: "the registry lists no job names: the job types hold them");
        text.Should().Contain("(17, \"acts\", \"why acts\")");
        text.Should().Contain("(18, \"rests\", \"why rests\")");
    }

    [TestMethod]
    public void TheGeneratedTextIsTheSameWhateverTheOrderOfTheSources()
    {
        Run([.. WellFormed.Reverse()]).Text.Should().Be(Run(WellFormed).Text);
    }

    [TestMethod]
    public void AModuleWithoutItsConstructorIsABuildErrorNamingTheClass()
    {
        var (diagnostics, _, _) = Run(Module("AlphaTables", "Alpha", body: "private AlphaTables() { }"));

        var error = diagnostics.Single(d => d.Id == "TAB001");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("AlphaTables");
    }

    [TestMethod]
    public void AModuleWhoseConstructorTakesArgumentsIsABuildErrorToo()
    {
        var (diagnostics, _, _) = Run(Module("AlphaTables", "Alpha", body: "public AlphaTables(int arg) { }"));

        diagnostics.Single(d => d.Id == "TAB001").GetMessage().Should().Contain("AlphaTables");
    }

    [TestMethod]
    public void ASecondModuleForOneJobIsABuildErrorNamingBothClasses()
    {
        var (diagnostics, _, _) = Run(Module("FirstTables", "Alpha"), Module("SecondTables", "Alpha"));

        var error = diagnostics.Single(d => d.Id == "TAB002");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("FirstTables");
        error.GetMessage().Should().Contain("SecondTables");
    }

    [TestMethod]
    public void TwoModulesThatNameOneStateAreABuildErrorNamingBothClasses()
    {
        var (diagnostics, _, _) = Run(
            Module("AlphaTables", "Alpha", "[StateName(5, \"one\", \"e\")]"),
            Module("BetaTables", "Beta", "[StateName(5, \"two\", \"e\")]")
        );

        var error = diagnostics.Single(d => d.Id == "TAB004");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("AlphaTables");
        error.GetMessage().Should().Contain("BetaTables");
    }

    [TestMethod]
    public void AModuleThatNamesAStateOfTheCoreIsABuildErrorNamingTheClass()
    {
        var (diagnostics, _, _) = Run(Module("AlphaTables", "Alpha", "[StateName(2, \"walks\", \"e\")]"));

        var error = diagnostics.Single(d => d.Id == "TAB006");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("AlphaTables");
    }

    [TestMethod]
    public void AnAssemblyAttributeOfTheSameNameInAnotherNamespaceNamesNoStateOfTheCore()
    {
        var (diagnostics, _, _) = Run(
            """
            [assembly: Other.CoreStateCodes(5)]
            namespace Other
            {
                [System.AttributeUsage(System.AttributeTargets.Assembly)]
                public sealed class CoreStateCodesAttribute(params int[] codes) : System.Attribute { }
            }
            """,
            Module("AlphaTables", "Alpha", "[StateName(5, \"walks\", \"e\")]")
        );

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
    }

    [TestMethod]
    public void AModuleThatNamesOneStateTwiceIsABuildErrorNamingTheClass()
    {
        var (diagnostics, _, _) = Run(
            Module("AlphaTables", "Alpha", "[StateName(9, \"one\", \"e\")][StateName(9, \"two\", \"e\")]")
        );

        var error = diagnostics.Single(d => d.Id == "TAB005");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("AlphaTables");
    }

    [TestMethod]
    public void AGenericModuleIsABuildErrorNamingTheClass()
    {
        var (diagnostics, text, _) = Run(
            """
            namespace OpenSettlers.Import.HistoryEdition.Tables.Jobs;
            public sealed class GenericTables<T> : JobTables<OpenSettlers.Domain.Alpha> { }
            """
        );

        var error = diagnostics.Single(d => d.Id == "TAB007");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("GenericTables");
        text.Contains("GenericTables").Should().BeFalse();
    }

    [TestMethod]
    [DataRow("private", "public")]
    [DataRow("protected", "public")]
    [DataRow("public", "private")]
    [DataRow("public", "private protected")]
    public void AModuleThatIsOrIsNestedInAPrivateOrProtectedTypeIsABuildErrorNamingTheClass(string outer, string inner)
    {
        var (diagnostics, text, output) = Run(
            $$"""
            namespace OpenSettlers.Import.HistoryEdition.Tables.Jobs;
            public class Holder
            {
                {{outer}} class Mid
                {
                    {{inner}} sealed class HiddenTables : JobTables<OpenSettlers.Domain.Alpha> { }
                }
            }
            """
        );

        var error = diagnostics.Single(d => d.Id == "TAB008");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("HiddenTables");
        text.Contains("HiddenTables").Should().BeFalse();
        output.GetDiagnostics().Count(d => d.Severity == DiagnosticSeverity.Error).Should().Be(0);
    }

    [TestMethod]
    public void NoRegistryIsWrittenWhereNoModuleIsDeclared()
    {
        var (diagnostics, text, _) = Run();

        diagnostics.Length.Should().Be(0);
        text.Should().Be(string.Empty);
    }

    [TestMethod]
    public void NoRegistryIsWrittenWhereTheCompilationDeclaresNoJobTablesInSource()
    {
        var (diagnostics, text, _) = Run([Module("AlphaTables", "Alpha")], References);

        diagnostics.Count(d => d.Id.StartsWith("TAB")).Should().Be(0);
        text.Should().Be(string.Empty);
    }

    [TestMethod]
    public void NoRegistryIsWrittenWhereJobTablesComesOnlyFromMetadata()
    {
        var library = CSharpCompilation.Create(
            "Library",
            [CSharpSyntaxTree.ParseText(Base)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );
        using var stream = new MemoryStream();
        library.Emit(stream).Success.Should().BeTrue();
        stream.Position = 0;
        MetadataReference[] references = [.. References, MetadataReference.CreateFromStream(stream)];

        var (diagnostics, text, _) = Run([Module("AlphaTables", "Alpha")], references);

        diagnostics.Count(d => d.Id.StartsWith("TAB")).Should().Be(0);
        text.Should().Be(string.Empty);
    }

    [TestMethod]
    public void AnAbstractModuleIsNoModule()
    {
        var (diagnostics, text, _) = Run(
            """
            namespace OpenSettlers.Import.HistoryEdition.Tables.Jobs;
            public abstract class BaseTables<T> : JobTables<OpenSettlers.Domain.Alpha> where T : class { }
            """
        );

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
        text.Should().Be("");
    }

    [TestMethod]
    public void AModuleNestedInAGenericTypeIsABuildErrorNamingTheClass()
    {
        var (diagnostics, text, _) = Run(
            """
            namespace OpenSettlers.Import.HistoryEdition.Tables.Jobs;
            public class Outer<T>
            {
                public sealed class InnerTables : JobTables<OpenSettlers.Domain.Alpha> { }
            }
            """
        );

        var error = diagnostics.Single(d => d.Id == "TAB007");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("InnerTables");
        text.Contains("InnerTables").Should().BeFalse();
    }
}
