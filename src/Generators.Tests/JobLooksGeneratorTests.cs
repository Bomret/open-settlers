using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Generators;

namespace OpenSettlers.Tests;

// The job looks generator (ADR 0016, INV-0010) writes one registry for each graphics source from the look modules of the
// compilation and fails the build on a look without its constructor and on two looks for one job under one source.
[TestClass]
public sealed class JobLooksGeneratorTests
{
    const string Framework = """
        global using OpenSettlers.Import.HistoryEdition;
        global using OpenSettlers.Import.ContentSet;
        namespace OpenSettlers.Domain
        {
            public abstract record Job;
            public sealed record Alpha : Job;
            public sealed record Beta : Job;
            public sealed class RuleTables;
        }
        namespace OpenSettlers.Import.HistoryEdition
        {
            using OpenSettlers.Domain;
            public abstract class HistoryEditionLook { }
            public abstract class HistoryEditionLook<TJob> : HistoryEditionLook where TJob : Job { }
        }
        namespace OpenSettlers.Import.ContentSet
        {
            using OpenSettlers.Domain;
            public abstract class OpenSettlersLook { }
            public abstract class OpenSettlersLook<TJob> : OpenSettlersLook where TJob : Job
            {
                protected OpenSettlersLook(string key) { }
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
            "MapView",
            sources.Select(source => CSharpSyntaxTree.ParseText(source)),
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new JobLooksGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        var text = string.Concat(driver.GetRunResult().GeneratedTrees.Select(tree => tree.ToString()));
        return (diagnostics, text, output);
    }

    static readonly string[] WellFormed =
    [
        Framework,
        """
            namespace OpenSettlers.MapView;
            using OpenSettlers.Domain;
            public sealed class BetaLook(RuleTables tables) : HistoryEditionLook<Beta>;
            public sealed class BetaKey() : OpenSettlersLook<Beta>("beta");
            """,
        """
            namespace OpenSettlers.MapView;
            using OpenSettlers.Domain;
            public sealed class AlphaLook(RuleTables tables) : HistoryEditionLook<Alpha>;
            public sealed class AlphaKey() : OpenSettlersLook<Alpha>("alpha");
            """,
    ];

    [TestMethod]
    public void WellFormedLooksGiveNoDiagnosticAndRegistriesThatCompile()
    {
        var (diagnostics, text, output) = Run(WellFormed);

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
        output
            .GetDiagnostics()
            .Count(d => d.Severity == DiagnosticSeverity.Error)
            .Should()
            .Be(0, because: string.Join("; ", output.GetDiagnostics()));
        text.Should().Contain("new global::OpenSettlers.MapView.AlphaLook(tables)");
        text.Should().Contain("new global::OpenSettlers.MapView.AlphaKey()");
    }

    [TestMethod]
    public void EachRegistryHoldsTheLooksOfItsSourceInTheOrderOfTheirFullTypeNames()
    {
        var (_, text, _) = Run(WellFormed);

        (
            text.IndexOf("AlphaLook(tables)", StringComparison.Ordinal)
            < text.IndexOf("BetaLook(tables)", StringComparison.Ordinal)
        )
            .Should()
            .BeTrue();
        (text.IndexOf("AlphaKey()", StringComparison.Ordinal) < text.IndexOf("BetaKey()", StringComparison.Ordinal))
            .Should()
            .BeTrue();
        (
            text.IndexOf("BetaLook(tables)", StringComparison.Ordinal)
            < text.IndexOf("AlphaKey()", StringComparison.Ordinal)
        )
            .Should()
            .BeTrue(because: "the History Edition registry comes first");
    }

    [TestMethod]
    public void TheGeneratedTextIsTheSameWhateverTheOrderOfTheSources()
    {
        Run([.. WellFormed.Reverse()]).Text.Should().Be(Run(WellFormed).Text);
    }

    [TestMethod]
    public void NothingIsWrittenWhereNoLookTypeIsDeclared()
    {
        var (diagnostics, text, _) = Run("namespace Other { public sealed class Plain { } }");

        diagnostics.Length.Should().Be(0);
        text.Should().Be("");
    }

    [TestMethod]
    public void AHistoryEditionLookWithoutTheRuleTablesConstructorIsABuildErrorNamingTheClass()
    {
        var (diagnostics, text, _) = Run(
            Framework,
            """
            namespace OpenSettlers.MapView;
            using OpenSettlers.Domain;
            public sealed class LoneLook : HistoryEditionLook<Alpha>
            {
                public LoneLook() { }
            }
            """
        );

        var error = diagnostics.Single(d => d.Id == "LOOK001");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("LoneLook");
        text.Contains("LoneLook").Should().BeFalse();
    }

    [TestMethod]
    public void AnOpenSettlersLookWithoutTheParameterlessConstructorIsABuildErrorNamingTheClass()
    {
        var (diagnostics, text, _) = Run(
            Framework,
            """
            namespace OpenSettlers.MapView;
            using OpenSettlers.Domain;
            public sealed class LoneKey : OpenSettlersLook<Alpha>
            {
                public LoneKey(string key) : base(key) { }
            }
            """
        );

        var error = diagnostics.Single(d => d.Id == "LOOK001");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("LoneKey");
        text.Contains("LoneKey").Should().BeFalse();
    }

    [TestMethod]
    public void TwoHistoryEditionLooksForOneJobAreABuildErrorNamingBothClassesAndTheJob()
    {
        var (diagnostics, _, _) = Run(
            Framework,
            """
            namespace OpenSettlers.MapView;
            using OpenSettlers.Domain;
            public sealed class FirstLook(RuleTables tables) : HistoryEditionLook<Alpha>;
            public sealed class SecondLook(RuleTables tables) : HistoryEditionLook<Alpha>;
            """
        );

        var error = diagnostics.Single(d => d.Id == "LOOK002");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("FirstLook");
        error.GetMessage().Should().Contain("SecondLook");
        error.GetMessage().Should().Contain("Alpha");
    }

    [TestMethod]
    public void TwoOpenSettlersLooksForOneJobAreABuildError()
    {
        var (diagnostics, _, _) = Run(
            Framework,
            """
            namespace OpenSettlers.MapView;
            using OpenSettlers.Domain;
            public sealed class FirstKey() : OpenSettlersLook<Alpha>("one");
            public sealed class SecondKey() : OpenSettlersLook<Alpha>("two");
            """
        );

        diagnostics.Single().Id.Should().Be("LOOK002");
    }

    [TestMethod]
    public void AGenericLookOfEitherSourceIsABuildErrorNamingTheClass()
    {
        var (diagnostics, text, _) = Run(
            Framework,
            """
            namespace OpenSettlers.MapView;
            using OpenSettlers.Domain;
            public sealed class GenericLook<T>(RuleTables tables) : HistoryEditionLook<Alpha>;
            public sealed class GenericKey<T>() : OpenSettlersLook<Beta>("beta");
            """
        );

        diagnostics.Select(d => d.Id).ToArray().Should().Equal(["LOOK003", "LOOK003"]);
        diagnostics[0].GetMessage().Should().Contain("GenericLook");
        diagnostics[1].GetMessage().Should().Contain("GenericKey");
        text.Contains("GenericLook<").Should().BeFalse();
    }

    [TestMethod]
    [DataRow("private")]
    [DataRow("protected")]
    public void ALookNestedAsPrivateOrProtectedIsABuildErrorNamingTheClass(string access)
    {
        var (diagnostics, text, _) = Run(
            Framework,
            $$"""
            namespace OpenSettlers.MapView;
            using OpenSettlers.Domain;
            public class Holder
            {
                {{access}} sealed class HiddenLook(RuleTables tables) : HistoryEditionLook<Alpha>;
                {{access}} sealed class HiddenKey() : OpenSettlersLook<Beta>("beta");
            }
            """
        );

        diagnostics.Select(d => d.Id).ToArray().Should().Equal(["LOOK004", "LOOK004"]);
        diagnostics[0].GetMessage().Should().Contain("HiddenLook");
        diagnostics[1].GetMessage().Should().Contain("HiddenKey");
        text.Contains("Hidden").Should().BeFalse();
    }

    [TestMethod]
    [DataRow("private", "public")]
    [DataRow("private", "internal")]
    [DataRow("protected", "public")]
    public void ALookNestedInAPrivateOrProtectedTypeIsABuildErrorNamingTheClass(string outer, string inner)
    {
        var (diagnostics, text, _) = Run(
            Framework,
            $$"""
            namespace OpenSettlers.MapView;
            using OpenSettlers.Domain;
            public class Holder
            {
                {{outer}} class Mid
                {
                    {{inner}} sealed class DeepLook(RuleTables tables) : HistoryEditionLook<Alpha>;
                    {{inner}} sealed class DeepKey() : OpenSettlersLook<Beta>("beta");
                }
            }
            """
        );

        diagnostics.Select(d => d.Id).ToArray().Should().Equal(["LOOK004", "LOOK004"]);
        diagnostics[0].GetMessage().Should().Contain("DeepLook");
        diagnostics[1].GetMessage().Should().Contain("DeepKey");
        text.Contains("Deep").Should().BeFalse();
    }

    [TestMethod]
    public void APrivateProtectedLookIsABuildErrorNamingTheClass()
    {
        var (diagnostics, text, _) = Run(
            Framework,
            """
            namespace OpenSettlers.MapView;
            using OpenSettlers.Domain;
            public class Holder
            {
                private protected sealed class HiddenLook(RuleTables tables) : HistoryEditionLook<Alpha>;
            }
            """
        );

        diagnostics.Single(d => d.Id == "LOOK004").GetMessage().Should().Contain("HiddenLook");
        text.Contains("HiddenLook").Should().BeFalse();
    }

    [TestMethod]
    public void OneJobMayHaveALookUnderEachSource()
    {
        var (diagnostics, _, _) = Run(
            Framework,
            """
            namespace OpenSettlers.MapView;
            using OpenSettlers.Domain;
            public sealed class AlphaLook(RuleTables tables) : HistoryEditionLook<Alpha>;
            public sealed class AlphaKey() : OpenSettlersLook<Alpha>("alpha");
            """
        );

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
    }

    [TestMethod]
    public void AnAbstractLookIsNoLook()
    {
        var (diagnostics, text, _) = Run(
            Framework,
            """
            namespace OpenSettlers.MapView;
            using OpenSettlers.Domain;
            public abstract class BaseLook : HistoryEditionLook<Alpha>;
            public abstract class BaseKey : OpenSettlersLook<Beta>
            {
                protected BaseKey() : base("beta") { }
            }
            """
        );

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
        text.Contains("Base").Should().BeFalse();
    }

    [TestMethod]
    public void ALookNestedInAGenericTypeIsABuildErrorNamingTheClass()
    {
        var (diagnostics, text, _) = Run(
            Framework,
            """
            namespace OpenSettlers.MapView;
            using OpenSettlers.Domain;
            public class Outer<T>
            {
                public sealed class InnerLook(RuleTables tables) : HistoryEditionLook<Alpha>;
                public sealed class InnerKey() : OpenSettlersLook<Beta>("beta");
            }
            """
        );

        diagnostics.Select(d => d.Id).ToArray().Should().Equal(["LOOK003", "LOOK003"]);
        diagnostics[0].GetMessage().Should().Contain("InnerLook");
        diagnostics[1].GetMessage().Should().Contain("InnerKey");
        text.Contains("Inner").Should().BeFalse();
    }
}
