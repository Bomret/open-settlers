using System;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Jobs;

// A job is a type (ADR 0016): Job.Of finds the type of a number, and the table answers the original's number gave sit on the types.
[TestClass]
public sealed class JobTests
{
    static readonly (int Code, Type Type)[] Ported =
    [
        (0, typeof(Carrier)),
        (1, typeof(Boatman)),
        (2, typeof(Digger)),
        (3, typeof(Builder)),
        (4, typeof(CastleSettler)),
        (5, typeof(Woodcutter)),
        (6, typeof(Sawmiller)),
        (7, typeof(Stonecutter)),
        (8, typeof(Forester)),
        (9, typeof(Miner)),
        (10, typeof(SmelterWorker)),
        (11, typeof(Fisher)),
        (12, typeof(PigFarmer)),
        (13, typeof(Butcher)),
        (14, typeof(Farmer)),
        (15, typeof(Miller)),
        (16, typeof(Baker)),
        (17, typeof(BoatBuilder)),
        (18, typeof(Toolmaker)),
        (19, typeof(Weaponsmith)),
        (20, typeof(Geologist)),
        (21, typeof(Jobless)),
    ];

    [TestMethod]
    public void OfGivesAJobWhoseCodeIsTheNumberForEveryByte()
    {
        for (var code = 0; code <= 255; code++)
        {
            Job.Of(code).OriginalCode.Should().Be((int?)code, because: $"job {code}");
        }
    }

    [TestMethod]
    public void OfGivesTheTypeOfEachPortedNumber()
    {
        foreach (var (code, type) in Ported)
        {
            Job.Of(code).GetType().Should().Be(type, because: $"job {code}");
        }
    }

    [TestMethod]
    public void OfGivesAKnightOfTheLevelForTheNumbers22To26()
    {
        for (var code = 22; code <= 26; code++)
        {
            Job.Of(code).Should().Be(new Knight(code - 22), because: $"job {code}");
        }
    }

    [TestMethod]
    public void OfGivesAnUnportedJobForEveryOtherNumber()
    {
        var ported = Ported.Select(entry => entry.Code).Concat(Enumerable.Range(22, 5)).ToHashSet();
        for (var code = 0; code <= 255; code++)
        {
            if (!ported.Contains(code))
            {
                Job.Of(code).Should().Be(new UnportedJob(code), because: $"job {code}");
            }
        }
    }

    [TestMethod]
    public void AJobBuiltAnyOtherWayEqualsOfItsNumber()
    {
        ((Job)new Carrier()).Should().Be(Job.Of(0));
        ((Job)new Woodcutter()).Should().Be(Job.Of(5));
        ((Job)new Fisher()).Should().Be(Job.Of(11));
        ((Job)new Jobless()).Should().Be(Job.Of(21));
        ((Job)new Knight(2)).Should().Be(Job.Of(24));
        new UnportedJob(28).GetHashCode().Should().Be(Job.Of(28).GetHashCode());
        new Knight(2).Promoted.Should().Be(new Knight(3));
        FluentActions.Invoking(() => _ = new Knight(4).Promoted).Should().ThrowExactly<ArgumentException>();
        new Knight(4).CanBePromoted.Should().BeFalse();
    }

    [TestMethod]
    public void AJobPrintsAsItsStableNameAndAnUnportedJobAsItsRawNumber()
    {
        new Woodcutter().ToString().Should().Be("woodcutter");
        new Knight(2).ToString().Should().Be("knight-level-2");
        new UnportedJob(28).ToString().Should().Be("28");
    }

