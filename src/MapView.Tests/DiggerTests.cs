using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The digger (docs/rules/digging.md): a large site on uneven ground asks for a digger, who walks out to it and works in state 8: sixteen
// passes over the node and its six neighbours, each pass lowering or raising by one the nodes that stand at the height the pass names, until
// every node of reach stands at the site's height; then the site starts, and its builder follows. Made-up tables (every step takes 100
// clock units); the program's own run is in ConstructionDiggerTests.
[TestClass]
public sealed class DiggerTests
{
    // A sawmill's site at 14,8 (a node the made-up tables judge as a site for a large building) with its flag at 15,9, which a road joins
    // to the castle's flag.
    const int SiteX = 14;
    const int SiteY = 8;

    static ref Node Neighbour(Game game, int direction) =>
        ref game.Map.At(SiteX + Direction.Steps[direction].Dx, SiteY + Direction.Steps[direction].Dy);

    // The heights of the node and its six neighbours (east, south-east, south, west, north-west, north).
    static int[] Heights(Game game) =>
        [
            game.Map.At(SiteX, SiteY).Height,
            .. Enumerable.Range(0, Direction.Count).Select(direction => Neighbour(game, direction).Height),
        ];

    // A game with a large site (a sawmill) whose ground holds the target height plus the offsets given for the node and its neighbours (east,
    // south-east, south, west, north-west, north), and a shovel in the stock.
    static (Game Game, Building Site, int Target) World(int node, params int[] around) => World(false, node, around);

    static (Game Game, Building Site, int Target) World(bool everyPassTurns, int node, params int[] around) =>
        World(everyPassTurns, null, node, around);

