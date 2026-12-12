using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;
using static OpenSettlers.Adapters.Testing.BuilderWorld;

namespace OpenSettlers.Tests;

// The builder (docs/rules/construction.md): every site asks for a builder, who walks out to it and builds in state 9, per material 8
// blows that each add a step to the progress word, in the order the type's order word gives; on the carry the building is finished and the
// builder goes home through state 0x4a. Made-up tables (every step takes 100 clock units, a blow of the forester or the woodcutter adds
// 0x1000, so sixteen build them); the program's own numbers are in ConstructionBuilderTests.
[TestClass]
public sealed class BuilderTests
{
    static string Words(IEnumerable<ushort> words) => string.Join(",", words.Select(word => word.ToString("x4")));

    // The distinct values of the site's progress word the ticks give, in order.
    static List<ushort> Progress(Game game, Building site, int ticks, System.Action? each = null)
    {
        var seen = new List<ushort> { site.Progress };
        for (var tick = 0; tick < ticks; tick++)
        {
            each?.Invoke();
            game.Tick();
            if (site.Progress != seen[^1])
            {
                seen.Add(site.Progress);
            }
        }

        return seen;
    }

    // With the turns of every pass, no settler the view draws stands still for more than a pass: the builder on his way out, at work,
    // and on his way home, and the carriers. The slice turns alone leave the figures standing for passes.
    [TestMethod]
    public void NoDrawnSettlerStallsWhenEveryPassGivesATurn()
    {
        var (on, _) = World(everyPassTurns: true);
        var (off, _) = World(everyPassTurns: false);

        var (longest, seen) = ConstructionWorld.LongestStall(on, 3000);

        ConstructionWorld
            .LongestStall(off, 3000)
            .Longest.Should()
            .BeGreaterThan(1, because: "the slice turns alone stall");
        longest.Should().BeLessThanOrEqualTo(1);
        (new[] { typeof(Walks), typeof(Builds) }).Should().BeSubsetOf(seen.ToList());
    }

    // The view draws a site by its progress word (SiteStages), so a blow is a change of the object layer the view must redraw.
    [TestMethod]
    public void TheObjectLayerWatchReportsEveryBlowOnASite()
    {
        var (game, site) = World();
        var watch = new OpenSettlers.MapView.ObjectLayerWatch();
        watch.Changed(game);
        var blows = 0;

        for (var tick = 0; tick < 3000 && site.Constructing; tick++)
        {
            var before = site.Progress;
            game.Tick();
            var changed = watch.Changed(game);
            if (site.Progress != before)
            {
                blows++;
                changed
                    .Should()
                    .BeTrue(
                        because: $"tick {game.TickCount}: the progress went from {before:x4} to {site.Progress:x4}"
                    );
            }
        }

        blows.Should().BeGreaterThan(1, because: "the builder made his blows");
    }

    [TestMethod]
    public void ASmallSiteWithItsPlanksIsBuiltInSixteenBlowsOfOneStepEach()
    {
        var (game, site) = World();

        var seen = Progress(game, site, 3000);

        // The progress word starts at 1 (a small site), each blow adds 0x1000, and the carry out of the word finishes the building.
        var expected = Enumerable.Range(0, 16).Select(blow => (ushort)(1 + 0x1000 * blow)).Append((ushort)0).ToList();
        Words(seen).Should().Be(Words(expected));
        site.Constructing.Should().BeFalse();
        site.Site.Should().BeNull();
    }

    [TestMethod]
    public void TheBuildingIsFinishedItsFlagAsksForNothingAndItsBuilderGoesHome()
    {
        var (game, site) = World();
        game.CastleStock.Add(ConstructionTables.ForesterTool);

        ConstructionWorld.Run(game, 3000);

        var flag = game.Flags[site.Flag];
        flag.RequestOf(RequestWord.First).Asks.Should().BeNull();
        flag.RequestOf(RequestWord.Second).Asks.Should().BeNull();
        site.Constructing.Should().BeFalse();
        var builder = ConstructionWorld.OfJob(game, new Builder()).Single();
        builder.Activity.Should().BeAssignableTo<WaitsInCastle>(because: "the builder entered the castle again");
    }