    [TestMethod]
    public void EveryPortedJobAndEveryKnightLevelHasAStableNameWithItsEvidence()
    {
        Job.Ported.Should().HaveCount(Ported.Length + 5 + 1);
        var names = Job.Ported.Select(job => job.Name).ToArray();
        names.Should().OnlyHaveUniqueItems();
        foreach (var job in Job.Ported)
        {
            (job.Name.Length > 0 && job.Name.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
                .Should()
                .BeTrue(because: job.Name);
            string.IsNullOrWhiteSpace(job.NameEvidence).Should().BeFalse(because: $"the evidence of {job.Name}");
        }

        for (var level = 0; level < 5; level++)
        {
            new Knight(level).Name.Should().Be($"knight-level-{level}");
        }

        new Woodcutter().Name.Should().Be("woodcutter");
        new CastleSettler().Name.Should().Be("castle-settler");
        new PigFarmer().Name.Should().Be("pig-farmer");
    }

    [TestMethod]
    public void TheConverterWorkerIsAJobOfTheEnginesOwnWithAStableNameAndNoNumber()
    {
        new ConverterWorker().OriginalCode.Should().BeNull();
        new ConverterWorker().Name.Should().Be("converter-worker");
        Job.Named("converter-worker").Should().Be(new ConverterWorker());
        Job.Ported.Should().Contain(new ConverterWorker());
        Enumerable
            .Range(0, 256)
            .Any(code => Job.Of(code) is ConverterWorker)
            .Should()
            .BeFalse(because: "no number of the original gives the converter worker");
        Enumerable.Range(0, 256).Count(code => Job.Of(code).OriginalCode == code).Should().Be(256);
    }

    [TestMethod]
    public void AnUnportedJobHasNoNameAndNoEvidence()
    {
        new UnportedJob(28).Name.Should().Be("");
        new UnportedJob(28).NameEvidence.Should().Be("");
        Job.Ported.Should().NotContain(new UnportedJob(28));
    }

    [TestMethod]
    public void TheRegistryKeepsItsOrderByTypeNameThenLevel()
    {
        var keys = Job.Ported.Select(job => job.GetType().Name).ToArray();

        keys.Should().Equal([.. keys.OrderBy(key => key, StringComparer.Ordinal)]);
        Job.Ported.OfType<Knight>()
            .ToArray()
            .Should()
            .Equal([.. Enumerable.Range(0, 5).Select(level => new Knight(level))]);
    }

    [TestMethod]
    public void NamedFindsEachJobByItsStableNameAndNothingElse()
    {
        foreach (var job in Job.Ported)
        {
            Job.Named(job.Name).Should().Be(job, because: job.Name);
        }

        Job.Named("chef").Should().BeNull();
        Job.Named("").Should().BeNull();
        Job.Named("Woodcutter").Should().BeNull();
        Job.Named("unported-9").Should().BeNull();
    }

    [TestMethod]
    public void AnUnportedJobRefusesANumberAnotherJobOwns()
    {
        foreach (var code in new[] { 0, 5, 9, 10, 11, 18, 19, 20, 21, 22, 26 })
        {
            FluentActions
                .Invoking(() => new UnportedJob(code))
                .Should()
                .ThrowExactly<ArgumentException>(because: $"job {code}");
        }
    }

    [TestMethod]
    public void AKnightCanBePromotedBelowItsLastLevelAndTheLastLevelMatchesTheNumbersTheLookupKnows()
    {
        for (var level = 0; level < 4; level++)
        {
            new Knight(level).CanBePromoted.Should().BeTrue(because: $"level {level}");
        }

        var last = Knight.LastLevel;
        new Knight(last).CanBePromoted.Should().BeFalse();
        ((Job)new Knight(last)).Should().Be(Job.Of(Knight.LastNumber));
        FluentActions.Invoking(() => new Knight(last + 1)).Should().ThrowExactly<ArgumentException>();
    }

    [TestMethod]
    public void AKnightRefusesALevelThatIsNotOneOfItsNumbers()
    {
        foreach (var level in new[] { -22, -17, -1, 5, 100 })
        {
            FluentActions
                .Invoking(() => new Knight(level))
                .Should()
                .ThrowExactly<ArgumentException>(because: $"level {level}");
        }
    }

    [TestMethod]
    public void ASettlerIsNeverWithoutAJob()
    {
        FluentActions
            .Invoking(() => new Settler(null!, 0, 1, 2, 0, new LooksForTree()))
            .Should()
            .ThrowExactly<ArgumentNullException>();
        var settler = new Settler(new Carrier(), 0, 1, 2, 0, new LooksForTree());
        FluentActions.Invoking(() => settler.TakeUp(null!)).Should().ThrowExactly<ArgumentNullException>();
        settler.Job.Should().Be(new Carrier());
    }

    [TestMethod]
    public void AWorkerRequestIsNeverWithoutAJob()
    {
        var built = FluentActions
            .Invoking(() => new WorkerRequest { Job = null!, Tool = Good.None })
            .Should()
            .ThrowExactly<ArgumentNullException>()
            .Which;
        built.ParamName.Should().Be("Job");

        var request = new WorkerRequest { Job = new Carrier(), Tool = Good.None };
        var copied = FluentActions
            .Invoking(() => request with { Job = null! })
            .Should()
            .ThrowExactly<ArgumentNullException>()
            .Which;
        copied.ParamName.Should().Be("Job");
        request.Job.Should().Be(new Carrier());
    }

    [TestMethod]
    public void TheJobTypeHoldsNoAccessorAndNoNumberOfAnyJob()
    {
        const BindingFlags Declared =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;

        // The registry of the generator is the one static member; no number constant and no rule on the type reads a number.
        typeof(Job).GetProperties(Declared).Select(p => p.Name).ToArray().Should().Equal(["Ported"]);
        typeof(Job)
            .GetFields(Declared)
            .Select(field => field.Name)
            .Where(name => !name.StartsWith('<'))
            .ToList()
            .Should()
            .Equal([]);
        var members = typeof(Job).GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        members
            .Any(member => member.Name is "IsKnight" or "IsKnightOrAbove" or "KnightLevel" or "Code")
            .Should()
            .BeFalse();
    }

    [TestMethod]
    public void TheTypesOfTheJobsKeepTheGenericArrivalHomeOfTheOriginalsTableForEveryNumberFrom0To31()
    {
        for (var code = 0; code <= 31; code++)
        {
            var own = code is 5 or 7 or 8 or 11 or 14 or 20 or >= 22;
            Job.Of(code).ArrivesHomeGenerically.Should().Be(!own, because: $"ArrivesHomeGenerically {code}");
        }
    }

    [TestMethod]
    public void AnUnportedJobOfAnExceptedNumberDoesNotArriveGenericallyWhereverItIsBuilt()
    {
        new UnportedJob(27).ArrivesHomeGenerically.Should().BeFalse();
        new UnportedJob(28).ArrivesHomeGenerically.Should().BeFalse();
    }
}
