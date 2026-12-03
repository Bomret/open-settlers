using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// A good with no original code (ADR 0020), `ai-token`, which only the made-up catalog's data gives: what the exporters write for it
// (the digest, the history's text, the snapshots) and the error a rule gives for a good its game's catalog lacks.
[TestClass]
public sealed class CodelessGoodTests
{
    const string CastleOnly = "\n\"castle\": {\"x\": 10, \"y\": 10}";

    // A game with the castle at 10,10 and its flag as flag 0, on the 26 goods and, where given, the code-less good.
    static Game Started(bool withAiToken)
    {
        var layout = Layout.Read(LayoutText.Text(extra: CastleOnly), "t.jsonc").Layout!;
        var tables = MadeProgram.MadeTables(catalog: withAiToken ? TestCatalog.WithAiToken() : TestCatalog.Of());
        var game = GameFactory.Create(tables, layout.BuildMap());
        layout.Apply(game).Should().BeNull();

        return game;
    }

    [TestMethod]
    public void ACodeLessGoodWithAZeroCountLeavesTheDigestAsItIs()
    {
        var without = Started(withAiToken: false);
        var with = Started(withAiToken: true);

        with.CastleStock.Count(TestCatalog.AiToken).Should().Be(0);
        with.Digest().Should().Be(without.Digest());
    }

    [TestMethod]
    public void ACodeLessGoodWithANonZeroCountChangesTheDigestAndEachCountGivesItsOwn()
    {
        var game = Started(withAiToken: true);
        var none = game.Digest();

        game.CastleStock.Add(TestCatalog.AiToken);
        var one = game.Digest();
        game.CastleStock.Add(TestCatalog.AiToken);
        var two = game.Digest();
        game.CastleStock.Take(TestCatalog.AiToken);
        game.CastleStock.Take(TestCatalog.AiToken);

        one.Should().NotBe(none);
        two.Should().NotBe(one);
        game.Digest().Should().Be(none, because: "the stock back at zero is the digest it was");
    }

    [TestMethod]
    public void ACodeLessGoodOnAFlagChangesTheDigest()
    {
        var game = Started(withAiToken: true);
        var before = game.Digest();

        game.LayGood(0, 2, TestCatalog.AiToken);

        game.Digest().Should().NotBe(before);
    }

    [TestMethod]
    public void ACodeLessGoodOnAFlagWritesAFlagSnapshotFieldNoOriginalGoodHasAndKeepsTheDirectionBits()
    {
        var catalog = TestCatalog.WithAiToken();
        var flags = new FlagTable { { 4, 5 } };
        flags[0].Places[2].Lay(TestCatalog.AiToken, null, null);
        flags[0].Places[3].Lay(TestCatalog.AiToken, null, 2);
        var state = new SnapshotExporter([], [], flags, catalog).Flag(0);

        var plain = state.Get("good2")!.Value;
        var directed = state.Get("good3")!.Value;

        plain.Should().Be(GoodWords.Of(catalog, TestCatalog.AiToken));
        plain.Should().BeGreaterThan(0xff, because: "no original good has that number");
        directed.Should().Be(plain | 3 << 5, because: "the direction plus one sits in bits 5 to 7 beside the word");
    }

    [TestMethod]
    public void EventTextNamesAnOriginalGoodByItsNumberAndACodeLessGoodByItsName()
    {
        var exporter = new SnapshotExporter([], [], [], TestCatalog.WithAiToken());

        exporter.GoodText(Good.Log).Should().Be("7");
        exporter.GoodText(new Good { Name = "shield" }).Should().Be("26");
        exporter.GoodText(Good.None).Should().Be("0");
        exporter.GoodText(TestCatalog.AiToken).Should().Be("ai-token");
    }

    [TestMethod]
    public void TwoCodeLessGoodsGetTwoWordsThatNoOriginalGoodHas()
    {
        var other = new GoodEntry
        {
            Name = "wine-skin",
            Counter = FillCounter.Low,
            HandoverCounter = FillCounter.Low,
            CountsAgainstResource1 = false,
            TransportRank = 101,
            PushOutResidue = 0,
        };
        var catalog = new ContentCatalog([.. TestCatalog.WithAiToken().Goods, other]);

        var words = new[]
        {
            TestCatalog.AiToken,
            new Good { Name = "wine-skin" },
        }.Select(good => GoodWords.Of(catalog, good)).ToArray();

        words[1].Should().NotBe(words[0]);
        words.All(word => word > 0xff && (word & 0xff) == 0).Should().BeTrue();
    }

    [TestMethod]
    public void ARuleThatMeetsAGoodTheCatalogLacksStopsWithAnErrorNamingIt()
    {
        var game = Started(withAiToken: false);
        game.LayGood(0, 0, TestCatalog.AiToken);

        var error = FluentActions
            .Invoking(() =>
            {
                // The flag's turn comes in the passes of the flag scan.
                for (var tick = 0; tick < 200; tick++)
                {
                    game.Tick();
                }
            })
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which;

        error.Message.Should().Contain("ai-token");
    }

    // Both names share the exporter word: the hash's low 31 bits, low byte cleared (found by search).
    [TestMethod]
    public void TwoGoodsWithNoCodeAndOneExporterWordAreRefusedNamingBoth()
    {
        var catalog = new ContentCatalog([CodelessEntry("g5258", 1), CodelessEntry("g7361", 2)]);

        var error = FluentActions
            .Invoking(() => ExporterWords.CheckCodeless("goods", catalog.Goods.Select(entry => entry.Name), "catalog"))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;

        error.Message.Should().Contain("g5258");
        error.Message.Should().Contain("g7361");
    }

    [TestMethod]
    public void CreatingAGameOverTwoCodeLessGoodsWithOneExporterWordIsRefusedNamingBothAndTheTablesParameter()
    {
        var layout = Layout.Read(LayoutText.Text(extra: CastleOnly), "t.jsonc").Layout!;
        var tables = MadeProgram.MadeTables(
            catalog: new ContentCatalog([CodelessEntry("g5258", 1), CodelessEntry("g7361", 2)])
        );

        var error = FluentActions
            .Invoking(() => GameFactory.Create(tables, layout.BuildMap()))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;

        error.Message.Should().Contain("g5258");
        error.Message.Should().Contain("g7361");
        error.ParamName.Should().Be("tables");
    }

    static GoodEntry CodelessEntry(string name, int rank) =>
        new()
        {
            Name = name,
            Counter = FillCounter.Low,
            HandoverCounter = FillCounter.Low,
            CountsAgainstResource1 = false,
            TransportRank = rank,
            PushOutResidue = 0,
        };
}