    [TestMethod]
    public void TheFinishingBlowTakesTheBuilderOutOfTheSiteAndHeLeavesIt()
    {
        var (game, site) = World();
        var builder = ConstructionWorld.OfJob(game, new Builder()).Single();
        var inside = false;
        for (var tick = 0; tick < 3000 && site.Constructing; tick++)
        {
            game.Tick();
            inside |= site.WorkerInside && site.Worker == game.Settlers.ToList().IndexOf(builder);
        }

        inside.Should().BeTrue(because: "while the builder works the site holds him as its worker");
        site.Constructing.Should().BeFalse();
        site.WorkerInside.Should().BeFalse(because: "the worker bit goes with the building's end");
        site.Worker.Should().Be(0, because: "so does the worker's slot");
        builder.Activity.Should().NotBeAssignableTo<Builds>(because: "he no longer builds");
        (builder.Activity is LeavesSite or WaitsOutStep { GoingTo: ToStorage })
            .Should()
            .BeTrue(
                because: "he waits at the door for the flag, or has taken the step onto it, on his way to the castle"
            );
    }

    // A forester's site that needs one plank and one stone, in the order plank first, then stone (the order word 0b10), with the plank
    // on site and the stone as the test sets it. The planks' fill byte (FillLow, byte 8) and the stones' (FillHigh, byte 9) each hold the
    // goods on site in the high nibble.
    static (Game Game, Building Site) StoneWorld(ushort order = 0b10, int plankOnSite = 1, int stoneOnSite = 0)
    {
        var needs = new byte[2 * TestCatalog.BuildingSlots];
        needs[2 * TestCatalog.CodeOf(BuildingType.Forester)] = 1;
        needs[(2 * TestCatalog.CodeOf(BuildingType.Forester)) + 1] = 1;
        var materialOrder = new ushort[TestCatalog.BuildingSlots];
        materialOrder[TestCatalog.CodeOf(BuildingType.Forester)] = order;
        var game = ConstructionWorld.Create(
            ConstructionTables.Tables(stepTime: 300, needs: needs, materialOrder: materialOrder),
            planks: 1
        );
        ConstructionWorld.Site(game, BuildingType.Forester, SiteX, SiteY);
        var site = game.Buildings[1];
        site.FillLow = plankOnSite << 4;
        site.FillHigh = stoneOnSite << 4;

        return (game, site);
    }

    [TestMethod]
    public void TheBuilderWaitsForTheStoneThatTheOrderNamesAfterThePlankAndTakesItFromTheStonesFillByte()
    {
        var (game, site) = StoneWorld();

        var seen = Progress(game, site, 1500);

        Words(seen).Should().Be(Words(Enumerable.Range(0, 9).Select(blow => (ushort)(1 + 0x1000 * blow))));
        site.FillLow.Should().Be(0, because: "the plank went out of the planks' fill byte");
        site.Site!.Planks.Should().Be(0);
        site.Site.Stones.Should().Be(1, because: "no stone was taken");

        site.FillHigh = 0x10;
        for (var tick = 0; tick < 1500 && site.Progress <= 0x8001; tick++)
        {
            game.Tick();
        }

        site.FillHigh.Should().Be(0, because: "the stone went out of the stones' fill byte");
        site.Site!.Stones.Should().Be(0);
        site.Site.Planks.Should().Be(0);
        site.Constructing.Should().BeTrue(because: "the eight blows of the stone are not yet made");
        ((int)site.Progress).Should().BeGreaterThan(0x8001);
    }

    [TestMethod]
    public void AStoneOnSiteDoesNotLetTheBuilderGoOnWhereTheOrderNamesAPlankNext()
    {
        var (game, site) = StoneWorld(plankOnSite: 0, stoneOnSite: 1);

        var seen = Progress(game, site, 1500);

        Words(seen).Should().Be(Words([1]), because: "he waits for the plank, with no blow");
        site.FillHigh.Should().Be(0x10, because: "the stone stays on site");
        site.Site!.Stones.Should().Be(1);
        site.Site.Planks.Should().Be(1);
    }