    // With castleSettlers the castle holds those settlers after its first (ConstructionWorld.CastleJobsWithout).
    static (Game Game, Building Site, int Target) World(
        bool everyPassTurns,
        IReadOnlyList<Job>? castleSettlers,
        int node,
        params int[] around
    )
    {
        var game = ConstructionWorld.Create(
            ConstructionTables.Tables(stepTime: 100),
            everyPassTurns: everyPassTurns,
            castleSettlers: castleSettlers
        );
        game.CastleStock.Add(ConstructionTables.DiggerTool);
        ConstructionWorld.Do(game, CommandKind.PlaceFlag, 15, 9);
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]);
        ConstructionWorld.Site(game, BuildingType.Sawmill, SiteX, SiteY);
        var site = game.Buildings[1];
        site.Constructing.Should().BeTrue(because: "the sawmill's site stands");
        var target = site.Site!.TargetHeight;
        game.Map.At(SiteX, SiteY).Height = target + node;
        for (var direction = 0; direction < Direction.Count; direction++)
        {
            Neighbour(game, direction).Height = target + around[direction];
        }

        return (game, site, target);
    }

    static int[] Levelled(int target) => [.. Enumerable.Repeat(target, 7)];

    [TestMethod]
    public void TheDiggerLevelsTheNodeAndItsSixNeighboursToTheSitesHeightAndTheSiteStarts()
    {
        var (game, site, target) = World(-2, 2, 0, -1, 0, 1, 0);

        ConstructionWorld.Run(game, 6000);

        Heights(game).Should().Equal(Levelled(target));
        ((int)site.Progress).Should().BeGreaterThanOrEqualTo(1, because: "the levelled site starts");
    }

    // With the turns of every pass, the digger at work stands still for no more than a pass; the slice turns alone leave him standing.
    [TestMethod]
    public void TheDiggerDoesNotStallWhenEveryPassGivesATurn()
    {
        var (on, _, _) = World(true, -2, 2, 0, -1, 0, 1, 0);
        var (off, _, _) = World(false, -2, 2, 0, -1, 0, 1, 0);

        var (longest, seen) = ConstructionWorld.LongestStall(on, 3000);

        ConstructionWorld
            .LongestStall(off, 3000)
            .Longest.Should()
            .BeGreaterThan(1, because: "the slice turns alone stall");
        longest.Should().BeLessThanOrEqualTo(1);
        seen.Should().Contain(typeof(Digs));
    }

    // The view draws the ground by the nodes' heights, so a height the digger changes is a change the view must redraw.
    [TestMethod]
    public void TheObjectLayerWatchReportsEveryHeightTheDiggerChanges()
    {
        var (game, _, target) = World(-2, 2, 0, -1, 0, 1, 0);
        var watch = new OpenSettlers.MapView.ObjectLayerWatch();
        watch.Changed(game);
        var changes = 0;

        for (var tick = 0; tick < 6000 && !Heights(game).SequenceEqual(Levelled(target)); tick++)
        {
            var before = Heights(game);
            game.Tick();
            var changed = watch.Changed(game);
            if (!Heights(game).SequenceEqual(before))
            {
                changes++;
                changed.Should().BeTrue(because: $"tick {game.TickCount}: a height changed");
            }
        }

        changes.Should().BeGreaterThan(1, because: "the digger levelled the site");
    }

    [TestMethod]
    public void TheDiggerChangesANodeByOneEachTimeAPassNamesItsHeight()
    {
        var (game, _, target) = World(0, 2, 0, 0, 0, 0, 0);
        var seen = new List<int> { Neighbour(game, 0).Height };

        for (var tick = 0; tick < 6000; tick++)
        {
            game.Tick();
            if (Neighbour(game, 0).Height != seen[^1])
            {
                seen.Add(Neighbour(game, 0).Height);
            }
        }

        seen.Should().Equal([target + 2, target + 1, target]);
    }

    [TestMethod]
    public void ALargeSiteThatIsLevelAlreadyGetsNoDigger()
    {
        var (game, site, _) = World(0, 0, 0, 0, 0, 0, 0);

        ConstructionWorld.Run(game, 300);

        ConstructionWorld
            .OfJob(game, new Digger())
            .All(digger => digger.Activity is WaitsInCastle)
            .Should()
            .BeTrue(because: "the castle's own digger never left");
        ((int)site.Progress).Should().BeGreaterThanOrEqualTo(1);
    }

    [TestMethod]
    public void TheBuilderStartsOnlyAfterTheGroundIsLevelled()
    {
        var (game, site, target) = World(-2, 2, 0, -1, 0, 1, 0);
        var builder = ConstructionWorld.OfJob(game, new Builder()).Single();

        var levelled = false;
        for (var tick = 0; tick < 6000 && !levelled; tick++)
        {
            game.Tick();
            levelled = Heights(game).SequenceEqual(Levelled(target)) && site.Progress != 0;
            if (!levelled)
            {
                builder
                    .Activity.Should()
                    .BeAssignableTo<WaitsInCastle>(because: "no builder leaves before the ground is levelled");
            }
        }

        levelled.Should().BeTrue();
    }

    // The digger whose node is busy is in the class of the same name in src/Application.Tests: it occupies the node through the
    // settlers' movement, which is internal to the application.

    [TestMethod]
    public void ANodeMoreThanEightFromTheTargetIsLeftAsItIs()
    {
        var (game, site, target) = World(0, 9, 0, 0, 0, 0, 0);

        ConstructionWorld.Run(game, 6000);

        Neighbour(game, 0).Height.Should().Be(target + 9, because: "no pass names a height nine above the target");
        ((int)site.Progress)
            .Should()
            .BeGreaterThanOrEqualTo(1, because: "the digger's end starts the site all the same");
    }

    [TestMethod]
    public void WithNoDiggerAndNoShovelTheSiteWaitsAndAsksAgainOnceAShovelIsThere()
    {
        // The castle holds no digger of its own: its castle command names its settlers without him.
        var (game, site, target) = World(
            false,
            ConstructionWorld.CastleJobsWithout(new Digger()),
            -2,
            2,
            0,
            -1,
            0,
            1,
            0
        );
        while (game.CastleStock.Take(ConstructionTables.DiggerTool)) { }

        var failed = false;
        for (var tick = 0; tick < 300; tick++)
        {
            game.Tick();
            failed |= site.RequestFailed;
        }

        failed.Should().BeTrue(because: "the request found no digger and no shovel and set the request-failed bit");
        ConstructionWorld.OfJob(game, new Digger()).Should().BeEmpty(because: "no settler took the job");
        site.Progress.Should().Be((ushort)0);
        game.Map.At(SiteX, SiteY).Height.Should().Be(target - 2);

        game.CastleStock.Add(ConstructionTables.DiggerTool);
        ConstructionWorld.Run(game, 6000);

        ConstructionWorld
            .OfJob(game, new Digger())
            .Length.Should()
            .Be(1, because: "a settler without a job took the job: the site asked again");
        game.CastleStock.Count(ConstructionTables.DiggerTool).Should().Be(0, because: "and the shovel");
        game.Map.At(SiteX, SiteY).Height.Should().Be(target);
    }
}
