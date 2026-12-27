using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Transport;

// Settlers keep to land roads (docs/rules/settlers.md, "Water roads"). The made-up tables and a hand-drawn map with a lake: the castle
// stands at 15,5 with its flag at 16,6 (slot 0). A water road of four steps east joins it to the flag at 20,6 (slot 1), whose other road
// is the land way of ten steps over the flag at 18,9 (slot 2). The values of the original's routines are in the recordings of
// src/Adapters.Tests/Transport/land-road-walks.txt, settler-searches.txt, and computer-roads.txt.
[TestClass]
public sealed class LandRoadSettlerTests
{
    const int CastleFlag = 0;
    const int FarFlag = 1;
    const int WayFlag = 2;

    // The triangles beside the steps from 16,6 east to 20,6 are water: the lower of each node and the upper of its north node.
    // It is drawn after the castle stands, whose site needs land around it.
    static void Flood(Map map)
    {
        for (var x = 16; x < 23; x++)
        {
            map.At(x, 6).Lower = new Terrain { Code = map.At(x, 6).Lower.Code & 3 };
            map.At(x, 5).Upper = new Terrain { Code = map.At(x, 5).Upper.Code & 3 };
        }
    }

    // The castle, the two flags, the water road, and the land way where asked for.
    static Game World(bool land = true)
    {
        var game = GameBench.Create(ConstructionTables.Tables(stepTime: 100), GameBench.Flat());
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
        game.ApplyCommands();
        Flood(game.Map);
        GameBench.Apply(game, CommandKind.PlaceFlag, 20, 6).Should().BeTrue();
        GameBench.Apply(game, CommandKind.PlaceFlag, 18, 9).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, 16, 6, [0, 0, 0, 0]).Should().BeTrue();
        if (land)
        {
            LandWay(game);
        }

        game.Network.Roads[0].Water.Should().BeTrue(because: "the road over the lake is a water road");
        // The castle's settlers take their first turn and enter its lists.
        GameBench.Run(game, 600);
        game.CastleStock.JoblessCount = 5;

