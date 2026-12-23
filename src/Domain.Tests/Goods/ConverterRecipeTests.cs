using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Goods;

// The recipe of an added converter (ADR 0022) on its building type's catalog entry: the catalog accepts a sound one and reads it back
// through the rule tables, and refuses each broken recipe and each mismatch of recipe and worker, naming the building type and the fault.
[TestClass]
public sealed class ConverterRecipeTests
{
    static readonly Good Mithril = new() { Name = "mithril" };

    static ArgumentException Refused(Recipe? recipe, WorkerRequest? worker = null) =>
        FluentActions
            .Invoking(() => ConverterTables.Catalog(recipe, worker ?? ConverterTables.Worker()))
            .Should()
            .Throw<ArgumentException>()
            .Which;

    static void AssertRefusal(ArgumentException refusal, string fault)
    {
        refusal.Message.Should().Contain("'test-converter'");
        refusal.Message.Should().Contain(fault);
    }

    [TestMethod]
    public void ASoundRecipeIsAcceptedAndTheRuleTablesReadItBackByTheBuildingType()
    {
        var recipe = ConverterTables.Recipe();
        var tables = ConverterTables.Tables(recipe);

        tables.RecipeOf(ConverterTables.Played).Should().Be(recipe);
        tables.RecipeOf(BuildingType.Sawmill).Should().BeNull(because: "an original converter has no recipe");
        tables.RecipeOf(BuildingType.None).Should().BeNull();
    }

    [TestMethod]
    public void ARecipeNamingAnInputTheCatalogLacksIsRefused()
    {
        var recipe = ConverterTables.Recipe() with { Inputs = [new RecipeInput { Good = Mithril }] };

        AssertRefusal(Refused(recipe), "input mithril is no good of the catalog");
    }

    [TestMethod]
    public void ARecipeNamingAnOutputTheCatalogLacksIsRefused()
    {
        var recipe = ConverterTables.Recipe() with { Output = Mithril };

        AssertRefusal(Refused(recipe), "output mithril is no good of the catalog");
    }

    [TestMethod]
    public void ARecipeWithNoInputIsRefused()
    {
        AssertRefusal(Refused(ConverterTables.Recipe() with { Inputs = [] }), "has 0 inputs");
    }

    [TestMethod]
    public void ARecipeWithMoreThanTwoInputsIsRefused()
    {
        var recipe = ConverterTables.Recipe() with
        {
            Inputs =
            [
                new RecipeInput { Good = Good.Log },
                new RecipeInput { Good = Good.Grain },
                new RecipeInput { Good = Good.Flour },
            ],
        };

        AssertRefusal(Refused(recipe), "has 3 inputs");
    }

    [TestMethod]
    public void ARecipeNamingOneGoodTwiceIsRefused()
    {
        var recipe = ConverterTables.Recipe() with
        {
            Inputs = [new RecipeInput { Good = Good.Log }, new RecipeInput { Good = Good.Log }],
        };

        AssertRefusal(Refused(recipe), "names the input log twice");
    }

    [TestMethod]
    public void ARecipeWhoseInputNoRequestAsksForIsRefused()
    {
        var recipe = ConverterTables.Recipe() with { Inputs = [new RecipeInput { Good = Good.Fish }] };

        AssertRefusal(Refused(recipe), "input fish has no request class");
    }

    [TestMethod]
    public void TwoInputsThatShareARequestWordAreRefused()
    {
        // The log asks in the second word with the class 2, the stone in the second word with the class 6.
        var recipe = ConverterTables.Recipe() with
        {
            Inputs = [new RecipeInput { Good = Good.Log }, new RecipeInput { Good = Good.Stone }],
        };

        AssertRefusal(Refused(recipe), "share the request word Second");
    }

    [TestMethod]
    public void TwoInputsThatShareAFillByteAreRefused()
    {
        // The log asks in the second word and the grain in the first; both count on their way in the low byte of the fill.
        var recipe = ConverterTables.Recipe() with
        {
            Inputs = [new RecipeInput { Good = Good.Log }, new RecipeInput { Good = Good.Grain }],
        };

        AssertRefusal(Refused(recipe), "share a fill byte");
    }

    [TestMethod]
    public void ARecipeWithNoStretchIsRefused()
    {
        AssertRefusal(Refused(ConverterTables.Recipe() with { Stretches = [] }), "no stretch of work");
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(0x10000)]
    public void AStretchTimeOutsideTheTimersSixteenBitsIsRefused(int time)
    {
        var recipe = ConverterTables.Recipe();
        var stretch = recipe.Stretches[0] with { Time = time };

        AssertRefusal(Refused(recipe with { Stretches = [stretch, .. recipe.Stretches.Skip(1)] }), "stretch time");
    }

    [TestMethod]
    [DataRow(0x7f)]
    [DataRow(0x100)]
    public void AWorkFrameOutsideTheWorkFiguresOfAnAddedConverterIsRefused(int frame)
    {
        AssertRefusal(Refused(ConverterTables.Recipe() with { WorkFrame = frame }), "work frame");
    }

    [TestMethod]
    public void TheBoundsOfTheTimeAndTheFrameAreAccepted()
    {
        var recipe = ConverterTables.Recipe();
        var stretch = recipe.Stretches[0] with { Time = 0xffff };

        _ = ConverterTables.Catalog(recipe with { Stretches = [stretch], WorkFrame = 0x80 });
        _ = ConverterTables.Catalog(recipe with { Stretches = [stretch with { Time = 0 }], WorkFrame = 0xff });
    }

    [TestMethod]
    public void ARecipeOnABuildingWhoseWorkerIsNotTheConverterWorkerIsRefused()
    {
        var miller = new WorkerRequest { Job = new Miller(), Tool = Good.None };

        AssertRefusal(Refused(ConverterTables.Recipe(), miller), "worker is not the converter worker");
    }

    [TestMethod]
    public void ARecipeOnABuildingThatAsksForNoWorkerIsRefused()
    {
        var refusal = FluentActions
            .Invoking(() => ConverterTables.Added(TestCatalog.Of(), ConverterTables.Recipe(), null))
            .Should()
            .Throw<ArgumentException>()
            .Which;

        AssertRefusal(refusal, "worker is not the converter worker");
    }

    [TestMethod]
    public void AConverterWorkerOnABuildingWithNoRecipeIsRefused()
    {
        var refusal = FluentActions
            .Invoking(() => ConverterTables.Added(TestCatalog.Of(), null, ConverterTables.Worker()))
            .Should()
            .Throw<ArgumentException>()
            .Which;

        AssertRefusal(refusal, "worker is the converter worker and it has no recipe");
    }

    [TestMethod]
    public void AnOriginalConverterWithItsOwnJobAndNoRecipeIsAccepted()
    {
        var catalog = ConverterTables.Catalog();

        catalog.Require(BuildingType.Sawmill).Recipe.Should().BeNull();
        catalog.Require(ConverterTables.Type).Recipe.Should().NotBeNull();
        catalog.Buildings.Count(entry => entry.Recipe is not null).Should().Be(1);
    }
}
