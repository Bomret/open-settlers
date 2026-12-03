using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The jobs of the content catalog (ADR 0020): the catalog's refusals, order, and lookups, what the exporters write for a job with no
// original code, the readout, and the play script's lookup by stable name, with made-up entries.
[TestClass]
public sealed class JobCatalogTests
{
    static JobEntry Entry(string name, int? code = null) => new() { Name = name, OriginalCode = code };

    [TestMethod]
    public void TheCatalogOrdersItsJobsByStableNameWhateverOrderTheSourceGives()
    {
        var forward = new ContentCatalog([], null, [Entry("woodcutter"), Entry("baker"), Entry("carrier")]);
        var backward = new ContentCatalog([], null, [Entry("carrier"), Entry("baker"), Entry("woodcutter")]);

        forward.Jobs.Select(entry => entry.Name).ToArray().Should().Equal(["baker", "carrier", "woodcutter"]);
        backward
            .Jobs.Select(entry => entry.Name)
            .ToArray()
            .Should()
            .Equal([.. forward.Jobs.Select(entry => entry.Name)]);
    }

    [TestMethod]
    public void TheCatalogRefusesADuplicateNameADuplicateCodeAndABadNameNamingTheEntry()
    {
        var name = FluentActions
            .Invoking(() => new ContentCatalog([], null, [Entry("baker"), Entry("baker")]))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;
        var code = FluentActions
            .Invoking(() => new ContentCatalog([], null, [Entry("baker", 5), Entry("miller", 5)]))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;
        var bad = FluentActions
            .Invoking(() => new ContentCatalog([], null, [Entry("Pig Farmer")]))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;
        var empty = FluentActions
            .Invoking(() => new ContentCatalog([], null, [Entry("")]))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;

        name.Message.Should().Contain("baker");
        code.Message.Should().Contain("miller");
        code.Message.Should().Contain("original code");
        bad.Message.Should().Contain("Pig Farmer");
        empty.Message.Should().Contain("job");
    }

    [TestMethod]
    public void AnUnportedJobIsNeverAnEntryAndAJobTheCatalogLacksIsAnErrorNamingIt()
    {
        var catalog = new ContentCatalog([], null, [Entry("baker")]);

        catalog.EntryOf(new UnportedJob(17)).Should().BeNull();
        catalog.EntryOf(new Miller()).Should().BeNull();
        catalog.Require(new Baker()).Name.Should().Be("baker");
        var error = FluentActions
            .Invoking(() => catalog.Require(new Miller()))
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which;
        error.Message.Should().Contain("miller");
        error.Message.Should().Contain("baker");
        FluentActions
            .Invoking(() => catalog.Require(new UnportedJob(17)))
            .Should()
            .ThrowExactly<InvalidOperationException>();
    }

    [TestMethod]
    public void AJobWithACodeWritesItsCodeAndAJobWithNoneTheWordOfItsNameWithTheLowByteClear()
    {
        var catalog = new ContentCatalog([], null, [Entry("baker", 16), Entry("miller"), Entry("woodcutter", 5)]);

        JobWords.Of(catalog, new Baker()).Should().Be(16);
        JobWords.Of(catalog, new Woodcutter()).Should().Be(5);
        var word = JobWords.Of(catalog, new Miller());
        (word & 0xff).Should().Be(0, because: "it never equals a number of the original");
        word.Should().Be((int)(Fnv1a.Of("miller") & 0x7fffff00));
        JobWords.HasCode(catalog, new Baker()).Should().BeTrue();
        JobWords.HasCode(catalog, new Miller()).Should().BeFalse();
    }

    [TestMethod]
    public void AnUnportedJobWritesItsRawNumberWhateverTheCatalogHolds()
    {
        JobWords.Of(ContentCatalog.Empty, new UnportedJob(17)).Should().Be(17);
        JobWords.HasCode(ContentCatalog.Empty, new UnportedJob(17)).Should().BeTrue();
    }

    [TestMethod]
    public void AJobTheCatalogLacksStopsTheExporterWithAnErrorNamingIt()
    {
        var error = FluentActions
            .Invoking(() => JobWords.Of(ContentCatalog.Empty, new Digger()))
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which;

        error.Message.Should().Contain("digger");
    }

