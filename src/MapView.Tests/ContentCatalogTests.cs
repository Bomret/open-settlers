using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The content catalog of goods (ADR 0020): its order, its refusals, and its lookups, with made-up entries.
[TestClass]
public sealed class ContentCatalogTests
{
    static GoodEntry Entry(
        string name,
        int rank,
        int? code = null,
        GoodClass? request = null,
        FillCounter counter = FillCounter.Low
    ) =>
        new()
        {
            Name = name,
            OriginalCode = code,
            Request = request,
            Counter = counter,
            HandoverCounter = counter,
            CountsAgainstResource1 = false,
            TransportRank = rank,
            PushOutResidue = 0,
        };

    [TestMethod]
    public void TheCatalogOrdersItsGoodsByStableNameWhateverOrderTheSourceGives()
    {
        GoodEntry[] entries =
        [
            Entry("plank", 1),
            Entry("ai-token", 2),
            Entry("log", 3),
            Entry("Zed".ToLowerInvariant(), 4),
        ];

        var forward = new ContentCatalog(entries);
        var backward = new ContentCatalog(entries.Reverse());

        forward.Goods.Select(good => good.Name).ToArray().Should().Equal(["ai-token", "log", "plank", "zed"]);
        backward.Goods.Select(good => good.Name).ToArray().Should().Equal([.. forward.Goods.Select(good => good.Name)]);
    }

    [TestMethod]
    public void TheOrderIsOrdinalSoAHyphenSortsBeforeALetter()
    {
        var catalog = new ContentCatalog([Entry("iron-ore", 1), Entry("iron", 2), Entry("iron2", 3)]);

        catalog.Goods.Select(good => good.Name).ToArray().Should().Equal(["iron", "iron-ore", "iron2"]);
    }

    [TestMethod]
    public void TwoGoodsWithOneStableNameAreRefusedNamingTheGood()
    {
        var error = FluentActions
            .Invoking(() => new ContentCatalog([Entry("log", 1), Entry("log", 2)]))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;

        error.Message.Should().Contain("log");
        error.Message.Should().Contain("stable name");
    }

    [TestMethod]
    public void TwoGoodsWithOneOriginalCodeAreRefusedNamingTheGood()
    {
        var error = FluentActions
            .Invoking(() => new ContentCatalog([Entry("log", 1, code: 7), Entry("plank", 2, code: 7)]))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;

        error.Message.Should().Contain("plank");
        error.Message.Should().Contain("original code");
    }

    [TestMethod]
    [DataRow("Log")]
    [DataRow("iron ore")]
    [DataRow("iron_ore")]
    [DataRow("")]
    [DataRow("ärmel")]
    public void AStableNameOutsideLowercaseLettersDigitsAndHyphensIsRefusedNamingTheGood(string name)
    {
        var error = FluentActions
            .Invoking(() => new ContentCatalog([Entry(name, 1)]))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;

        error.Message.Should().Contain($"'{name}'");
        error.Message.Should().Contain("stable name");
    }

    [TestMethod]
    public void TwoGoodsWithOneTransportRankAreRefusedNamingTheGood()
    {
        var error = FluentActions
            .Invoking(() => new ContentCatalog([Entry("log", 5), Entry("plank", 5)]))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;

        error.Message.Should().Contain("plank");
        error.Message.Should().Contain("transport rank");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-3)]
    public void ATransportRankBelowOneIsRefusedNamingTheGood(int rank)
    {
        var error = FluentActions
            .Invoking(() => new ContentCatalog([Entry("log", rank)]))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;

        error.Message.Should().Contain("log");
        error.Message.Should().Contain("transport rank");
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(8)]
    public void ARequestClassThatDoesNotFitItsRequestWordIsRefusedNamingTheGood(int requestClass)
    {
        var request = new GoodClass { Class = requestClass, Word = RequestWord.First };

        var error = FluentActions
            .Invoking(() => new ContentCatalog([Entry("log", 1, request: request)]))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;

        error.Message.Should().Contain("log");
        error.Message.Should().Contain("request class");
    }

    [TestMethod]
    public void AClassOfZeroToSevenFitsEitherRequestWord()
    {
        var catalog = new ContentCatalog([
            Entry("log", 1, request: new GoodClass { Class = 0, Word = RequestWord.First }),
            Entry("plank", 2, request: new GoodClass { Class = 7, Word = RequestWord.Second }),
        ]);

        catalog.Goods.Length.Should().Be(2);
    }

    [TestMethod]
    public void AGoodIsFoundByItsStableNameAloneAndNoGoodIsNeverFound()
    {
        var catalog = new ContentCatalog([Entry("log", 1, code: 7), Entry("ai-token", 2)]);

        catalog.EntryOf(Good.Log)!.Name.Should().Be("log");
        catalog.EntryOf(new Good { Name = "ai-token" })!.Name.Should().Be("ai-token");
        catalog.EntryOf(new Good { Name = "made-up" }).Should().BeNull(because: "no code stands in for a name");
        catalog.EntryOf(Good.None).Should().BeNull();
    }

    [TestMethod]
    public void RequiringAGoodTheCatalogLacksThrowsAnErrorThatNamesIt()
    {
        var catalog = new ContentCatalog([Entry("log", 1, code: 7)]);

        catalog.Require(Good.Log).Name.Should().Be("log");
        var error = FluentActions
            .Invoking(() => catalog.Require(new Good { Name = "made-up" }))
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which;
        error.Message.Should().Contain("made-up");
        FluentActions.Invoking(() => catalog.Require(Good.None)).Should().ThrowExactly<InvalidOperationException>();
    }
}
