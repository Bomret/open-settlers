using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The mines, the smelters, the toolmaker, and the weaponsmith (docs/rules/mining-buildings.md) on made-up tables, in ConstructionWorld's
// world: the castle at 15,5 with its flag at 16,6, a road from there to the flag at 18,6 (the flag of a building at 17,5), and the node
// 14,8 with its flag at 15,9 where a large building stands. The values the original holds are read from the install in ProgramTablesTests.
[TestClass]
public sealed class MiningBuildingTests
{
    const int HutX = 17;
    const int HutY = 5;
    const int LargeX = 14;
    const int LargeY = 8;

    static bool IsMine(BuildingType type) => ConstructionTables.Mines.Contains(type);

    // The node of a building of the type: the small node for a mine, the large node for the others.
    static (int X, int Y) NodeOf(BuildingType type) => IsMine(type) ? (HutX, HutY) : (LargeX, LargeY);

    // The world with the road of the large node, and mountain around the small node (the six triangles the evaluator reads lie within one
    // step of it) where mountain is true.
    static Game World(bool mountain, IReadOnlyList<Job>? settlers = null, bool handsOutGoods = false)
    {
        var game = ConstructionWorld.Create(
            ConstructionTables.Tables(largeBuildingClass: 5),
            handsOutGoods,
            castleSettlers: settlers
        );
        ConstructionWorld.Do(game, CommandKind.PlaceFlag, 15, 9);
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]);
        if (mountain)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    game.Map.At(HutX + dx, HutY + dy).Upper = new Terrain { Code = 12 };
                    game.Map.At(HutX + dx, HutY + dy).Lower = new Terrain { Code = 12 };
                }
            }
        }

        return game;
    }

    static Building Placed(Game game, BuildingType type) => game.Buildings.Single(building => building.Type == type);

    static void Remove(Game game, BuildingType type)
    {
        var (x, y) = NodeOf(type);
        ConstructionWorld.Do(game, CommandKind.RemoveBuilding, x, y);
    }

    [TestMethod]
    public void EachMiningTypeIsOfferedByThePlacementList()
    {
        foreach (var type in ConstructionTables.MiningTypes)
        {
            BuildingPlacement.Types.ToList().Should().Contain(type, because: type.Name);
        }
    }

    [TestMethod]
    public void AMineStandsOnlyOnAMountainSiteAndNoOtherTypeStandsThere()
    {
        foreach (var type in ConstructionTables.MiningTypes.Where(IsMine))
        {
            var plain = World(false);
            plain
                .PlaceFinishedBuilding(type, HutX, HutY)
                .Should()
                .BeFalse(because: $"{type.Name} is refused on plain land");

            var mountain = World(true);
            mountain
                .PlaceFinishedBuilding(type, HutX, HutY)
                .Should()
                .BeTrue(because: $"{type.Name} stands on the mountain site");
        }

        foreach (var other in new[] { BuildingType.Woodcutter, BuildingType.GuardHut, BuildingType.Sawmill })
        {
            World(true)
                .PlaceFinishedBuilding(other, HutX, HutY)
                .Should()
                .BeFalse(because: $"{other.Name} is refused on the mountain site");
        }

        foreach (var type in ConstructionTables.MiningTypes.Where(type => !IsMine(type)))
        {
            World(true).PlaceFinishedBuilding(type, HutX, HutY).Should().BeFalse(because: $"{type.Name} is large");
            World(false)
                .PlaceFinishedBuilding(type, LargeX, LargeY)
                .Should()
                .BeTrue(because: $"{type.Name} stands on the large site");
        }
    }

    [TestMethod]
    public void AMineSiteTakesTheObjectCode2AndTheProgress1AndNoDiggerIsAsked()
    {
        foreach (var type in ConstructionTables.Mines)
        {
            var game = World(true, ConstructionWorld.CastleJobsWithout(new Digger()), handsOutGoods: true);
            while (game.CastleStock.Take(ConstructionTables.DiggerTool)) { }
            game.CastleStock.Add(Good.Plank);
            game.CastleStock.Add(Good.Plank);

            ConstructionWorld.Site(game, type, HutX, HutY);

            var site = Placed(game, type);
            site.Constructing.Should().BeTrue(because: type.Name);
            site.Progress.Should().Be((ushort)1, because: $"{type.Name}: a mine site starts as an object code 2 site");
            ((int)game.Map.At(HutX, HutY).Object.Code).Should().Be(2, because: type.Name);
            (site.Site?.Planks).Should().Be(2, because: type.Name);

            ConstructionWorld.Run(game, 30000);

            site.Constructing.Should()
                .BeFalse(
                    because: $"{type.Name} is built with no digger: progress {site.Progress} worker {site.WorkerInside}/{site.WorkerOnTheWay} failed {site.RequestFailed} planks {site.Site?.Planks}"
                );
            ConstructionWorld.OfJob(game, new Digger()).Should().BeEmpty(because: type.Name);
        }
    }

    [TestMethod]
    public void ALargeMiningTypeSiteWaitsForItsDigger()
    {
        foreach (var type in ConstructionTables.MiningTypes.Where(type => !IsMine(type)))
        {
            var game = World(false);

            ConstructionWorld.Site(game, type, LargeX, LargeY);

            var site = Placed(game, type);
            site.Progress.Should().Be((ushort)0, because: type.Name);
            ((int)game.Map.At(LargeX, LargeY).Object.Code).Should().Be(3, because: type.Name);
        }
    }

    [TestMethod]
    public void TheCastlesFirstSettlersOfTheJobs9And18And20AreThoseJobsWorkers()
    {
        var game = World(false);

        ConstructionWorld.OfJob(game, new Miner()).Length.Should().Be(2);
        ConstructionWorld.OfJob(game, new Toolmaker()).Length.Should().Be(1);
        ConstructionWorld.OfJob(game, new Geologist()).Length.Should().Be(2);
        ConstructionWorld
            .OfJob(game, new SmelterWorker())
            .Should()
            .BeEmpty(because: "the castle starts with no settler of the job 10");
    }

    [TestMethod]
    public void AFinishedBuildingAsksForItsWorkerAndHeWalksInAndTakesTheStateOfHisJob()
    {
        (BuildingType Type, Job Job, int State)[] expected =
        [
            (BuildingType.GraniteMine, new Miner(), 0x1d),
            (BuildingType.CoalMine, new Miner(), 0x1d),
            (BuildingType.IronMine, new Miner(), 0x1d),
            (BuildingType.GoldMine, new Miner(), 0x1d),
            (BuildingType.IronSmelter, new SmelterWorker(), 0x1e),
            (BuildingType.GoldSmelter, new SmelterWorker(), 0x1e),
            (BuildingType.Toolmaker, new Toolmaker(), 0x28),
            (BuildingType.Weaponsmith, new Weaponsmith(), 0x27),
        ];
        foreach (var (type, job, state) in expected)
        {
            var game = World(true);
            // The weaponsmith's worker is made of a jobless settler with the two tools in the stock.
            game.CastleStock.Add(ConstructionTables.WeaponsmithTool);
            game.CastleStock.Add(ConstructionTables.WeaponsmithSecondTool);
            var (x, y) = NodeOf(type);
            game.PlaceFinishedBuilding(type, x, y).Should().BeTrue(because: type.Name);

            ConstructionWorld.Run(game, 2500);

            var worker = ConstructionWorld
                .OfJob(game, job)
                .Where(settler => settler.Activity is Mines or Smelts or MakesTools or MakesWeapons)
                .ToArray();
            worker.Should().HaveCount(1, because: $"{type.Name}: his worker walked in");
            worker[0].Activity.Code.Should().Be(state, because: type.Name);
            Placed(game, type).WorkerInside.Should().BeTrue(because: type.Name);
        }
    }

    [TestMethod]
    public void AToolWorkerIsMadeOnlyWhereTheStockHoldsBothToolsAndTakesBoth()
    {
        (BuildingType Type, Job Job, Good First, Good Second)[] cases =
        [
            (
                BuildingType.Toolmaker,
                new Toolmaker(),
                ConstructionTables.ToolmakerTool,
                ConstructionTables.ToolmakerSecondTool
            ),
            (
                BuildingType.Weaponsmith,
                new Weaponsmith(),
                ConstructionTables.WeaponsmithTool,
                ConstructionTables.WeaponsmithSecondTool
            ),
        ];
        foreach (var (type, job, first, second) in cases)
        {
            // The castle holds no settler of the job, so the request makes one of a settler without a job.
            var game = World(false, ConstructionWorld.CastleJobsWithout(new Toolmaker(), new Weaponsmith()));
            foreach (var tool in new[] { first, second })
            {
                while (game.CastleStock.Take(tool)) { }
            }

            game.CastleStock.Add(first);
            var (x, y) = NodeOf(type);
            game.PlaceFinishedBuilding(type, x, y).Should().BeTrue(because: type.Name);
            var building = Placed(game, type);

            var failed = false;
            for (var tick = 0; tick < 400; tick++)
            {
                game.Tick();
                failed |= building.RequestFailed;
            }

            failed.Should().BeTrue(because: $"{type.Name}: the request found no worker and set the request-failed bit");
            ConstructionWorld
                .OfJob(game, job)
                .Should()
                .BeEmpty(because: $"{type.Name}: with one tool missing nobody took the job");
            game.CastleStock.Count(first).Should().Be(1, because: $"{type.Name}: and no tool was taken");

            game.CastleStock.Add(second);
            ConstructionWorld.Run(game, 3000);

            ConstructionWorld.OfJob(game, job).Length.Should().Be(1, because: $"{type.Name}: the building asked again");
            game.CastleStock.Count(first).Should().Be(0, because: $"{type.Name}: the first tool is taken");
            game.CastleStock.Count(second).Should().Be(0, because: $"{type.Name}: and the second");
        }
    }

    [TestMethod]
    public void AWaitingSmelterWorkerIsNotInTheCastlesListOfWaitingSettlers()
    {
        var game = World(false);
        game.PlaceFinishedBuilding(BuildingType.IronSmelter, LargeX, LargeY).Should().BeTrue();
        ConstructionWorld.Run(game, 2500);
        var worker = ConstructionWorld.OfJob(game, new SmelterWorker()).Single();
        worker.Activity.Should().BeAssignableTo<Smelts>();

        Remove(game, BuildingType.IronSmelter);
        ConstructionWorld.Run(game, 4000);

        worker.Activity.Should().BeAssignableTo<WaitsInCastle>(because: "he is home again");
        game.CastleWaitingSlot(new SmelterWorker())
            .Should()
            .Be(0, because: "no list names him (0x43910a returns at once)");
        game.CastleWaitingSlot(new Miner()).Should().NotBe(0, because: "a miner waiting in the castle is listed");
    }

    [TestMethod]
    public void RemovingAnyOfTheEightTypesSendsItsWorkerHomeAndFreesItsNodeAndFlagMark()
    {
        foreach (var type in ConstructionTables.MiningTypes)
        {
            var game = World(true);
            game.CastleStock.Add(ConstructionTables.WeaponsmithTool);
            game.CastleStock.Add(ConstructionTables.WeaponsmithSecondTool);
            var (x, y) = NodeOf(type);
            game.PlaceFinishedBuilding(type, x, y).Should().BeTrue(because: type.Name);
            ConstructionWorld.Run(game, 2500);
            var building = Placed(game, type);
            building.WorkerInside.Should().BeTrue(because: $"{type.Name}: his worker is inside");
            var flag = game.Flags[building.Flag];
            var job = ConstructionTables.Workers()[TestCatalog.CodeOf(type)]!.Job;
            var worker = ConstructionWorld
                .OfJob(game, job)
                .Single(settler => settler.Activity is Mines or Smelts or MakesTools or MakesWeapons);

            Remove(game, type);

            building.IsDemolishing.Should().BeTrue(because: $"{type.Name} owner {game.Map.At(x, y).Owner}");
            building.WorkerInside.Should().BeFalse(because: type.Name);
            game.Map.At(flag.X, flag.Y)
                .Roads.Has(4)
                .Should()
                .BeFalse(because: $"{type.Name}: the flag's mark for the building is gone");
            game.Map.At(x, y).Roads.Has(1).Should().BeFalse(because: $"{type.Name}: and the building's own");
            worker.Job.Should().Be(job, because: $"{type.Name}: the settler who was inside is of the building's job");
            (worker.Activity is SearchesHome or ClaimsHomeNode)
                .Should()
                .BeTrue(
                    because: $"{type.Name}: the settler who was inside is on his way home: {worker.Activity.GetType().Name}"
                );
        }
    }

    [TestMethod]
    public void RemovingAMineLosesTheFoodItHoldsAndTakesBackTheFoodOnItsWay()
    {
        var game = World(true);
        game.PlaceFinishedBuilding(BuildingType.CoalMine, HutX, HutY).Should().BeTrue();
        ConstructionWorld.Run(game, 2500);
        var mine = Placed(game, BuildingType.CoalMine);
        var fish = game.CastleStock.Count(Good.Fish);
        mine.SetFill(FillCounter.Low, 0x10);
        game.LayGood(0, 0, Good.Fish, destination: mine.Flag);

        Remove(game, BuildingType.CoalMine);

        mine.FillLow.Should().Be(0, because: "the food on site is lost with the mine");
        game.CastleStock.Count(Good.Fish).Should().Be(fish, because: "and is not given back to the castle");
        game.Flags[0]
            .Places[0]
            .Destination.Should()
            .BeNull(because: "the good on its way to the mine's flag loses its destination");
    }

    [TestMethod]
    public void ALostNodeTakesDownAMineAndALargeMiningBuilding()
    {
        foreach (var type in ConstructionTables.MiningTypes)
        {
            var game = ConstructionWorld.Create(ConstructionTables.Tables(largeBuildingClass: 5), handsOutGoods: true);
            var castleNodes = Owned(game);
            game.PlaceFinishedBuilding(BuildingType.LargeCastle, HutX, HutY).Should().BeTrue();
            for (var tick = 0; tick < 3000 && game.Buildings[1].Knights.Count < 3; tick++)
            {
                game.Tick();
            }

            ConstructionWorld.Run(game, 600);
            var extra = Owned(game)
                .Where(node => !castleNodes.Contains(node))
                .OrderBy(node => node.Y)
                .ThenBy(node => node.X);
            Building? stands = null;
            foreach (var (x, y) in extra.Where(node => Math.Abs(node.X - HutX) > 4 || Math.Abs(node.Y - HutY) > 4))
            {
                for (var dy = -3; dy <= 3; dy++)
                {
                    for (var dx = -3; dx <= 3; dx++)
                    {
                        ref var node = ref game.Map.At(x + dx, y + dy);
                        node.Upper = new Terrain { Code = IsMine(type) ? 12 : 5 };
                        node.Lower = new Terrain { Code = IsMine(type) ? 12 : 5 };
                        node.Object = MapObject.None;
                        node.Height = game.Map.At(x, y).Height;
                    }
                }

                if (game.PlaceFinishedBuilding(type, x, y))
                {
                    stands = Placed(game, type);

                    break;
                }
            }

            stands.Should().NotBeNull(because: $"{type.Name} stands on a node only the large castle claims");

            ConstructionWorld.Do(game, CommandKind.RemoveBuilding, HutX, HutY);

            stands.IsDemolishing.Should().BeTrue(because: $"{type.Name} is taken down with its lost node");
        }
    }

    static HashSet<(int X, int Y)> Owned(Game game) =>
        [
            .. Enumerable
                .Range(0, game.Map.Count)
                .Where(index => game.Map.At(index).Owner == Owner.Player(0))
                .Select(index => (index % game.Map.Size.Width, index / game.Map.Size.Width)),
        ];
}
