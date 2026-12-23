using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Generators;

namespace OpenSettlers.Tests;

// The job lookup generator (ADR 0016) writes Job.Of from the sealed job types it finds and fails the build on a malformed job.
[TestClass]
public sealed class JobGeneratorTests
{
    const string Domain = """
        namespace OpenSettlers.Domain.Jobs;
        public abstract partial record Job { public abstract int Code { get; } }
        public sealed record UnportedJob(int Code) : Job { public override int Code { get; } = Code; }
        [System.AttributeUsage(System.AttributeTargets.Class, AllowMultiple = true)]
        public sealed class JobNameAttribute(string name, string evidence) : System.Attribute { public int Level { get; init; } = -1; }
        """;

    static readonly MetadataReference[] References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    static (ImmutableArray<Diagnostic> Diagnostics, string Text, Compilation Output) Run(params string[] sources)
    {
        var trees = sources.Select(source => CSharpSyntaxTree.ParseText(source)).ToArray();
        var compilation = CSharpCompilation.Create(
            "Domain",
            trees,
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new JobLookupGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        var text = string.Concat(driver.GetRunResult().GeneratedTrees.Select(tree => tree.ToString()));
        return (diagnostics, text, output);
    }

    static string JobSource(string declaration, string name, string number) =>
        $$"""
            namespace OpenSettlers.Domain.Jobs;
            [JobName("{{name.ToLowerInvariant()}}", "made-up evidence")]
            {{declaration}} {{name}} : Job { {{number}} public override int Code => Number; }
            """;

    static readonly string[] WellFormed =
    [
        Domain,
        JobSource("public sealed record", "Alpha", "public const int Number = 1;"),
        JobSource("public sealed record", "Beta", "public const int Number = 2;"),
        """
            namespace OpenSettlers.Domain.Jobs;
            [JobName("range-0", "made-up evidence", Level = 0)]
            [JobName("range-1", "made-up evidence", Level = 1)]
            [JobName("range-2", "made-up evidence", Level = 2)]
            public sealed record Range(int Level) : Job
            {
                public const int Number = 10;
                public const int LastNumber = 12;
                public override int Code => Number + Level;
            }
            """,
    ];

    [TestMethod]
    public void AWellFormedSetOfJobsGivesNoDiagnosticAndAnOfThatCompiles()
    {
        var (diagnostics, text, output) = Run(WellFormed);

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
        output
            .GetDiagnostics()
            .Count(d => d.Severity == DiagnosticSeverity.Error)
            .Should()
            .Be(0, because: string.Join("; ", output.GetDiagnostics()));
        text.Should().Contain("Domain.Jobs.Alpha()");
        text.Should().Contain("Domain.Jobs.Range(code - 10)");
        text.Should().Contain("new UnportedJob(code)");
    }

    [TestMethod]
    public void TheGeneratedTextIsTheSameOnEveryRunWhateverTheOrderOfTheSources()
    {
        var first = Run(WellFormed).Text;
        var second = Run(WellFormed).Text;
        var reversed = Run([.. WellFormed.Reverse()]).Text;

        second.Should().Be(first);
        reversed.Should().Be(first);
    }

    [TestMethod]
    public void AJobTypeThatIsNotSealedIsABuildErrorNamingTheClass()
    {
        var (diagnostics, _, _) = Run(Domain, JobSource("public record", "Loose", "public const int Number = 1;"));

        var error = diagnostics.Single(d => d.Id == "JOB001");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("Loose");
    }

    [TestMethod]
    public void TwoJobsWithOneNumberAreABuildErrorNamingBothClasses()
    {
        var (diagnostics, _, _) = Run(
            Domain,
            JobSource("public sealed record", "Alpha", "public const int Number = 4;"),
            JobSource("public sealed record", "Beta", "public const int Number = 4;")
        );

        var error = diagnostics.Single(d => d.Id == "JOB002");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("Alpha");
        error.GetMessage().Should().Contain("Beta");
    }

    [TestMethod]
    public void ARangeThatOverlapsAnotherJobsNumberIsABuildError()
    {
        var (diagnostics, _, _) = Run(
            Domain,
            JobSource("public sealed record", "Alpha", "public const int Number = 11;"),
            WellFormed[3]
        );

        diagnostics.Count(d => d.Id == "JOB002").Should().Be(1);
    }

    [TestMethod]
    public void AnOverlapNamesANumberTheTwoJobsShare()
    {
        var (diagnostics, _, _) = Run(
            Domain,
            JobSource("public sealed record", "Alpha", "public const int Number = 11;"),
            WellFormed[3]
        );

        diagnostics.Single(d => d.Id == "JOB002").GetMessage().Should().Contain("number 11 ");
    }

    [TestMethod]
    public void AJobSplitOverPartsThatBothNameJobIsOneJob()
    {
        var (diagnostics, text, _) = Run(
            Domain,
            """
            namespace OpenSettlers.Domain.Jobs;
            [JobName("split", "made-up evidence")]
            public sealed partial record Split : Job { public const int Number = 9; public override int Code => Number; }
            public sealed partial record Split : Job;
            """
        );

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
        text.Should().Contain("9 => new global::OpenSettlers.Domain.Jobs.Split()");
    }

    [TestMethod]
    public void AJobTypeThatDeclaresNoNumberIsACodelessJobWithAStableNameAndNoArmInTheLookupByNumber()
    {
        var (diagnostics, text, output) = Run(
            Domain,
            JobSource("public sealed record", "Alpha", "public const int Number = 1;"),
            """
            namespace OpenSettlers.Domain.Jobs;
            [JobName("codeless", "made-up evidence")]
            public sealed record Codeless : Job { public override int Code => 0; }
            """
        );

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
        output.GetDiagnostics().Count(d => d.Severity == DiagnosticSeverity.Error).Should().Be(0);
        text.Should().Contain("\"codeless\" => new global::OpenSettlers.Domain.Jobs.Codeless()");
        text.Should().Contain("global::OpenSettlers.Domain.Jobs.Codeless => \"codeless\"");
        text.Contains("1 => new global::OpenSettlers.Domain.Jobs.Codeless()").Should().BeFalse();
        text.Should().Contain("code is 1;");
    }

    [TestMethod]
    public void TheGeneratedIsPortedIsNotPublicApi()
    {
        var (_, text, _) = Run(WellFormed);

        text.Should().Contain("internal static bool IsPorted");
        text.Contains("public static bool IsPorted").Should().BeFalse();
    }

    [TestMethod]
    public void ALastNumberThatIsNotAConstantIsABuildErrorNamingTheClass()
    {
        var (diagnostics, _, _) = Run(
            Domain,
            """
            namespace OpenSettlers.Domain.Jobs;
            public sealed record Fickle(int Level) : Job
            {
                public const int Number = 3;
                public static readonly int LastNumber = 4;
                public override int Code => Number + Level;
            }
            """
        );

        var error = diagnostics.Single(d => d.Id == "JOB003");
        error.GetMessage().Should().Contain("Fickle");
        error.GetMessage().Should().Contain("'public const int LastNumber'");
    }

    [TestMethod]
    public void ALastNumberBelowTheNumberIsABuildErrorNamingTheClassAndNoCompilerError()
    {
        var (diagnostics, text, output) = Run(
            Domain,
            """
            namespace OpenSettlers.Domain.Jobs;
            public sealed record Backward(int Level) : Job
            {
                public const int Number = 7;
                public const int LastNumber = 5;
                public override int Code => Number + Level;
            }
            """
        );

        var error = diagnostics.Single(d => d.Id == "JOB004");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("Backward");
        text.Contains("Backward").Should().BeFalse();
        output.GetDiagnostics().Count(d => d.Severity == DiagnosticSeverity.Error).Should().Be(0);
    }

    [TestMethod]
    public void AnUnrelatedChangeToTheCompilationRerunsNoOutput()
    {
        var compilation = CSharpCompilation.Create(
            "Domain",
            WellFormed.Select(source => CSharpSyntaxTree.ParseText(source)),
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new JobLookupGenerator().AsSourceGenerator()],
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, true)
        );
        driver = driver.RunGenerators(compilation);
        driver = driver.RunGenerators(
            compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("namespace Other; public sealed class Unrelated;"))
        );

        var reasons = driver
            .GetRunResult()
            .Results.Single()
            .TrackedOutputSteps.Values.SelectMany(steps => steps)
            .SelectMany(step => step.Outputs)
            .Select(output => output.Reason)
            .ToArray();
        (reasons.Length > 0).Should().BeTrue();
        reasons
            .Select(reason => reason == IncrementalStepRunReason.Cached ? IncrementalStepRunReason.Unchanged : reason)
            .ToArray()
            .Should()
            .Equal([.. Enumerable.Repeat(IncrementalStepRunReason.Unchanged, reasons.Length)]);
    }

    [TestMethod]
    public void ANumberThatIsNotAConstantIsABuildErrorNamingTheClass()
    {
        var (diagnostics, _, _) = Run(
            Domain,
            JobSource("public sealed record", "Fickle", "public static readonly int Number = 3;")
        );

        var error = diagnostics.Single(d => d.Id == "JOB003");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("Fickle");
        error.GetMessage().Should().Contain("'public const int Number'");
    }

    [TestMethod]
    public void ACompilationThatDoesNotDeclareJobGetsNoOutput()
    {
        var (diagnostics, text, _) = Run("namespace Other; public sealed record Alpha;");

        diagnostics.Length.Should().Be(0);
        text.Should().Be("");
    }

    [TestMethod]
    public void AnAbstractJobIsNoJob()
    {
        var (diagnostics, text, _) = Run(
            Domain,
            """
            namespace OpenSettlers.Domain.Jobs;
            public abstract record Middle : Job;
            """
        );

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
        text.Contains("Middle").Should().BeFalse();
    }

    [TestMethod]
    public void TheUnportedJobIsNoJobOfItsOwn()
    {
        // This UnportedJob is not sealed, has no number and no name, so a generator that took it for a job would report it.
        var (diagnostics, _, _) = Run(
            """
            namespace OpenSettlers.Domain.Jobs;
            public abstract partial record Job { public abstract int Code { get; } }
            public record UnportedJob(int Code) : Job { public override int Code { get; } = Code; }
            """
        );

        diagnostics.Length.Should().Be(0, because: string.Join("; ", diagnostics));
    }

    [TestMethod]
    public void TheGeneratedNameAndEvidenceAreWhatTheJobTypeDeclares()
    {
        var (_, text, output) = Run(WellFormed);

        text.Should().Contain("public string Name");
        text.Should().Contain("\"alpha\"");
        text.Should().Contain("\"range-2\"");
        text.Should().Contain("\"made-up evidence\"");
        output
            .GetDiagnostics()
            .Count(d => d.Severity == DiagnosticSeverity.Error)
            .Should()
            .Be(0, because: string.Join("; ", output.GetDiagnostics()));
    }

    [TestMethod]
    public void TwoJobsWithOneNameAreABuildErrorNamingBothClasses()
    {
        var (diagnostics, _, _) = Run(
            Domain,
            JobSource("public sealed record", "Alpha", "public const int Number = 1;"),
            """
            namespace OpenSettlers.Domain.Jobs;
            [JobName("alpha", "made-up evidence")]
            public sealed record Twin : Job { public const int Number = 2; public override int Code => Number; }
            """
        );

        var error = diagnostics.Single(d => d.Id == "JOB005");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("Alpha");
        error.GetMessage().Should().Contain("Twin");
        error.GetMessage().Should().Contain("'alpha'");
    }

    [TestMethod]
    public void TwoLevelsOfARangeWithOneNameAreABuildError()
    {
        var (diagnostics, _, _) = Run(
            Domain,
            """
            namespace OpenSettlers.Domain.Jobs;
            [JobName("same", "made-up evidence", Level = 0)]
            [JobName("same", "made-up evidence", Level = 1)]
            public sealed record Pair(int Level) : Job
            {
                public const int Number = 5;
                public const int LastNumber = 6;
                public override int Code => Number + Level;
            }
            """
        );

        diagnostics.Count(d => d.Id == "JOB005").Should().Be(1);
    }

    [TestMethod]
    public void AJobWithNoNameIsABuildErrorNamingTheClass()
    {
        var (diagnostics, _, _) = Run(
            Domain,
            """
            namespace OpenSettlers.Domain.Jobs;
            public sealed record Nameless : Job { public const int Number = 5; public override int Code => Number; }
            """
        );

        var error = diagnostics.Single(d => d.Id == "JOB006");
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain("Nameless");
    }

    [TestMethod]
    public void ARangeThatLeavesALevelWithoutANameIsABuildErrorNamingTheLevel()
    {
        var (diagnostics, _, _) = Run(
            Domain,
            """
            namespace OpenSettlers.Domain.Jobs;
            [JobName("short-0", "made-up evidence", Level = 0)]
            public sealed record Short(int Level) : Job
            {
                public const int Number = 5;
                public const int LastNumber = 6;
                public override int Code => Number + Level;
            }
            """
        );

        var error = diagnostics.Single(d => d.Id == "JOB006");
        error.GetMessage().Should().Contain("Short");
        error.GetMessage().Should().Contain("level 1");
    }

    [TestMethod]
    [DataRow("Alpha")]
    [DataRow("two words")]
    [DataRow("")]
    public void ANameOutsideLowercaseLettersDigitsAndHyphensIsABuildError(string name)
    {
        var (diagnostics, _, _) = Run(
            Domain,
            $$"""
            namespace OpenSettlers.Domain.Jobs;
            [JobName("{{name}}", "made-up evidence")]
            public sealed record Odd : Job { public const int Number = 5; public override int Code => Number; }
            """
        );

        var error = diagnostics.Single(d => d.Id == "JOB007");
        error.GetMessage().Should().Contain("Odd");
    }

    [TestMethod]
    [DataRow(
        """[JobName("short-0", "made-up evidence", Level = 0)] [JobName("short-1", "made-up evidence", Level = 1)] [JobName("short-0-again", "made-up evidence", Level = 0)]"""
    )]
    [DataRow(
        """[JobName("short-0", "made-up evidence", Level = 0)] [JobName("short-1", "made-up evidence", Level = 1)] [JobName("short-9", "made-up evidence", Level = 9)]"""
    )]
    public void ADuplicateOrOutOfRangeLevelOfAJobNameIsABuildError(string names)
    {
        var (diagnostics, _, _) = Run(
            Domain,
            $$"""
            namespace OpenSettlers.Domain.Jobs;
            {{names}}
            public sealed record Short(int Level) : Job
            {
                public const int Number = 5;
                public const int LastNumber = 6;
                public override int Code => Number + Level;
            }
            """
        );

        var error = diagnostics.Single(d => d.Id == "JOB008");
        error.GetMessage().Should().Contain("Short");
    }
}