        return game;
    }

    static void LandWay(Game game)
    {
        GameBench.Apply(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 0, 0]).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, 18, 9, [0, 0, 5, 5, 5]).Should().BeTrue();
    }

    [TestMethod]
    public void ASettlerWithAShorterWayOverAWaterRoadTakesTheLandRoad()
    {
        var game = World();

        game.Network.Route(game.Flags.Count, CastleFlag, FarFlag).Should().Be(2);
        game.Network.Route(game.Flags.Count, FarFlag, CastleFlag).Should().Be(2);
    }

    // A second storage east of the far flag, joined to it by water alone: an item of the table at a flag marked as a storage's, with a
    // woodcutter waiting in its list. It is one water road from the far flag, the castle two land roads.
    static StorageItem StorageOverWater(Game game)
    {
        GameBench.Apply(game, CommandKind.PlaceFlag, 22, 6).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, 20, 6, [0, 0]).Should().BeTrue();
        var flag = game.Flags.SlotAt(22, 6);
        var item = game.Storages.Allocate(0);
        item.Anchor(90, flag);
        game.Flags[flag].IsStorage = true;
        var woodcutter = ((SettlerTable)game.Settlers).Add(
            new Settler(new Woodcutter(), 0, 15, 5, 0, new WaitsInCastle { Storage = item.Slot })
        );
        for (var tick = 0; tick < 200 && item.Waiting(new Woodcutter()) != woodcutter; tick++)
        {
            game.Tick();
        }

        item.Waiting(new Woodcutter()).Should().Be(woodcutter);

        return item;
    }

    [TestMethod]
    public void ARequestReachesNoStorageThatOnlyAWaterRoadLeadsTo()
    {
        var game = World();
        var storage = StorageOverWater(game);
        // The castle holds no woodcutter, so it can only make one, which a storage that holds one would beat.
        game.CastleStock.ClearWaiting(new Woodcutter());
        var request = new WorkerRequest { Job = new Woodcutter(), Tool = Good.None };

        var sent = game.Roster.RequestGeologist(FarFlag, request);

        sent.Should().BeGreaterThanOrEqualTo(0, because: "the castle is two land roads away");
        storage.Waiting(new Woodcutter()).Should().NotBeNull();
    }

    [TestMethod]
    public void ARequestFailsWhereWaterRoadsAloneLeadToAStorage()
    {
        var game = World(land: false);

        game.Roster.RequestGeologist(FarFlag, new WorkerRequest { Job = new Woodcutter(), Tool = Good.None })
            .Should()
            .Be(-1);
    }

    [TestMethod]
    public void TheWalkHomePicksNoStorageThatOnlyAWaterRoadLeadsTo()
    {
        var game = World();
        StorageOverWater(game);
        var search = new StorageSearch(game.Flags, game.Network, game.Storages);

        search.Pick(FarFlag).Should().Be(CastleFlag);
        search.Pick(WayFlag).Should().Be(CastleFlag);
    }

    [TestMethod]
    public void TheWalkHomePicksNoStorageWhereWaterRoadsAloneLeadToOne()
    {
        var game = World(land: false);

        new StorageSearch(game.Flags, game.Network, game.Storages).Pick(FarFlag).Should().Be(-1);
    }

    [TestMethod]
    public void AFlagWithWaterRoadsAloneIsNoFlagToWalkHomeFrom()
    {
        var game = World();
        GameBench.Apply(game, CommandKind.PlaceFlag, 22, 6).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, 20, 6, [0, 0]).Should().BeTrue();
        // A settler of the castle stands south of the flag over the water, its work taken away.
        var settler = ((SettlerTable)game.Settlers).Add(new Settler(new Jobless(), 0, 22, 7, 0, new ClaimsHomeNode()));

        for (var tick = 0; tick < 200 && game.Settlers[settler].Activity is not WalksFree; tick++)
        {
            game.Tick();
        }

        var walk = (WalksFree)game.Settlers[settler].Activity;
        var target = (
            X: game.Settlers[settler].X + walk.Trip.Remaining.East,
            Y: game.Settlers[settler].Y + walk.Trip.Remaining.South
        );
        target.Should().NotBe((22, 6));
        game.Flags.SlotAt(target.X, target.Y).Should().BeOneOf(CastleFlag, FarFlag, WayFlag);
    }

    // The land road between the castle's flag and the way flag, taken down or built again.
    static void CutTheLandWay(Game game) => GameBench.Apply(game, CommandKind.RemoveRoad, 17, 9).Should().BeTrue();

    static void JoinTheLandWay(Game game) =>
        GameBench.Apply(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 0, 0]).Should().BeTrue();

    static void RunUntil(Game game, System.Func<bool> reached)
    {
        for (var tick = 0; tick < 6000 && !reached(); tick++)
        {
            game.Tick();
        }

        reached().Should().BeTrue();
    }

    [TestMethod]
    public void ASettlerWhoseWayLeadsOverWaterAloneWalksOnOnceALandRoadJoinsTheFlags()
    {
        var game = World();
        CutTheLandWay(game);
        // A settler of the castle stands east of the way flag, whose road to the far flag leads on to the castle over water alone.
        var settler = ((SettlerTable)game.Settlers).Add(new Settler(new Jobless(), 0, 19, 9, 0, new ClaimsHomeNode()));

        GameBench.Run(game, 3000);

        game.Settlers[settler].Activity.Should().NotBeOfType<WaitsInCastle>();

        JoinTheLandWay(game);

        RunUntil(game, () => game.Settlers[settler].Activity is WaitsInCastle);
    }

    [TestMethod]
    public void AWorkerWhoseWayIsCutIsNoLongerOnTheWayToTheBuilding()
    {
        var (game, hut, worker) = WorkerOnTheWayToAHut();

        CutTheLandWay(game);
        RunUntil(game, () => game.Settlers[worker].Activity.GoingTo is ToStorage);

        hut.WorkerOnTheWay.Should().BeFalse();
    }

    [TestMethod]
    public void ASettlerWhoseWayIsCutLeavesOneKnightFewerOnTheWayToABuildingThatExpectsNoWorker()
    {
        var (game, hut, settler) = WorkerOnTheWayToAHut();
        // A knight on his way counts in the building's byte 8, as a worker does in the bit 7 of its byte 5.
        hut.WorkerOnTheWay = false;
        hut.KnightsComing = 1;

        CutTheLandWay(game);
        RunUntil(game, () => game.Settlers[settler].Activity.GoingTo is ToStorage);

        hut.KnightsComing.Should().Be(0);
    }

    // A finished woodcutter's hut whose worker has been asked for and is on the way to it.
    static (Game Game, Building Hut, int Worker) WorkerOnTheWayToAHut()
    {
        var game = World();
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, 17, 8).Should().BeTrue();
        var hut = game.Buildings.Single(building => building.Type == BuildingType.Woodcutter);
        game.Roster.RequestWorker(hut, new WorkerRequest { Job = new Woodcutter(), Tool = Good.None })
            .Should()
            .BeTrue();
        hut.WorkerOnTheWay.Should().BeTrue();

        return (game, hut, hut.Asked!.Value);
    }

    [TestMethod]
    public void ACarrierWhoseWayIsCutLetsItsRoadAskAgain()
    {
        var game = World(land: false);
        LandWay(game);
        // The road from the way flag to the far flag asks for its carrier, who is still in the castle.
        RunUntil(
            game,
            () => game.Settlers.Any(s => s.Activity.GoingTo is ToRoad road && road.At is FarFlag or WayFlag)
        );
        var carrier = Enumerable
            .Range(0, game.Settlers.Count)
            .First(slot => game.Settlers[slot].Activity.GoingTo is ToRoad road && road.At is FarFlag or WayFlag);
        var sides = new[] { game.Flags[FarFlag].Side(2), game.Flags[WayFlag].Side(0) };

        CutTheLandWay(game);
        RunUntil(game, () => game.Settlers[carrier].Activity.GoingTo is not ToRoad);

        sides.Should().OnlyContain(side => !side.CarrierOnTheWay);

        JoinTheLandWay(game);

        RunUntil(game, () => sides.All(side => side.Carriers == 1));
    }
}
