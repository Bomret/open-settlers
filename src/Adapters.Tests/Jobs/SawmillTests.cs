using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using static OpenSettlers.Adapters.Testing.SawmillWorld;

namespace OpenSettlers.Tests.Jobs;

// The sawmill's rules on made-up tables (no install), in the world of DiggerTests: a finished sawmill at 14,8 with its flag at 15,9 (slot 4), which
// a road joins to the castle's flag at 16,6 (slot 0), and the flags 18,6 (slot 1), 19,4, and 17,3 with their roads. The sawmiller is the castle's settler
// of the job 6. The values the original gives are in SawmillerTests.
[TestClass]
public sealed class SawmillTests
{
    static Request LogRequest(Game game) => game.Flags[SawmillFlag].RequestOf(ConstructionTables.LogClass.Word);

    // The handler 0x42da0b tests the word at [edi] for bit 6 after its request for a worker, as the mill's does (docs/rules/sawmilling.md): a
    // request that found no worker leaves the bit set, so the rank of the flag's request for logs is kept with no worker inside.
    [TestMethod]
    public void WhereTheRequestForAWorkerFoundNoneTheHandlerStillKeepsTheRankOfTheRequestForLogs()
    {
        var game = ConstructionWorld.Create(ConstructionTables.Tables(), false);
        ConstructionWorld.Do(game, CommandKind.PlaceFlag, 15, 9);
        Huts.PlaceAndTick(game, SawmillX, SawmillY, BuildingType.Sawmill)
            .Should()
            .BeTrue(because: "the sawmill stands");
        var sawmill = game.Buildings.Single(building => building.Type == BuildingType.Sawmill);

        ConstructionWorld.Run(game, 1500);

        (sawmill.WorkerInside || sawmill.WorkerOnTheWay)
            .Should()
            .BeFalse(because: "no road reaches the sawmill: no worker comes");
        ((int)game.Flags[sawmill.Flag].RequestOf(ConstructionTables.LogClass.Word).Rank)
            .Should()
            .Be(
                0xff,
                because: "the failed request leaves bit 6 set: the sawmill holds no log, the rank is the full one"
            );
    }

    [TestMethod]
    public void TheSawmillerWalksInAsksForLogsAndWaitsWhereNoLogIsOnSite()
    {
        var (game, sawmill) = SawmillWorld.World();

        var sawmiller = SawmillerInside(game);

        sawmiller.Activity.Should().BeAssignableTo<Saws>();
        ((Saws)sawmiller.Activity).Sawing.Should().BeFalse(because: "no log is on site: he waits");
        sawmill.WorkerInside.Should().BeTrue();
        LogRequest(game).Asks.Should().Be(ConstructionTables.LogClass, because: "the flag asks for logs");
        ((int)LogRequest(game).Rank)
            .Should()
            .Be(0xff, because: "the first request has the full rank: the sawmill holds no log");
        game.Flags[SawmillFlag].RequestOf(RequestWord.First).Asks.Should().BeNull(because: "and for no plank");
    }

    [TestMethod]
    public void ALogAtTheCastleGoesToTheSawmillAndIsSawnIntoOnePlankThatReachesTheCastle()
    {
        var (game, _) = SawmillWorld.World();
        SawmillerInside(game);
        var logs = game.CastleStock.Logs;
        var planks = game.CastleStock.Planks;
        game.LayGood(CastleFlag, 0, Good.Log);

        ConstructionWorld.Run(game, 12000);

        game.CastleStock.Logs.Should().Be(logs, because: "the log went to the sawmill, not to the castle's stock");
        game.CastleStock.Planks.Should().Be(planks + 1, because: "one log made one plank");
    }

    [TestMethod]
    public void WhereTheSawmillHoldsEightLogsTheNextLogGoesToTheCastle()
    {
        var (game, sawmill) = SawmillWorld.World();
        SawmillerInside(game);
        for (var place = 0; place < 8; place++)
        {
            game.LayGood(1, place, Good.Log);
        }

        ConstructionWorld.Run(game, 80);

        ((sawmill.FillHigh >> 4) + (sawmill.FillHigh & 0xf))
            .Should()
            .Be(8, because: "all eight are served to the sawmill");
        ((int)LogRequest(game).Rank)
            .Should()
            .Be(0, because: "eight logs on the way fill the store: the request ranks 0");
        var logs = game.CastleStock.Logs;
        game.LayGood(SawmillFlag, 5, Good.Log);

        ConstructionWorld.Run(game, 8000);

        game.CastleStock.Logs.Should().Be(logs + 1, because: "the log that no request takes goes to the castle");
    }

