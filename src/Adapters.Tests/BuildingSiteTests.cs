using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The placing of a building site by the command PlaceBuilding, on made-up tables (no install): every object class is 0
// except that of the flag, code 1, which is 3; the woodcutter, stonecutter, and forester are small and the sawmill is
// large, with the needs 2/0, 2/0, 2/0, and 3/2 the made tables below hold. The values the original writes are in
// BuildingSitePlacementTests. The map of the seed 1234,5678,9ABC has its castle at 15,5 with its flag at 16,6.
[TestClass]
public sealed class BuildingSiteTests
{
    static readonly BuildingType[] Types =
    [
        BuildingType.Woodcutter,
        BuildingType.Stonecutter,
        BuildingType.Forester,
        BuildingType.Sawmill,
    ];

    // The six food buildings by the number the original gives each type, with the size and the needs of the made tables: a type's
    // planks are its number modulo 4 plus 1 and its stones its number modulo 3, so no two types share both.
    static readonly (int Code, bool Large)[] Food =
    [
        (1, false),
        (0xc, true),
        (0xd, true),
        (0xe, true),
        (0xf, false),
        (0x10, true),
    ];

    static RuleTables Made()
    {
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[1] = 3;
        var sizes = new byte[TestCatalog.BuildingSlots];
        var needs = new byte[2 * TestCatalog.BuildingSlots];
        foreach (var type in Types)
        {
            var code = TestCatalog.CodeOf(type);
            sizes[code] = (byte)(type == BuildingType.Sawmill ? 2 : 1);
            needs[2 * code] = (byte)(type == BuildingType.Sawmill ? 3 : 2);
            needs[2 * code + 1] = (byte)(type == BuildingType.Sawmill ? 2 : 0);
        }

        foreach (var (code, large) in Food)
        {
            sizes[code] = (byte)(large ? 2 : 1);
            needs[2 * code] = (byte)(code % 4 + 1);
            needs[2 * code + 1] = (byte)(code % 3);
        }

        return new RuleTables(
            classes,
            MadeProgram.MadeStartStock(),
            jobData: MadeProgram.MadeJobData(),
            catalog: TestCatalog.StandIn(
                TestCatalog.Buildings(sizes: sizes, needs: needs, workers: MadeProgram.MadeWorkers())
            )
        );
    }

