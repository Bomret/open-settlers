using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The toolmaker's rules on made-up tables (no install), in the world of SmelterTests: a finished toolmaker at 14,8 with its flag at 15,9
// (slot 4), which a road joins to the castle's flag at 16,6 (slot 0). The toolmaker is the castle's own first settler of the job. The values
// the original gives are in ToolmakerWalkTests and ToolmakerRemovalTests.
[TestClass]
public sealed class ToolmakerTests
{
    const int ToolmakerX = 14;
    const int ToolmakerY = 8;
    const int CastleFlag = 0;
    const int ToolmakerFlag = 4;

    // The nine tools in the order of the goods 16 to 24; every weight in the made-up defaults is 0 until a test sets it.
    static readonly Good[] Tools = [.. ToolmakerRules.Tools.Select(entry => entry.Tool)];

    static (Game Game, Building Toolmaker) World()
    {
        var tables = ConstructionTables.Tables(distribution: ConstructionTables.WeaponOrders(), largeBuildingClass: 5);
        // The castle holds a plank: with none the plank emergency gives the toolmaker's request for planks rank 0 (docs/rules/emergency-program.md).
        var game = ConstructionWorld.Create(tables, planks: 1);
        ConstructionWorld.Do(game, CommandKind.PlaceFlag, 15, 9);
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]);
        Huts.PlaceAndTick(game, ToolmakerX, ToolmakerY, BuildingType.Toolmaker)
            .Should()
            .BeTrue(because: "the toolmaker's building stands");
        var toolmaker = game.Buildings.Single(building => building.Type == BuildingType.Toolmaker);
        toolmaker.Flag.Should().Be(ToolmakerFlag, because: "the toolmaker's flag is the flag at 15,9");

        return (game, toolmaker);
    }

    // Runs until the worker waits inside, with the flag asking for planks and iron.
    static Settler WorkerInside(Game game)
    {
        ConstructionWorld.Run(game, 1500);

        return ConstructionWorld.OfJob(game, new Toolmaker()).Single();
    }

    static void SetWeights(Game game, params (DistributionSetting Weight, int Step)[] steps)
    {
        foreach (var (weight, step) in steps)
        {
            game.Settings.TrySet(weight, step).Should().BeTrue();
        }
    }

    static void Lay(Game game, params Good[] goods)
    {
        for (var place = 0; place < goods.Length; place++)
        {
            game.LayGood(CastleFlag, place, goods[place]);
        }
    }

    static int[] Counts(Game game) => [.. Tools.Select(tool => game.CastleStock.Count(tool))];

    [TestMethod]
    public void TheToolmakerWalksInAndAsksForPlanksAndIronEachFromItsOwnRank()
    {
        var (game, toolmaker) = World();

        var worker = WorkerInside(game);

        ((MakesTools)worker.Activity).Stroke.Should().Be(0, because: "neither is on site: he waits");
        toolmaker.WorkerInside.Should().BeTrue();
        var planks = game.Flags[ToolmakerFlag].RequestOf(ConstructionTables.PlankClass.Word);
        planks.Asks.Should().Be(ConstructionTables.PlankClass, because: "the first word asks for planks");
        planks
            .Rank.Should()
            .Be(
                ConstructionTables.ToolmakerPlanksRankBase,
                because: "from the player's rank for the toolmaker's planks"
            );
        var iron = game.Flags[ToolmakerFlag].RequestOf(ConstructionTables.IronClass.Word);
        iron.Asks.Should().Be(ConstructionTables.IronClass, because: "the second word asks for iron");
        iron.Rank.Should()
            .Be(ConstructionTables.ToolmakerIronRankBase, because: "from the player's rank for the toolmaker's iron");
    }

    [TestMethod]
    public void APlankAndAnIronMakeOneToolThatReachesTheCastleAndTheWeightsOfTheOtherToolsAre0()
    {
        var (game, toolmaker) = World();
        WorkerInside(game);
        SetWeights(game, (DistributionSetting.PliersWeight, 25));
        var before = Counts(game);
        var planks = game.CastleStock.Count(Good.Plank);
        var iron = game.CastleStock.Count(Good.Iron);
        Lay(game, Good.Plank, Good.Iron);

        ConstructionWorld.Run(game, 12000);

        var expected = before.ToArray();
        expected[^1]++;
        Counts(game).Should().Equal(expected, because: "one plank and one iron made one pair of pliers");
        game.CastleStock.Count(Good.Plank)
            .Should()
            .Be(planks, because: "the plank went to the toolmaker, not to the stock");
        game.CastleStock.Count(Good.Iron).Should().Be(iron, because: "so did the iron");
        toolmaker.FillLow.Should().Be(0, because: "no plank stays counted");
        toolmaker.FillHigh.Should().Be(0, because: "no iron stays counted");
    }

    [TestMethod]
    public void AToolOfWeight0IsNeverMadeWhileAnyWeightIsAbove0()
    {
        var (game, _) = World();
        WorkerInside(game);
        SetWeights(game, (DistributionSetting.HatchetWeight, 10), (DistributionSetting.PickaxeWeight, 30));
        var before = Counts(game);
        Lay(game, Good.Plank, Good.Plank, Good.Plank, Good.Iron, Good.Iron, Good.Iron);

        ConstructionWorld.Run(game, 40000);

        var made = Counts(game).Zip(before, (now, was) => now - was).ToArray();
        made.Sum().Should().Be(3, because: "three tools were made");
        (made[5] + made[7]).Should().Be(3, because: "all of them are hatchets or pickaxes: the only weights above 0");
    }

    [TestMethod]
    public void WithEveryWeight0TheToolmakerStillMakesATool()
    {
        var (game, _) = World();
        WorkerInside(game);
        var before = Counts(game);
        Lay(game, Good.Plank, Good.Iron);

        ConstructionWorld.Run(game, 12000);

        Counts(game)
            .Zip(before, (now, was) => now - was)
            .Sum()
            .Should()
            .Be(1, because: "the draw alone picked one of the nine tools");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void WithOnlyOneInputTheToolmakerHoldsItAndDoesNotWork(bool plank)
    {
        var (game, toolmaker) = World();
        var worker = WorkerInside(game);
        SetWeights(game, (DistributionSetting.PliersWeight, 25));
        var before = Counts(game);
        Lay(game, plank ? Good.Plank : Good.Iron);

        ConstructionWorld.Run(game, 6000);

        toolmaker.FillLow.Should().Be(plank ? 0x10 : 0, because: "the plank is on site or there is none");
        toolmaker.FillHigh.Should().Be(plank ? 0 : 0x10, because: "the iron is on site or there is none");
        ((MakesTools)worker.Activity).Stroke.Should().Be(0, because: "he waits");
        Counts(game).Should().Equal(before, because: "no tool");
    }

    [TestMethod]
    public void AToolTheCastleLacksReachesItAndLetsTheBuildingThatWaitsForItsWorkerGetHim()
    {
        var (game, _) = World();
        // The forester's worker needs the made-up tool good 17, the hammer, of which the castle holds none.
        while (game.CastleStock.Take(ConstructionTables.ForesterTool)) { }

        game.PlaceFinishedBuilding(BuildingType.Forester, 17, 5).Should().BeTrue();
        var forester = game.Buildings.Single(building => building.Type == BuildingType.Forester);
        var failed = false;
        for (var tick = 0; tick < 1500; tick++)
        {
            game.Tick();
            failed |= forester.RequestFailed;
        }

        failed.Should().BeTrue(because: "the forester's building waits: the castle has no hammer");
        ConstructionWorld.OfJob(game, Job.Of(8)).Should().BeEmpty(because: "nobody took the job");
        SetWeights(game, (DistributionSetting.HammerWeight, 25));
        Lay(game, Good.Plank, Good.Iron);

        ConstructionWorld.Run(game, 20000);

        ConstructionWorld
            .OfJob(game, Job.Of(8))
            .Should()
            .HaveCount(1, because: "the toolmaker's hammer let the castle make the forester");
        (forester.WorkerOnTheWay || forester.WorkerInside).Should().BeTrue();
        game.CastleStock.Count(ConstructionTables.ForesterTool)
            .Should()
            .Be(0, because: "the hammer left the stock with him");
    }

    [TestMethod]
    public void ThePickNeverTakesAToolOfWeight0AndAWeightAloneAlwaysWins()
    {
        ushort[] words = [0x1996, 0, 0x332c, 0, 0xffdc, 0, 0, 0xb31a, 0];
        for (var draw = 0; draw <= ushort.MaxValue; draw += 7)
        {
            var picked = ToolmakerRules.Pick(words, (ushort)draw);
            ((int)words[picked])
                .Should()
                .NotBe(0, because: $"the draw {draw} picked the index {picked}, a weight of 0");
        }

        ushort[] alone = [0, 0, 0, 0, 0, 0x7fee, 0, 0, 0];
        for (var draw = 0; draw <= ushort.MaxValue; draw += 11)
        {
            ToolmakerRules.Pick(alone, (ushort)draw).Should().Be(5, because: $"the draw {draw}");
        }
    }

    // With every weight 0 the pick is the draw alone, draw * 9 >> 16 (0x432f15 onward, docs/rules/toolmaking.md). This test pins the formula as the
    // rule note records it, over made-up draws that sit at its boundaries, so each expected index is the formula's and no emulator run's. The
    // emulator runs confirm the formula: ToolmakerWalkTests plays the scenarios toolmaker-default, toolmaker-saw-alone, and toolmaker-all-zero of
    // toolmaker-walks.txt through the engine, and each tool the original picked there is the tool the engine picks, the all-zero scenario's
    // from the draw alone. 7281 * 9 = 65529 is just under 65536, 7282 * 9 = 65538 just over, 32768 * 9 is 4.5 times 65536.
    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(7281, 0)]
    [DataRow(7282, 1)]
    [DataRow(14563, 1)]
    [DataRow(14564, 2)]
    [DataRow(32768, 4)]
    [DataRow(58254, 7)]
    [DataRow(58255, 8)]
    [DataRow(65535, 8)]
    public void WithEveryWeight0ThePickIsTheDrawTimesNineOver65536(int draw, int expected) =>
        ToolmakerRules.Pick(new ushort[9], (ushort)draw).Should().Be(expected, because: $"the draw {draw}");

    // The weights 32 at the index 2 and 48 at the index 5 sum to 80, which is 5 after the shift by 4; the point is 5 * draw >> 16, and the
    // running sums are 2 (index 2) and 5 (index 5) after the shift. A point below 2 stops at the index 2, a point of 2 to 4 at the index 5.
    // 26214 * 5 = 131070 is a point of 1, 26215 * 5 = 131075 a point of 2. As with the test above, the expected indexes are the formula's as the
    // rule note records it, and the scenarios toolmaker-default and toolmaker-saw-alone of toolmaker-walks.txt confirm the weighted pick against
    // the original's picks.
    [TestMethod]
    [DataRow(0, 2)]
    [DataRow(26214, 2)]
    [DataRow(26215, 5)]
    [DataRow(65535, 5)]
    public void WithWeightsTheDrawTakesAPointOnTheLineOfTheWeightsAndNeverStopsAtAWeightOf0(int draw, int expected)
    {
        ushort[] words = [0, 0, 32, 0, 0, 48, 0, 0, 0];

        var picked = ToolmakerRules.Pick(words, (ushort)draw);

        picked.Should().Be(expected, because: $"the draw {draw}");
        ((int)words[picked]).Should().NotBe(0, because: "a tool of weight 0 is never picked");
    }
}
