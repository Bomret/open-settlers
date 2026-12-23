using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Generators;

namespace OpenSettlers.Tests;

// The job rules generator (ADR 0016) writes the registry of the rules modules and fails the build on a malformed module.
[TestClass]
public sealed class JobRulesGeneratorTests
{
    const string Framework = """
        namespace OpenSettlers.Domain.Jobs
        {
            public abstract record Job;
            public sealed record Alpha : Job;
            public sealed record Beta : Job;
        }
        namespace OpenSettlers.Application.Jobs
        {
            public sealed class JobParts;
            public abstract class JobRules { }
            public abstract class JobRules<TJob> : JobRules where TJob : OpenSettlers.Domain.Jobs.Job
            {
                protected JobRules(JobParts parts) { }
            }
        }
        """;

    static readonly MetadataReference[] References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    static (ImmutableArray<Diagnostic> Diagnostics, string Text, Compilation Output) Run(params string[] sources)
    {
        var compilation = CSharpCompilation.Create(
            "Application",
            sources.Select(source => CSharpSyntaxTree.ParseText(source)),
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new JobRulesGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        var text = string.Concat(driver.GetRunResult().GeneratedTrees.Select(tree => tree.ToString()));
        return (diagnostics, text, output);
    }

    static readonly string[] WellFormed =
    [
        Framework,
        """
            namespace OpenSettlers.Application.Jobs;
            public sealed class BetaRules(JobParts parts) : JobRules<OpenSettlers.Domain.Jobs.Beta>(parts);
            """,
        """
            namespace OpenSettlers.Application.Jobs;
            public sealed class AlphaRules(JobParts parts) : JobRules<OpenSettlers.Domain.Jobs.Alpha>(parts);
            """,
    ];

    [TestMethod]
    public void AWellFormedSetOfModulesGivesNoDiagnosticAndARegistryThatCompiles()
    {
        var (diagnostics, text, output) = Run(WellFormed);

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
        output
            .GetDiagnostics()
            .Count(d => d.Severity == DiagnosticSeverity.Error)
            .Should()
            .Be(0, because: string.Join("; ", output.GetDiagnostics()));
        text.Should().Contain("new global::OpenSettlers.Application.Jobs.AlphaRules(parts)");
    }

    [TestMethod]
    public void TheRegistryBuildsTheModulesInTheOrderOfTheirFullTypeNames()
    {
        var (_, text, _) = Run(WellFormed);

        (text.IndexOf("AlphaRules(parts)", StringComparison.Ordinal) > 0).Should().BeTrue();
        (
            text.IndexOf("AlphaRules(parts)", StringComparison.Ordinal)
            < text.IndexOf("BetaRules(parts)", StringComparison.Ordinal)
        )
            .Should()
            .BeTrue();
    }

    [TestMethod]
    public void TheGeneratedTextIsTheSameWhateverTheOrderOfTheSources()
    {
        Run([.. WellFormed.Reverse()]).Text.Should().Be(Run(WellFormed).Text);
    }

    [TestMethod]
    public void AModuleWithoutTheJobPartsConstructorIsABuildErrorNamingTheClass()
    {
        var (diagnostics, text, _) = Run(
            Framework,
            """
            namespace OpenSettlers.Application.Jobs;
            public sealed class LoneRules : JobRules<OpenSettlers.Domain.Jobs.Alpha>
            {
                public LoneRules() : base(new JobParts()) { }
            }
            """
        );

        var error = diagnostics.Single(d => d.Id == "RUL001");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("LoneRules");
        text.Contains("LoneRules").Should().BeFalse();
    }

    [TestMethod]
    public void ASecondModuleForOneJobIsABuildErrorNamingBothClassesAndTheJob()
    {
        var (diagnostics, _, _) = Run(
            Framework,
            """
            namespace OpenSettlers.Application.Jobs;
            public sealed class FirstRules(JobParts parts) : JobRules<OpenSettlers.Domain.Jobs.Alpha>(parts);
            public sealed class SecondRules(JobParts parts) : JobRules<OpenSettlers.Domain.Jobs.Alpha>(parts);
            """
        );

        var error = diagnostics.Single(d => d.Id == "RUL002");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("FirstRules");
        error.GetMessage().Should().Contain("SecondRules");
        error.GetMessage().Should().Contain("Alpha");
    }

    [TestMethod]
    public void AGenericModuleIsABuildErrorNamingTheClass()
    {
        var (diagnostics, text, _) = Run(
            Framework,
            """
            namespace OpenSettlers.Application.Jobs;
            public sealed class GenericRules<T>(JobParts parts) : JobRules<OpenSettlers.Domain.Jobs.Alpha>(parts);
            """
        );

        var error = diagnostics.Single(d => d.Id == "RUL003");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("GenericRules");
        text.Contains("GenericRules").Should().BeFalse();
    }

    [TestMethod]
    [DataRow("private")]
    [DataRow("protected")]
    public void AModuleNestedAsPrivateOrProtectedIsABuildErrorNamingTheClass(string access)
    {
        var (diagnostics, text, _) = Run(
            Framework,
            $$"""
            namespace OpenSettlers.Application.Jobs;
            public class Holder
            {
                {{access}} sealed class HiddenRules(JobParts parts) : JobRules<OpenSettlers.Domain.Jobs.Alpha>(parts);
            }
            """
        );

        var error = diagnostics.Single(d => d.Id == "RUL004");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("HiddenRules");
        text.Contains("HiddenRules").Should().BeFalse();
    }

    [TestMethod]
    [DataRow("private", "public")]
    [DataRow("private", "internal")]
    [DataRow("protected", "public")]
    public void AModuleNestedInAPrivateOrProtectedTypeIsABuildErrorNamingTheClass(string outer, string inner)
    {
        var (diagnostics, text, _) = Run(
            Framework,
            $$"""
            namespace OpenSettlers.Application.Jobs;
            public class Holder
            {
                {{outer}} class Mid
                {
                    {{inner}} sealed class DeepRules(JobParts parts) : JobRules<OpenSettlers.Domain.Jobs.Alpha>(parts);
                }
            }
            """
        );

        var error = diagnostics.Single(d => d.Id == "RUL004");
        error.GetMessage().Should().Contain("DeepRules");
        text.Contains("DeepRules").Should().BeFalse();
    }

    [TestMethod]
    public void APrivateProtectedModuleIsABuildErrorNamingTheClass()
    {
        var (diagnostics, text, _) = Run(
            Framework,
            """
            namespace OpenSettlers.Application.Jobs;
            public class Holder
            {
                private protected sealed class HiddenRules(JobParts parts) : JobRules<OpenSettlers.Domain.Jobs.Alpha>(parts);
            }
            """
        );

        diagnostics.Single(d => d.Id == "RUL004").GetMessage().Should().Contain("HiddenRules");
        text.Contains("HiddenRules").Should().BeFalse();
    }

    [TestMethod]
    public void AModuleNestedInAGenericTypeIsABuildErrorNamingTheClass()
    {
        var (diagnostics, text, _) = Run(
            Framework,
            """
            namespace OpenSettlers.Application.Jobs;
            public class Outer<T>
            {
                public sealed class InnerRules(JobParts parts) : JobRules<OpenSettlers.Domain.Jobs.Alpha>(parts);
            }
            """
        );

        diagnostics.Single(d => d.Id == "RUL003").GetMessage().Should().Contain("InnerRules");
        text.Contains("InnerRules").Should().BeFalse();
    }

    [TestMethod]
    public void AModuleNestedAsInternalOrPublicInAPublicTypeIsBuilt()
    {
        var (diagnostics, text, output) = Run(
            Framework,
            """
            namespace OpenSettlers.Application.Jobs;
            public class Holder
            {
                internal sealed class InnerRules(JobParts parts) : JobRules<OpenSettlers.Domain.Jobs.Alpha>(parts);
                public sealed class OuterRules(JobParts parts) : JobRules<OpenSettlers.Domain.Jobs.Beta>(parts);
            }
            """
        );

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
        text.Should().Contain("new global::OpenSettlers.Application.Jobs.Holder.InnerRules(parts)");
        output
            .GetDiagnostics()
            .Count(d => d.Severity == DiagnosticSeverity.Error)
            .Should()
            .Be(0, because: string.Join("; ", output.GetDiagnostics()));
    }

    [TestMethod]
    public void AnAbstractModuleIsNoModule()
    {
        var (diagnostics, text, _) = Run(
            Framework,
            """
            namespace OpenSettlers.Application.Jobs;
            public abstract class BaseRules<T> : JobRules<T> where T : OpenSettlers.Domain.Jobs.Job
            {
                protected BaseRules() : base(null!) { }
            }
            """
        );

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
        text.Contains("BaseRules").Should().BeFalse();
    }

    [TestMethod]
    public void ACompilationWithNoModulesGetsAnEmptyRegistryThatCompiles()
    {
        var (diagnostics, text, output) = Run(Framework);

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
        text.Should().Contain("JobModules");
        output
            .GetDiagnostics()
            .Count(d => d.Severity == DiagnosticSeverity.Error)
            .Should()
            .Be(0, because: string.Join("; ", output.GetDiagnostics()));
    }

    [TestMethod]
    public void ACompilationThatDoesNotDeclareJobRulesGetsNoOutput()
    {
        var (diagnostics, text, _) = Run("namespace Other; public sealed class Alpha;");

        diagnostics.Length.Should().Be(0);
        text.Should().Be("");
    }
}