    static Game World()
    {
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x9ABC,
            },
            MapSize.Offered[0]
        );
        var game = GameFactory.Create(Made(), map);
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 15,
                Y = 5,
            }
        );
        game.Tick();

        return game;
    }

    static bool Place(Game game, BuildingType? type, int x, int y)
    {
        var revision = game.Revision;
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceBuilding,
                X = x,
                Y = y,
                Building = type,
            }
        );
        game.Tick();

        return game.Revision != revision;
    }

    // A node of the castle's land that the evaluator gives the site value and the node state 7 (nothing on or around its
    // south-east node), the first in row-major order.
    static (int X, int Y, BuildSiteResult Site) Find(Game game, SiteClass site)
    {
        for (var y = 0; y < game.Map.Size.Height - 1; y++)
        {
            for (var x = 0; x < game.Map.Size.Width - 1; x++)
            {
                var result = BuildSite.Evaluate(game.Tables, game.Map, x, y, 0, hasCastle: true);
                if (result.Node == NodeStanding.Free && result.Site == site)
                {
                    return (x, y, result);
                }
            }
        }

        throw new AssertFailedException($"the map holds no free node of the site {site}");
    }

    [TestMethod]
    [DataRow(2, 2, 0)]
    [DataRow(4, 2, 0)]
    [DataRow(9, 2, 0)]
    [DataRow(0x11, 3, 2)]
    public void EachOfTheFourTypesIsPlacedAsABuildingSiteOfItsNeeds(int code, int planks, int stones)
    {
        var type = TestCatalog.BuildingOf(code);
        var game = World();
        var (x, y, site) = Find(game, SiteClass.Large);

        Place(game, type, x, y).Should().BeTrue();

        var placed = game.Buildings[1];
        placed.Type.Should().Be(type);
        placed.Constructing.Should().BeTrue(because: "a placed building is a building site, never a finished building");
        (placed.Site?.Planks).Should().Be(planks);
        (placed.Site?.Stones).Should().Be(stones);
        (placed.Site?.TargetHeight).Should().Be(site.Height);
        (placed.WorkerInside || placed.WorkerOnTheWay).Should().BeFalse();
    }

    [TestMethod]
    public void EachFoodTypeIsPlacedAsABuildingSiteOfItsSizeAndNeeds()
    {
        foreach (var (code, large) in Food)
        {
            var game = World();
            var (x, y, site) = Find(game, SiteClass.Large);

            Place(game, TestCatalog.BuildingOf(code), x, y).Should().BeTrue(because: $"type {code:x}");

            var placed = game.Buildings[1];
            placed.Type.Should().Be(TestCatalog.BuildingOf(code));
            placed.Constructing.Should().BeTrue(because: $"type {code:x} is a building site");
            (placed.Site?.Planks).Should().Be(code % 4 + 1, because: $"type {code:x} planks");
            (placed.Site?.Stones).Should().Be(code % 3, because: $"type {code:x} stones");
            (placed.Site?.TargetHeight).Should().Be(site.Height);
            ((int)placed.Progress)
                .Should()
                .Be(large ? 0 : 1, because: $"type {code:x}: a large site waits for its ground, a small one starts");
            ((int)game.Map.At(x, y).Object.Code)
                .Should()
                .Be(large ? 3 : 2, because: $"type {code:x} object code by size");
        }
    }

    [TestMethod]
    public void AFoodTypeOnASiteOfASmallBuildingIsPlacedOnlyWhereItsSizeFits()
    {
        foreach (var (code, large) in Food)
        {
            var game = World();
            var (x, y, _) = Find(game, SiteClass.Small);

            Place(game, TestCatalog.BuildingOf(code), x, y)
                .Should()
                .Be(!large, because: $"type {code:x} on a site of 3");
        }
    }

    // The pass of the building table gives a finished building to the handler of its type (0x42cd1d), which asks for its worker; a
    // building under construction goes to the construction's own handler (0x42d55f), which asks for a builder. Both ask the castle
    // through a road to their flag: with none, the request finds no worker and sets the request-failed bit.
    [TestMethod]
    public void AWoodcutterSiteAsksForItsBuilderAsAFinishedHutAsksForItsWorker()
    {
        var game = World();
        var (x, y, _) = Find(game, SiteClass.Large);
        Place(game, BuildingType.Woodcutter, x, y);
        var (hutX, hutY, _) = Find(game, SiteClass.Large);
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, hutX, hutY).Should().BeTrue();

        for (var tick = 0; tick < 300; tick++)
        {
            game.Tick();
        }

        game.Buildings[2]
            .RequestFailed.Should()
            .BeTrue(because: "a finished hut with no road to it asked and found no worker");
        game.Buildings[1]
            .RequestFailed.Should()
            .BeTrue(because: "a building site with no road to it asked and found no builder");
        game.Buildings[1].WorkerOnTheWay.Should().BeFalse();
    }

    [TestMethod]
    public void ASmallSiteStartsWithProgress1AndALargeOneWith0()
    {
        var game = World();
        var (x, y, _) = Find(game, SiteClass.Large);
        Place(game, BuildingType.Sawmill, x, y);
        var (smallX, smallY, _) = Find(game, SiteClass.Large);

        Place(game, BuildingType.Woodcutter, smallX, smallY);

        ((int)game.Buildings[1].Progress).Should().Be(0);
        ((int)game.Buildings[2].Progress).Should().Be(1);
    }

    [TestMethod]
    public void ASmallSiteTakesTheObjectCode2AndALargeSiteTheObjectCode3()
    {
        var game = World();
        var (x, y, _) = Find(game, SiteClass.Large);
        Place(game, BuildingType.Sawmill, x, y);
        var (smallX, smallY, _) = Find(game, SiteClass.Large);

        Place(game, BuildingType.Forester, smallX, smallY);

        ((int)game.Map.At(x, y).Object.Code).Should().Be(3);
        ((int)game.Map.At(smallX, smallY).Object.Code).Should().Be(2);
    }

    [TestMethod]
    public void TheSiteBringsItsFlagSouthEastOfIt()
    {
        var game = World();
        var (x, y, _) = Find(game, SiteClass.Large);

        Place(game, BuildingType.Stonecutter, x, y);

        var flag = game.Flags[game.Buildings[1].Flag];
        (((int, int))((flag.X, flag.Y))).Should().Be((x + 1, y + 1));
    }

    // The node state 5 is a flag with no building standing south-east of the node: the building takes that flag, as the
    // original's Building_Place does, and puts no second flag down.
    [TestMethod]
    public void ALargeSiteOnANodeWhoseSouthEastNodeHoldsAFlagTakesThatFlag()
    {
        var game = World();
        var (x, y, _) = Find(game, SiteClass.Large);
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = x + 1,
                Y = y + 1,
            }
        );
        game.Tick();
        var flags = game.Flags.Count;
        BuildSite
            .Evaluate(game.Tables, game.Map, x, y, 0, hasCastle: true)
            .Node.Should()
            .Be(NodeStanding.FlagSouthEast);

        Place(game, BuildingType.Sawmill, x, y).Should().BeTrue();

        game.Flags.Count.Should().Be(flags);
        var flag = game.Flags[game.Buildings[1].Flag];
        (((int, int))((flag.X, flag.Y))).Should().Be((x + 1, y + 1));
    }

    [TestMethod]
    public void ASmallBuildingTakesASiteOf3()
    {
        var game = World();
        var (x, y, _) = Find(game, SiteClass.Small);

        Place(game, BuildingType.Woodcutter, x, y).Should().BeTrue();
        (game.Buildings[1].Site?.TargetHeight)
            .Should()
            .Be(0, because: "the evaluator leaves the height at 0 for the site 3");
    }

    [TestMethod]
    public void ALargeTypeOnASiteOfASmallBuildingChangesNoState()
    {
        var refused = World();
        var control = World();
        var (x, y, _) = Find(refused, SiteClass.Small);

        var placed = Place(refused, BuildingType.Sawmill, x, y);
        control.Tick();

        placed.Should().BeFalse();
        refused.Buildings.Count.Should().Be(1);
        refused.Digest().Should().Be(control.Digest());
        refused.History.Events.All.Count(e => e.Type == EventType.PlaceBuilding).Should().Be(0);
    }

    [TestMethod]
    public void ASiteOnAnOccupiedNodeChangesNoState()
    {
        var game = World();
        var control = World();
        var (x, y, _) = Find(game, SiteClass.Large);
        Place(game, BuildingType.Woodcutter, x, y);
        Place(control, BuildingType.Woodcutter, x, y);

        var placed = Place(game, BuildingType.Forester, x, y);
        control.Tick();

        placed.Should().BeFalse();
        game.Buildings.Count.Should().Be(2);
        game.Digest().Should().Be(control.Digest());
    }

    [TestMethod]
    public void ASiteOnANodeNobodyOwnsChangesNoState()
    {
        var refused = World();
        var control = World();

        // The far corner of the map lies outside the castle's land.
        var placed = Place(refused, BuildingType.Woodcutter, 2, 2);
        control.Tick();

        placed.Should().BeFalse();
        refused.Digest().Should().Be(control.Digest());
    }

    [TestMethod]
    public void ASiteWithNoRoomForItsFlagChangesNoState()
    {
        var refused = World();
        var control = World();

        // The castle's flag stands south-east of the castle: no building fits on the node next to it.
        var placed = Place(refused, BuildingType.Woodcutter, 16, 5);
        control.Tick();

        placed.Should().BeFalse();
        refused.Digest().Should().Be(control.Digest());
    }

    [TestMethod]
    public void ACommandWithNoTypeOrATypeNoSliceBuildsChangesNoState()
    {
        var game = World();
        var control = World();
        var (x, y, _) = Find(game, SiteClass.Large);

        Place(game, null, x, y).Should().BeFalse();
        Place(game, new BuildingType { Name = "well" }, x, y).Should().BeFalse();
        Place(game, BuildingType.Castle, x, y).Should().BeFalse();
        control.Tick();
        control.Tick();
        control.Tick();

        game.Buildings.Count.Should().Be(1);
        game.Digest().Should().Be(control.Digest());
    }

    [TestMethod]
    public void TwoCommandsThatDifferInTheTypeAreTwoCommands()
    {
        var wood = new Command
        {
            Tick = 1,
            Player = 0,
            Kind = CommandKind.PlaceBuilding,
            X = 3,
            Y = 4,
            Building = BuildingType.Woodcutter,
        };
        var stone = wood with { Building = BuildingType.Stonecutter };

        stone.Should().NotBe(wood);
        (wood with { }).Should().Be(wood);
        (wood with { }).GetHashCode().Should().Be(wood.GetHashCode());
    }

    [TestMethod]
    public void ASiteIsPartOfTheDigest()
    {
        var wood = World();
        var stone = World();
        var (x, y, _) = Find(wood, SiteClass.Large);

        Place(wood, BuildingType.Woodcutter, x, y);
        Place(stone, BuildingType.Sawmill, x, y);

        stone.Digest().Should().NotBe(wood.Digest());
    }

    [TestMethod]
    public void TwoPlacementsAtOneNodeGiveTheSameDigestInEitherOrderOfEnqueue()
    {
        var forward = World();
        var backward = World();
        var (x, y, _) = Find(forward, SiteClass.Large);
        var woodcutter = new Command
        {
            Tick = forward.TickCount,
            Player = 0,
            Kind = CommandKind.PlaceBuilding,
            X = x,
            Y = y,
            Building = BuildingType.Woodcutter,
        };
        var sawmill = woodcutter with { Building = BuildingType.Sawmill };

        forward.Enqueue(woodcutter);
        forward.Enqueue(sawmill);
        backward.Enqueue(sawmill);
        backward.Enqueue(woodcutter);
        forward.Tick();
        backward.Tick();

        backward.Digest().Should().Be(forward.Digest());
    }
}
