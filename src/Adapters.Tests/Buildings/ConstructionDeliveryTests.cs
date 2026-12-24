using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Buildings;

// A whole game on made-up tables with the castle's hand-out on: a castle at 10,10 (its flag at 11,11), a flag at 14,11 three steps east
// with a carrier on the road between them, and a site whose door is at 13,10 and whose flag is that flag. The rules of the parts are in
// SitePassTests, RequestSearchTests, and StorageDistributionTests; these tests follow a site from its request to its goods.
[TestClass]
public sealed class ConstructionDeliveryTests
{
    const string Layout = """
        "castle": {"x": 10, "y": 10},
        "flags": [{"x": 14, "y": 11}],
        "roads": [{"x": 11, "y": 11, "directions": [0, 0, 0]}],
        """;

    const string Carrier = """{"job": "carrier", "state": "waiting-on-road", "x": 11, "y": 11, "direction": 0}""";

    static Game Started(bool carrier = true, byte[]? needs = null)
    {
        var read = OpenSettlers.Adapters.Simulation.Layout.Read(
            LayoutText.Text(extra: "\n" + Layout + (carrier ? $"\"settlers\": [{Carrier}]," : "")),
            "test.jsonc"
        );
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        var game = GameFactory.Create(
            ConstructionTables.Tables(needs: needs),
            read.Layout!.BuildMap(),
            handsOutGoods: true
        );
        read.Layout.Apply(game).Should().BeNull();

        return game;
    }

    static void Run(Game game, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            game.Tick();
        }
    }

    static void Place(Game game, BuildingType type)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceBuilding,
                X = 13,
                Y = 10,
                Building = type,
            }
        );
        game.Tick();
    }

    static void Drain(Game game, Good good)
    {
        while (game.CastleStock.Take(good)) { }
    }

    static int GoodsOnFlags(Game game) =>
        Enumerable.Range(0, game.Flags.Count).Sum(flag => game.Flags[flag].Places.Count(place => !place.IsEmpty));

    [TestMethod]
    public void AForesterSiteTakesItsTwoPlanksAndNoStoneAndTheCastleLosesJustThose()
    {
        var game = Started();
        for (var plank = 0; plank < 5; plank++)
        {
            game.CastleStock.Add(Good.Plank);
            game.CastleStock.Add(Good.Stone);
        }

        var planks = game.CastleStock.Planks;
        var stones = game.CastleStock.Stones;
        Place(game, BuildingType.Forester);

        Run(game, 3000);

        var site = game.Buildings.Single(building => building.Type == BuildingType.Forester);
        // The builder takes the planks from the site's fill as they arrive, so none is on the way and none is left over.
        (site.FillLow & 0x0f)
            .Should()
            .Be(0, because: "none on the way");
        site.FillHigh.Should().Be(0x00, because: "no stone");
        game.CastleStock.Planks.Should().Be(planks - 2);
        game.CastleStock.Stones.Should().Be(stones);
        ((int)game.Flags[site.Flag].RequestOf(RequestWord.First).Rank)
            .Should()
            .Be(0, because: "a site that holds what it needs asks for no more");
        GoodsOnFlags(game).Should().Be(0, because: "nothing is left on the flags");
    }

    [TestMethod]
    public void ASiteTakenDownBeforeItIsServedGetsNoGoodAndTheStockStays()
    {
        // The made-up woodcutter needs two planks, as the made-up forester does.
        var needs = ConstructionTables.Needs();
        needs[2 * TestCatalog.CodeOf(BuildingType.Woodcutter)] = ConstructionTables.ForesterPlanks;
        var game = Started(needs: needs);
        Drain(game, Good.Plank);
        Place(game, BuildingType.Woodcutter);
        // Stops at the pass that ranks the request, before the hand-out of the cycle's last phase takes a plank for it.
        for (var tick = 0; tick < 80 && game.Flags[1].RequestOf(RequestWord.First).Rank <= 0xf; tick++)
        {
            game.Tick();
        }

        // The player's first woodcutter keeps its plank rank in the plank emergency (0x42d66d, docs/rules/emergency-program.md), so the
        // site asks at a rank the hand-out serves.
        (game.Flags[1].RequestOf(RequestWord.First).Rank > 0xf)
            .Should()
            .BeTrue(because: "the site asks for planks at a rank the hand-out serves");

        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.RemoveBuilding,
                X = 13,
                Y = 10,
            }
        );
        game.Tick();
        game.CastleStock.Add(Good.Plank);
        Run(game, 400);

        game.CastleStock.Planks.Should()
            .Be(
                1 + 7,
                because: "the plank that entered the stock and the 7 the castle's placement set aside, which the player check paid back in the "
                    + "plank emergency (docs/rules/emergency-program.md), stay: none is handed to a flag with no building"
            );
        GoodsOnFlags(game).Should().Be(0);
    }

    // A site whose flag no road joins to the castle: the request search and the hand-out travel only over roads, and the request for
    // its builder finds no way to the castle (CastleRoster.RequestWorker sets the request-failed bit), so the site gets no good and no
    // builder while the stock stays and the game runs on. ConstructionWorld's flag 17,3 is joined to no road; the site's door is 16,2.
    [TestMethod]
    public void ASiteWhoseFlagNoRoadReachesGetsNoGoodAndNoBuilderAndTheGameRunsOn()
    {
        var game = ConstructionWorld.Create(handsOutGoods: true);
        for (var good = 0; good < 5; good++)
        {
            game.CastleStock.Add(Good.Plank);
            game.CastleStock.Add(Good.Stone);
        }

        var planks = game.CastleStock.Planks;
        var stones = game.CastleStock.Stones;
        ConstructionWorld.Site(game, BuildingType.Woodcutter, 16, 2);
        var site = game.Buildings.Single(building => building.Type == BuildingType.Woodcutter);
        var failed = false;
        var builderSent = false;
        var start = game.TickCount;

        for (var tick = 0; tick < 3000; tick++)
        {
            game.Tick();
            failed |= site.RequestFailed;
            builderSent |= site.WorkerOnTheWay || site.WorkerInside;
        }

        failed.Should().BeTrue(because: "the request for the builder fails");
        builderSent.Should().BeFalse(because: "no builder sets out");
        (((int, int))((game.CastleStock.Planks, game.CastleStock.Stones)))
            .Should()
            .Be((planks, stones), because: "the stock stays");
        GoodsOnFlags(game).Should().Be(0, because: "no good is handed out");
        game.TickCount.Should().Be(start + 3000);
    }
}