    // A game on the made-up tables with a layout that stands the castle. With codeless, no job of the catalog has an original code, as
    // under the basic set; a job named in omit is left out of the catalog.
    static Game Started(bool codeless, string? omit)
    {
        var layout = Layout.Read(LayoutText.Text(extra: """ "castle": {"x": 10, "y": 10} """), "test.jsonc").Layout!;
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[MapObject.Flag.Code] = 3;
        var jobs = TestCatalog.Jobs(codes: !codeless).Where(entry => entry.Name != omit);
        var buildings = TestCatalog.Buildings(door: 8);
        var game = GameFactory.Create(
            new RuleTables(
                classes,
                MadeProgram.MadeStartStock(),
                catalog: new ContentCatalog(TestCatalog.StandIn(buildings).Goods, buildings, jobs)
            ),
            layout.BuildMap()
        );
        layout.Apply(game).Should().BeNull();

        return game;
    }

    [TestMethod]
    public void AJobWithNoCodeExportsItsWordAndShowsItsNameWithNoRawValueBesideIt()
    {
        var game = Started(codeless: true, omit: null);

        var settler = game.Settlers[0];
        var catalog = game.Tables.Catalog;
        settler.Job.Should().Be(new CastleSettler());
        game.History.Events.Of(game.History.SettlerId(0))
            .Last()
            .State.Fields.Single(f => f.Field == "job")
            .Value.Should()
            .Be(JobWords.Of(catalog, settler.Job));
        JobWords.Of(catalog, settler.Job).Should().Be((int)(Fnv1a.Of("castle-settler") & 0x7fffff00));
        var line = Thing.Of(settler, catalog).Line();
        line.Should().Contain("castle-settler");
        line.Contains("job=").Should().BeFalse(because: "a job with no code shows its name alone");
    }

    [TestMethod]
    public void AJobWithACodeShowsItsNumberBesideItsName()
    {
        var game = Started(codeless: false, omit: null);

        var line = Thing.Of(game.Settlers[0], game.Tables.Catalog).Line();

        line.Should().Contain("job=4 ");
        line.Should().Contain("castle-settler");
        game.History.Events.Of(game.History.SettlerId(0))
            .Last()
            .State.Fields.Single(f => f.Field == "job")
            .Value.Should()
            .Be(4);
    }

    [TestMethod]
    public void TheDigestOfJobsWithNoCodeIsTheSameOnEveryRunAndDiffersFromTheOneOfTheirOriginalCodes()
    {
        var first = Started(codeless: true, omit: null).Digest();
        var again = Started(codeless: true, omit: null).Digest();
        var coded = Started(codeless: false, omit: null).Digest();

        again.Should().Be(first);
        coded.Should().NotBe(first);
    }

    // The digest's by-name part for a codeless job's waiting settler is in the class of the same name in src/Adapters.Tests: it reads
    // the digest's waiting part (GameDigest.MixWaiting), which is internal to the adapters.

    [TestMethod]
    public void ARuleThatMeetsAJobTheCatalogLacksStopsWithAnErrorNamingIt()
    {
        // The castle's first settler is the first the exporters meet.
        var error = FluentActions
            .Invoking(() => Started(codeless: false, omit: "castle-settler"))
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which;

        error.Message.Should().Contain("castle-settler");
    }

    [TestMethod]
    public void AScriptNamesAJobByItsStableNameWhichTheCatalogOfEitherSetHolds()
    {
        foreach (var job in Job.Ported)
        {
            var (selector, problem) = ThingSelector.Parse(job.Name);
            selector.Should().NotBeNull(because: $"{job.Name}: {problem}");
            FastForwardJobStep.Named(job.Name).Should().Be(job, because: job.Name);
        }

        FastForwardJobStep.Named("chef").Should().BeNull();
        FastForwardJobStep.Named("unported-9").Should().BeNull();
    }

    [TestMethod]
    public void TheJobsOfTheMadeUpCatalogsAreTheJobsOfTheEngine()
    {
        TestCatalog
            .Default.Jobs.Select(entry => entry.Name)
            .ToArray()
            .Should()
            .Equal([.. Job.Ported.Select(job => job.Name).Order(StringComparer.Ordinal)]);
    }
}