    [TestMethod]
    public void APlankFromTheSawmillGoesToASiteThatAsksForPlanksInsteadOfTheCastle()
    {
        // The castle holds a plank: a castle with none starts the plank emergency, which gives the forester's site no plank rank.
        var (game, _) = SawmillWorld.World(planks: 1);
        SawmillerInside(game);
        ConstructionWorld.Site(game, BuildingType.Forester, 17, 5);
        var site = game.Buildings.Single(building => building.Type == BuildingType.Forester);
        var planks = game.CastleStock.Planks;
        game.LayGood(CastleFlag, 0, Good.Log);

        ConstructionWorld.Run(game, 12000);

        site.Constructing.Should().BeTrue(because: "one plank does not finish the site");
        var held = (site.FillLow >> 4) + (site.FillLow & 0xf) + (ConstructionTables.ForesterPlanks - site.Site!.Planks);
        held.Should().Be(1, because: "the site got the one plank the log made");
        game.CastleStock.Planks.Should().Be(planks, because: "the castle got none");
    }

    // Lays a stone on every empty place of the sawmill's flag and returns how many it laid.
    static int FillFlag(Game game)
    {
        var laid = 0;
        for (var place = 0; place < game.Flags[SawmillFlag].Places.Count; place++)
        {
            if (game.Flags[SawmillFlag].Places[place].IsEmpty)
            {
                game.LayGood(SawmillFlag, place, Good.Stone);
                laid++;
            }
        }

        return laid;
    }

    [TestMethod]
    public void WhereTheFlagIsFullThePlankWaitsInTheDoorAndIsLaidOnceAPlaceFreesWithoutLosingAGood()
    {
        var (game, _) = SawmillWorld.World();
        var sawmiller = SawmillerInside(game);
        var stones = game.CastleStock.Count(Good.Stone);
        var planks = game.CastleStock.Planks;
        game.LayGood(CastleFlag, 0, Good.Log);
        var laid = 0;
        var tick = 0;
        while (sawmiller.Activity is not StepsOutWithGood && tick++ < 12000)
        {
            laid += FillFlag(game);
            game.Tick();
        }

        sawmiller.Activity.Should().BeAssignableTo<StepsOutWithGood>(because: "the plank is out of the saw");
        sawmiller.Frame.Should().Be(WaitFrame, because: "the flag has no free place: he waits in the door");
        game.Flags[SawmillFlag]
            .Places.All(place => place.Good == Good.Stone)
            .Should()
            .BeTrue(because: "no plank lies on the full flag");

        // He leaves the door only through a free place; a plank put on the place 7 over a good would lose that good.
        for (var i = 0; i < 12000 && sawmiller.Activity is StepsOutWithGood; i++)
        {
            game.Tick();
        }

        sawmiller.Activity.Should().NotBeAssignableTo<StepsOutWithGood>(because: "a place freed and he stepped out");
        ConstructionWorld.Run(game, 3000);
        (game.CastleStock.Count(Good.Stone) - stones)
            .Should()
            .Be(laid, because: "every good laid on the flag reached the castle");
        game.CastleStock.Planks.Should().Be(planks + 1, because: "and so did the plank");
    }

    const int WaitFrame = 0x52;

    [TestMethod]
    public void WhereTheFlagFillsDuringTheStepOutThePlankIsLaidOnThePlaceSeven()
    {
        var (game, _) = SawmillWorld.World();
        var sawmiller = SawmillerInside(game);
        game.LayGood(CastleFlag, 0, Good.Log);
        for (var tick = 0; tick < 12000 && sawmiller.Activity is not WaitsOutStep; tick++)
        {
            game.Tick();
        }

        sawmiller
            .Activity.Should()
            .BeAssignableTo<WaitsOutStep>(because: "he stepped out onto the flag with the plank");
        for (var tick = 0; tick < 100 && sawmiller.Activity is WaitsOutStep or PutsDownGood; tick++)
        {
            FillFlag(game);
            game.Tick();
        }

        sawmiller.Activity.Should().NotBeAssignableTo<PutsDownGood>(because: "the plank is down");
        game.Flags[SawmillFlag]
            .Places[7]
            .Good.Should()
            .Be(Good.Plank, because: "no place was free: the plank lies on the last place");
    }

    [TestMethod]
    public void PlanksSawnFromTwoLogsBuildAForesterSiteWhileTheCastleKeepsItsPlanks()
    {
        // A castle with no plank is in the plank emergency, in which a forester's site asks for none (docs/rules/emergency-program.md), so
        // the castle holds planks that it does not hand out (no hand-out): the sawmill's planks are the only ones the site can get.
        var (game, _) = SawmillWorld.World(planks: 3);
        var planks = game.CastleStock.Planks;

        SawmillerInside(game);
        ConstructionWorld.Site(game, BuildingType.Forester, 17, 5);
        var site = game.Buildings.Single(building => building.Type == BuildingType.Forester);
        game.CastleStock.Add(ConstructionTables.BuilderTool);
        game.LayGood(CastleFlag, 0, Good.Log);
        game.LayGood(CastleFlag, 1, Good.Log);

        for (var tick = 0; tick < 60000 && site.Constructing; tick++)
        {
            game.Tick();
        }

        site.Constructing.Should().BeFalse(because: "the forester's site is built from the planks the sawmill made");
        game.CastleStock.Planks.Should().Be(planks, because: "none came from, or went to, the castle's stock");
    }
}