    [TestMethod]
    public void AStoneComesFirstWhereTheOrderWordHasItsLowBitSet()
    {
        var (game, site) = StoneWorld(order: 0b01, plankOnSite: 1, stoneOnSite: 0);

        var seen = Progress(game, site, 1500);

        Words(seen).Should().Be(Words([1]), because: "the plank on site is no use before the stone");

        site.FillHigh = 0x10;
        seen = Progress(game, site, 1500);

        seen[^1].Should().Be((ushort)0, because: "the stone, then the plank, build it");
        site.FillHigh.Should().Be(0);
        site.FillLow.Should().Be(0);
        site.Constructing.Should().BeFalse();
    }

    [TestMethod]
    public void TheFinishedBuildingAsksForItsWorkerAndHeWalksOutToIt()
    {
        var (game, site) = World();
        game.CastleStock.Add(ConstructionTables.ForesterTool);

        // The forester goes into his building and out again to his work, so the test watches for the moment he stands in the doorway.
        var inside = false;
        for (var tick = 0; tick < 6000 && !inside; tick++)
        {
            game.Tick();
            inside = ConstructionWorld.OfJob(game, Job.Of(8)).Any(worker => (worker.X, worker.Y) == (SiteX, SiteY));
        }

        (site.WorkerInside || site.WorkerOnTheWay).Should().BeTrue();
        inside.Should().BeTrue(because: "the worker stands in his building");
    }

    [TestMethod]
    public void ASiteWithItsMaterialsAndNoBuilderDoesNotProgress()
    {
        // No settler of the builder's job waits, no settler without a job waits, and the stock holds no tool: the castle holds
        // neither.
        var (game, site) = World(castleSettlers: ConstructionWorld.CastleJobsWithout(new Builder(), new Jobless()));
        var failed = false;

        Progress(game, site, 400, () => failed |= site.RequestFailed);

        ((int)site.Progress).Should().Be(1);
        failed.Should().BeTrue(because: "the request found no builder");
        site.Constructing.Should().BeTrue();
        ConstructionWorld
            .OfJob(game, new Builder())
            .Where(settler => settler.Activity is not WaitsInCastle)
            .Should()
            .BeEmpty();
    }

    [TestMethod]
    public void AJoblessSettlerWithAHammerFromTheStockBuildsWhereTheBuilderIsBusy()
    {
        var game = ConstructionWorld.Create(planks: 1);
        game.CastleStock.Add(ConstructionTables.BuilderTool);
        var tools = game.CastleStock.Count(ConstructionTables.BuilderTool);
        ConstructionWorld.Site(game, BuildingType.Forester, SiteX, SiteY);
        // The second site's flag at 17,3 joins the flag at 19,4 by a road east and south-east.
        ConstructionWorld.Site(game, BuildingType.Woodcutter, 16, 2);
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 17, 3, [0, 1]);
        game.Buildings.Should().HaveCount(3, because: "the castle and the two sites");

        ConstructionWorld.Run(game, 600);

        ConstructionWorld
            .OfJob(game, new Builder())
            .Length.Should()
            .Be(2, because: "the castle's builder and a made one");
        game.CastleStock.Count(ConstructionTables.BuilderTool).Should().Be(tools - 1);
        game.Buildings.Skip(1).All(building => building.WorkerInside || building.WorkerOnTheWay).Should().BeTrue();
    }

    [TestMethod]
    public void TheBuilderStopsWhereTheNextMaterialIsNotOnSiteAndGoesOnWhenItArrives()
    {
        var (game, site) = World(planksOnSite: 1);

        var seen = Progress(game, site, 1500);

        // One plank gives eight blows, a half of the word; the builder then waits for the second.
        Words(seen).Should().Be(Words(Enumerable.Range(0, 9).Select(blow => (ushort)(1 + 0x1000 * blow))));
        site.Constructing.Should().BeTrue();

        site.FillLow = 0x10;
        seen = Progress(game, site, 1500);

        seen[^1].Should().Be((ushort)0, because: "the second plank lets him finish");
        site.Constructing.Should().BeFalse();
    }
}
