using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests;

// The castle contents a layout's castle entry names (docs/rules/layouts.md): the goods it holds under "stock" and the settlers
// that wait in it under "settlers". The map is flat grass and the castle stands at 10,10, as in LayoutApplyTests. The made
// tables' woodcutter takes a fish as his tool (MadeProgram.MadeWorkers).
[TestClass]
public sealed class LayoutCastleContentsTests
{
    static string[] Problems(string castle) =>
        [.. Layout.Read(LayoutText.Text(extra: "\n\"castle\": " + castle), "t.jsonc").Problems];

    static Layout Read(string extra)
    {
        var read = Layout.Read(LayoutText.Text(extra: "\n" + extra), "t.jsonc");
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));

        return read.Layout!;
    }

    static Game NewGame(Layout layout, int stockLevel = 0)
    {
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[MapObject.Flag.Code] = 3;
        var tables = new RuleTables(
            classes,
            MadeProgram.MadeStartStock(),
            catalog: TestCatalog.StandIn(TestCatalog.Buildings(workers: MadeProgram.MadeWorkers()))
        );

        return GameFactory.Create(tables, layout.BuildMap(), stockLevel);
    }

    static Game Applied(string extra, int stockLevel = 0)
    {
        var layout = Read(extra);
        var game = NewGame(layout, stockLevel);
        layout.Apply(game).Should().BeNull();

        return game;
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(40)]
    public void ACastleThatNamesItsGoodsHoldsExactlyThoseWhateverItsStartStock(int level)
    {
        var game = Applied(
            """ "castle": {"x": 10, "y": 10, "stock": {"scythe": 1, "butcher-knife": 2, "grain": 3}} """,
            level
        );

        var expected = game.CastleStock.Catalog.Goods.Select(entry =>
            entry.Name switch
            {
                "scythe" => 1,
                "butcher-knife" => 2,
                "grain" => 3,
                _ => 0,
            }
        );
        game.CastleStock.Stock.ToArray().Should().Equal([.. expected]);
    }

    static string TwoCastles(string keys0, string keys1) =>
        "[{\"x\": 10, \"y\": 10" + keys0 + "}, {\"x\": 10, \"y\": 26, \"player\": 1" + keys1 + "}]";

    // The layout's game on the made tables, whose good of the code 5 counts 10 times the start stock row plus 4, with the level 20 and the rate
    // 20 for a castle that names none.
    static Game GameOfCastles(string castles)
    {
        var layout = Read("\"castle\": " + castles);
        var game = GameFactory.Create(
            MadeProgram.MadeTables(),
            layout.BuildMap(),
            stockLevel: 20,
            settlerSupply: true,
            settlerRate: 20,
            setup: layout.Setup
        );
        layout.Apply(game).Should().BeNull();

        return game;
    }

    [TestMethod]
    [DataRow(", \"stockLevel\": 0", ", \"stockLevel\": 40", 4, 44)]
    [DataRow(", \"stockLevel\": 40", "", 44, 24)]
    [DataRow("", ", \"stockLevel\": 0", 24, 4)]
    public void ACastleHoldsTheStartStockOfTheLevelItNamesAndElseOfTheGames(
        string keys0,
        string keys1,
        int count0,
        int count1
    )
    {
        var game = GameOfCastles(TwoCastles(keys0, keys1));

        new[] { game.Storages.Of(0), game.Storages.Of(1) }
            .Select(castle => castle.Count(TestCatalog.GoodOf(5)))
            .Should()
            .Equal(count0, count1);
    }

    // In 800 passes a player gains a settler every 375 passes at rate 0, every 250 at rate 20, and every 125 at rate 40.
    [TestMethod]
    [DataRow(", \"rate\": 0", ", \"rate\": 40", 2, 6)]
    [DataRow(", \"rate\": 40", "", 6, 3)]
    [DataRow("", ", \"rate\": 0", 3, 2)]
    public void ACastlesPlayerGainsSettlersAtTheRateItNamesAndElseAtTheGames(
        string keys0,
        string keys1,
        int gained0,
        int gained1
    )
    {
        var game = GameOfCastles(TwoCastles(keys0, keys1));
        int[] Counts() =>
            [.. Enumerable.Range(0, 2).Select(player => game.Settlers.Count(settler => settler.Player == player))];
        var before = Counts();

        for (var pass = 0; pass < 800; pass++)
        {
            game.Tick();
        }

        Counts().Zip(before, (after, start) => after - start).Should().Equal(gained0, gained1);
    }

    [TestMethod]
    public void ACastleThatNamesItsGoodsAndALevelHoldsTheGoodsAndItsComputerPlayerWeighsTheLevel()
    {
        var game = GameOfCastles(
            TwoCastles(
                "",
                ", \"stock\": {\"grain\": 3}, \"stockLevel\": 7, \"computer\": {\"character\": 3, \"intelligence\": 20}"
            )
        );

        game.Storages.Of(1).Stock.Sum().Should().Be(3);
        game.Storages.Of(1).Count(Good.Grain).Should().Be(3);
        game.Players.FieldsOf(1)!.StartStock.Should().Be(7);
    }

    [TestMethod]
    [DataRow("stockLevel", "-1")]
    [DataRow("stockLevel", "41")]
    [DataRow("stockLevel", "2.5")]
    [DataRow("stockLevel", "\"20\"")]
    [DataRow("rate", "-1")]
    [DataRow("rate", "41")]
    [DataRow("rate", "2.5")]
    [DataRow("rate", "\"20\"")]
    public void ALevelOrARateThatIsNoWholeNumberFrom0To40IsOneProblemThatNamesTheEntryAndTheKey(
        string key,
        string value
    )
    {
        Problems(TwoCastles("", $", \"{key}\": {value}"))
            .Should()
            .Equal([$"t.jsonc: castle[1]: {key} must be a whole number from 0 to 40"]);
    }

    [TestMethod]
    [DataRow("stockLevel")]
    [DataRow("rate")]
    public void AnEntryThatIsNoCastleTakesNoLevelAndNoRate(string key)
    {
        Layout
            .Read(LayoutText.Text(extra: $"\n\"flags\": [{{\"x\": 1, \"y\": 1, \"{key}\": 1}}]"), "t.jsonc")
            .Problems.Should()
            .Equal([$"t.jsonc: flags[0]: unknown key {key}, an entry is {{\"x\", \"y\"}}"]);
    }

    [TestMethod]
    public void AnEmptyStockLeavesTheCastleWithNoGoods()
    {
        var game = Applied(""" "castle": {"x": 10, "y": 10, "stock": {}} """, 40);

        game.CastleStock.Stock.ToArray().Should().Equal(new int[game.CastleStock.Catalog.Goods.Length]);
    }

    [TestMethod]
    public void AGoodTheCastleWasNotNamedCountsLaterDeliveries()
    {
        var game = Applied(""" "castle": {"x": 10, "y": 10, "stock": {"grain": 1}} """);

        game.CastleStock.Add(Good.Log);
        game.CastleStock.Add(Good.Log);

        game.CastleStock.Logs.Should().Be(2);
        game.CastleStock.Take(Good.Grain).Should().BeTrue();
        game.CastleStock.Count(Good.Grain).Should().Be(0);
    }

    [TestMethod]
    public void ACastleThatNamesItsGoodsKeepsTheTwentyFirstSettlers()
    {
        var named = Applied(""" "castle": {"x": 10, "y": 10, "stock": {}} """);
        var plain = Applied(""" "castle": {"x": 10, "y": 10} """);

        named
            .Settlers.Select(settler => settler.Job)
            .ToArray()
            .Should()
            .Equal([.. plain.Settlers.Select(settler => settler.Job)]);
        named.Settlers.Count.Should().Be(20);
    }

    [TestMethod]
    public void ALayoutWithNoStockAndACastlePlacedByAClickGiveTheSameGame()
    {
        var layout = Read(""" "castle": {"x": 10, "y": 10} """);
        var byLayout = NewGame(layout, 40);
        layout.Apply(byLayout).Should().BeNull();
        var byClick = NewGame(layout, 40);
        byClick.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 10,
                Y = 10,
            }
        );

        // The click's command applies at the start of tick 0; the layout applied it before that tick.
        for (var tick = 0; tick < 50; tick++)
        {
            byLayout.Tick();
            byClick.Tick();
            byLayout.Digest().Should().Be(byClick.Digest(), because: $"tick {tick}");
        }

        byLayout.CastleStock.Stock.ToArray().Should().Equal([.. byClick.CastleStock.Stock]);
    }

    [TestMethod]
    public void AStockKeyOnAFlagEntryIsAnUnknownKey()
    {
        Layout
            .Read(LayoutText.Text(extra: "\n\"flags\": [{\"x\": 1, \"y\": 1, \"stock\": {}}]"), "t.jsonc")
            .Problems.ToArray()
            .Should()
            .Equal(["t.jsonc: flags[0]: unknown key stock, an entry is {\"x\", \"y\"}"]);
    }

    [TestMethod]
    [DataRow("{\"grain\": 1, \"grain\": 2}", "castle: stock: grain is given twice")]
    [DataRow("[\"grain\"]", "castle: stock must be an object of good names and counts, such as {\"grain\": 1}")]
    [DataRow("3", "castle: stock must be an object of good names and counts, such as {\"grain\": 1}")]
    [DataRow("{\"grain\": -1}", "castle: stock: grain: the count must be a whole number from 0 to 50000")]
    [DataRow("{\"grain\": 50001}", "castle: stock: grain: the count must be a whole number from 0 to 50000")]
    [DataRow("{\"grain\": 1.5}", "castle: stock: grain: the count must be a whole number from 0 to 50000")]
    [DataRow("{\"grain\": \"1\"}", "castle: stock: grain: the count must be a whole number from 0 to 50000")]
    [DataRow("{\"grain\": true}", "castle: stock: grain: the count must be a whole number from 0 to 50000")]
    [DataRow("{\"grain\": 1e10}", "castle: stock: grain: the count must be a whole number from 0 to 50000")]
    public void ABadStockIsOneProblem(string stock, string problem)
    {
        Problems("{\"x\": 10, \"y\": 10, \"stock\": " + stock + "}").Should().Equal(["t.jsonc: " + problem]);
    }

    [TestMethod]
    [DataRow("bread-roll")]
    [DataRow("tree")]
    [DataRow("farmer")]
    [DataRow("")]
    public void AGoodTheContentSetLacksIsRefusedWhenTheLayoutIsBuiltWithTheNamesItKnows(string name)
    {
        var layout = Read("\"castle\": {\"x\": 10, \"y\": 10, \"stock\": {\"grain\": 1, \"" + name + "\": 1}}");
        var game = NewGame(layout);

        layout
            .Apply(game)
            .Should()
            .Be(
                $"t.jsonc: castle: stock: the good {name} is no stable name of a good of this content set, use "
                    + string.Join(", ", game.Tables.Catalog.Goods.Select(entry => entry.Name))
            );
    }

    [TestMethod]
    public void CountsOfZeroAndFiftyThousandAreRead()
    {
        var game = Applied(""" "castle": {"x": 10, "y": 10, "stock": {"log": 0, "plank": 50000}} """);

        game.CastleStock.Logs.Should().Be(0);
        game.CastleStock.Planks.Should().Be(50000);
    }

    static Job[] Jobs(Game game) => [.. game.Settlers.Select(settler => settler.Job)];

    [TestMethod]
    public void ACastleThatNamesItsSettlersHoldsItsCastleSettlerAndThoseInFileOrder()
    {
        var game = Applied(
            """ "castle": {"x": 10, "y": 10, "settlers": {"woodcutter": 1, "jobless": 2, "carrier": 1}} """
        );

        Jobs(game).Should().Equal([new CastleSettler(), new Woodcutter(), new Jobless(), new Jobless(), new Carrier()]);
        game.Settlers[0].Activity.Should().BeAssignableTo<BuildsCastle>();
        game.Settlers.Skip(1).All(settler => settler.Activity is WaitsInCastle).Should().BeTrue();
    }

    [TestMethod]
    public void ACastleThatNamesAKnightOfALevelHoldsAKnightOfThatLevelWaiting()
    {
        var game = Applied(""" "castle": {"x": 10, "y": 10, "settlers": {"knight-level-2": 1}} """);

        Jobs(game).Should().Equal([new CastleSettler(), new Knight(2)]);
        game.Settlers[1].Activity.Should().BeAssignableTo<WaitsInCastle>();
    }

    [TestMethod]
    public void AnEmptySettlersLeavesTheCastleSettlerAloneAndTheCastleIsStillBuilt()
    {
        var game = Applied(""" "castle": {"x": 10, "y": 10, "settlers": {}} """);

        Jobs(game).Should().Equal([new CastleSettler()]);
        for (var tick = 0; tick < 20000 && game.Buildings[0].Constructing; tick++)
        {
            game.Tick();
        }

        game.Buildings[0].Constructing.Should().BeFalse(because: "the castle settler builds the castle");
    }

    [TestMethod]
    public void ACastleThatNamesItsSettlersButNotItsGoodsKeepsTheStartStock()
    {
        var named = Applied(""" "castle": {"x": 10, "y": 10, "settlers": {"jobless": 1}} """, 25);
        var plain = Applied(""" "castle": {"x": 10, "y": 10} """, 25);

        named.CastleStock.Stock.ToArray().Should().Equal([.. plain.CastleStock.Stock]);
    }

    const string Woodcutter = """ "buildings": [{"type": "woodcutter-hut", "x": 13, "y": 10}] """;

    [TestMethod]
    public void ABuildingTakesANamedSettlerOfItsJobBeforeOneWithoutAJob()
    {
        var game = Applied(
            """ "castle": {"x": 10, "y": 10, "settlers": {"jobless": 1, "woodcutter": 1}, "stock": {"fish": 1}}, """
                + Woodcutter
        );

        game.CastleStock.Count(Good.Fish).Should().Be(1, because: "no tool was taken");
        game.Settlers[1]
            .Activity.Should()
            .BeAssignableTo<WaitsInCastle>(because: "the settler without a job still waits");
        game.Settlers[2].Activity.Should().NotBeAssignableTo<WaitsInCastle>(because: "the woodcutter went to his hut");
    }

    [TestMethod]
    public void ABuildingWithNoNamedSettlerOfItsJobMakesOneWithoutAJobWithTheTool()
    {
        var game = Applied(
            """ "castle": {"x": 10, "y": 10, "settlers": {"jobless": 1}, "stock": {"fish": 1}}, """ + Woodcutter
        );

        game.CastleStock.Count(Good.Fish).Should().Be(0, because: "the castle gave up the tool");
        game.Settlers[1].Job.Should().Be(new Woodcutter());
        game.Settlers[1].Activity.Should().NotBeAssignableTo<WaitsInCastle>();
    }

    [TestMethod]
    [DataRow(""" "settlers": {}, "stock": {"fish": 1} """)]
    [DataRow(""" "settlers": {"jobless": 1}, "stock": {} """)]
    [DataRow(""" "settlers": {"carrier": 1}, "stock": {"fish": 1} """)]
    public void AFinishedBuildingWhoseWorkerTheCastleCannotGiveFailsTheLoad(string contents)
    {
        var layout = Read(""" "castle": {"x": 10, "y": 10, """ + contents + "}, " + Woodcutter);

        layout
            .Apply(NewGame(layout))
            .Should()
            .Be("t.jsonc: buildings[0]: the castle holds no woodcutter for the building");
    }

    const string RoadWithItsCarrier = """
         "flags": [{"x": 14, "y": 11}],
         "roads": [{"x": 11, "y": 11, "directions": [0, 0, 0]}],
         "settlers": [{"job": "carrier", "state": "waiting-on-road", "x": 11, "y": 11, "direction": 0}]
        """;

    [TestMethod]
    public void ARoadTakesANamedCarrierBeforeOneWithoutAJob()
    {
        var game = Applied(
            """ "castle": {"x": 10, "y": 10, "settlers": {"jobless": 1, "carrier": 1}}, """ + RoadWithItsCarrier
        );

        game.Settlers[1]
            .Activity.Should()
            .BeAssignableTo<WaitsInCastle>(because: "the settler without a job still waits");
        game.Settlers[2].Activity.Should().NotBeAssignableTo<WaitsInCastle>(because: "the carrier is on the road");
    }

    [TestMethod]
    public void ARoadWithNoNamedCarrierTakesOneWithoutAJob()
    {
        var game = Applied(""" "castle": {"x": 10, "y": 10, "settlers": {"jobless": 1}}, """ + RoadWithItsCarrier);

        game.Settlers[1].Job.Should().Be(new Carrier());
        game.Settlers[1].Activity.Should().NotBeAssignableTo<WaitsInCastle>();
    }

    [TestMethod]
    public void ASettlersKeyOnAFlagEntryIsAnUnknownKey()
    {
        Layout
            .Read(LayoutText.Text(extra: "\n\"flags\": [{\"x\": 1, \"y\": 1, \"settlers\": {}}]"), "t.jsonc")
            .Problems.ToArray()
            .Should()
            .Equal(["t.jsonc: flags[0]: unknown key settlers, an entry is {\"x\", \"y\"}"]);
    }

    const string NoJob =
        " is no job's name: a castle names baker, boat-builder, boatman, builder, butcher, carrier, converter-worker, digger, farmer, fisher, forester, "
        + "geologist, "
        + "jobless, knight-level-0, knight-level-1, knight-level-2, knight-level-3, knight-level-4, miller, miner, pig-farmer, "
        + "sawmiller, smelter-worker, stonecutter, toolmaker, weaponsmith, or woodcutter";
    const string BadCount = ": the count must be a whole number from 0";

    [TestMethod]
    [DataRow("{\"lumberjack\": 1}", "castle: settlers: lumberjack" + NoJob)]
    [DataRow("{\"mill\": 1}", "castle: settlers: mill" + NoJob)]
    [DataRow("{\"knight\": 1}", "castle: settlers: knight" + NoJob)]
    [DataRow("{\"grain\": 1}", "castle: settlers: grain" + NoJob)]
    [DataRow(
        "{\"castle-settler\": 1}",
        "castle: settlers: castle-settler is the castle's own settler, whom the castle always holds and no layout names"
    )]
    [DataRow("{\"jobless\": 1, \"jobless\": 2}", "castle: settlers: jobless is given twice")]
    [DataRow("[\"jobless\"]", "castle: settlers must be an object of job names and counts, such as {\"jobless\": 1}")]
    [DataRow("3", "castle: settlers must be an object of job names and counts, such as {\"jobless\": 1}")]
    [DataRow("{\"jobless\": -1}", "castle: settlers: jobless" + BadCount)]
    [DataRow("{\"jobless\": 1.5}", "castle: settlers: jobless" + BadCount)]
    [DataRow("{\"jobless\": \"1\"}", "castle: settlers: jobless" + BadCount)]
    public void BadSettlersAreOneProblem(string settlers, string problem)
    {
        Problems("{\"x\": 10, \"y\": 10, \"settlers\": " + settlers + "}").Should().Equal(["t.jsonc: " + problem]);
    }

    [TestMethod]
    public void SettlersBeyondTheSettlerTableAreOneProblem()
    {
        // The map of size 1 holds a table of 2000 settlers, the game one less (SettlerTable.IsFull); the castle settler is one.
        var most = SettlerTable.SizeOf(Layout.Read(LayoutText.Text()).Layout!.Size) - 2;

        Problems("{\"x\": 10, \"y\": 10, \"settlers\": {\"jobless\": " + (most - 1) + ", \"carrier\": 1}}")
            .Should()
            .BeEmpty();
        Problems("{\"x\": 10, \"y\": 10, \"settlers\": {\"jobless\": " + most + ", \"carrier\": 1}}")
            .Should()
            .Equal([
                $"t.jsonc: castle: settlers: {most + 1} settlers and the castle settler are more than the {most + 1} the settler table holds",
            ]);
    }

    [TestMethod]
    public void ALayoutWithNoSizeFailsTheLoadWhateverCountItsCastleNames()
    {
        // The size is the only problem: the castle entry adds no line of its own and the count makes no settlers.
        var text = LayoutText
            .Text(extra: "\n\"castle\": {\"x\": 10, \"y\": 10, \"settlers\": {\"jobless\": 2147483647}}")
            .Replace("\"size\": 1,", "");

        Layout.Read(text, "t.jsonc").Problems.ToArray().Should().Equal(["t.jsonc: size: missing"]);
    }
}
