using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;
using static OpenSettlers.Application.Testing.HutBench;
using static OpenSettlers.Tests.HutRegistry;

namespace OpenSettlers.Tests;

// The miner's cycle and the mine's handler (docs/rules/mining.md) on made-up tables and a fixed random sequence, with no install: the mine
// stands at 4,4 with its flag at 5,5 (the layout of HutBench), the miner is inside, and the deposits lie where the entries of the spiral name
// them. Each turn the clock moves on by more than any stretch takes, so a turn runs the stretches that follow each other without a wait. The
// original's values are in MineWorkTests.
[TestClass]
public sealed class MinerTests
{
    const int Turn = 0x1000;

    // The draws: the first words of a wait (a draw whose low three bits are 0 checks the food) and of a try (bits 2 to 6 name the entry).
    const ushort NoFoodCheck = 1;
    const ushort FoodCheck = 0;

    // The entries the tries name: the entry 1 and the entry 2 of the spiral.
    const ushort FirstEntry = 1 << 2;
    const ushort SecondEntry = 2 << 2;

    // The made-up ranks the four mines' food requests start from (the high bytes of the settings' words).
    static readonly (BuildingType Type, DistributionSetting Setting, byte Rank)[] FoodRanks =
    [
        (BuildingType.GraniteMine, DistributionSetting.GraniteMineFood, 0x40),
        (BuildingType.CoalMine, DistributionSetting.CoalMineFood, 0x60),
        (BuildingType.IronMine, DistributionSetting.IronMineFood, 0x90),
        (BuildingType.GoldMine, DistributionSetting.GoldMineFood, 0xc0),
    ];

    sealed class Rig
    {
        public required BehaviourBench Bench { get; init; }

        public required ActivityRegistry Registry { get; init; }

        public required MinerRules Rules { get; init; }

        public required Building Mine { get; init; }

        public required Settler Miner { get; init; }

        public required int Slot { get; init; }
    }

    static Rig Build(BuildingType type, params ushort[] draws)
    {
        var bench = new BehaviourBench(ConstructionTables.Tables(), draws);
        var flag = bench.Flags.Add(HutX + 1, HutY + 1);
        var mine = new Building(type, HutX, HutY, flag) { WorkerInside = true };
        var slot = bench.Buildings.Add(mine);
        bench.Map.At(HutX, HutY).LinkTo(slot);
        bench.Map.At(HutX, HutY).Object = MapObject.Hut;
        bench.Map.At(HutX + 1, HutY + 1).LinkTo(flag);
        var walkHome = new WalkHomeBehavior(
            bench.Movement,
            bench.Buildings,
            bench.Flags,
            bench.Roads,
            bench.History,
            bench.Draws,
            (_, _) => -1
        );
        Action<int, int, Good> layGood = (_, _, _) => { };
        var hut = new HutWork(
            bench.Movement,
            bench.Settlers,
            bench.Flags,
            bench.History,
            bench.Draws,
            walkHome,
            layGood,
            () => false
        );
        var defaults = FoodRanks.ToDictionary(entry => entry.Setting, entry => (ushort)(entry.Rank << 8));
        var parts = new JobParts
        {
            Movement = bench.Movement,
            Settings = new DistributionSettings(defaults),
            Buildings = bench.Buildings,
            Flags = bench.Flags,
            History = bench.History,
            Draws = bench.Draws,
            LayGood = layGood,
            Hut = hut,
        };
        var registry = Registry(bench, hut, parts, new Causes(bench.History, bench.Buildings, walkHome));
        var rules = JobModules.Build(parts).OfType<MinerRules>().Single();
        var miner = new Settler(new Miner(), 0, HutX, HutY, 0, new Mines { Phase = 0 });

        return new Rig
        {
            Bench = bench,
            Registry = registry,
            Rules = rules,
            Mine = mine,
            Miner = miner,
            Slot = bench.Place(miner),
        };
    }

    static void Run(Rig rig, int turns)
    {
        for (var turn = 0; turn < turns; turn++)
        {
            rig.Bench.Clock += Turn;
            rig.Registry.Handle(rig.Slot, rig.Miner);
        }
    }

    static Mines Work(Rig rig) => (Mines)rig.Miner.Activity;

    static (int X, int Y) NodeOfEntry(Rig rig, int entry) => JobSearch.NodeAt(rig.Bench.Map, entry, HutX, HutY);

    static void Lay(Rig rig, int entry, int type, int amount)
    {
        var (x, y) = NodeOfEntry(rig, entry);
        rig.Bench.Map.At(x, y).DepositType = type;
        rig.Bench.Map.At(x, y).DepositAmount = amount;
    }

    static int CoalType(Rig rig) => rig.Bench.Tables.DiggingOf(BuildingType.CoalMine)!.Deposit;

    static Good CoalGood(Rig rig) => rig.Bench.Tables.DiggingOf(BuildingType.CoalMine)!.Yields;

    static int Reports(Rig rig) => rig.Bench.History.Events.All.Count(e => e.Type == EventType.MineEmpty);

    [TestMethod]
    public void AFedMinerEatsStandsAtThePitHeadDigsAUnitAndStepsOutWithTheGood()
    {
        var rig = Build(BuildingType.CoalMine, FoodCheck, FirstEntry);
        rig.Mine.SetFill(FillCounter.Low, 0x10);
        Lay(rig, 1, CoalType(rig), 2);

        Run(rig, 1);

        Assert.AreEqual(
            (3, 0, true),
            (Work(rig).Phase, rig.Mine.FillLow, Work(rig).Held),
            "the food is eaten and he stands"
        );

        Run(rig, 1);
        var (x, y) = NodeOfEntry(rig, 1);

        Assert.AreEqual(1, rig.Bench.Map.At(x, y).DepositAmount, "the try took one unit off the deposit");
        Assert.AreEqual(CoalGood(rig), Work(rig).Dug, "the good of the mine is his load");
        Assert.AreEqual(9, Work(rig).Phase, "he has come up");

        Run(rig, 1);

        var step = (WaitsOutStep)rig.Miner.Activity;
        Assert.AreEqual(CoalGood(rig), ((PutsDownGood)step.Then).Good, "he steps out with the good");
        Assert.AreEqual((HutX + 1, HutY + 1), (rig.Miner.X, rig.Miner.Y), "onto the mine's flag");
        Assert.AreEqual((ushort)1, rig.Mine.Progress, "the cycle that brought a good puts a 1 in the history word");
    }

    [TestMethod]
    public void ADrawWhoseLowThreeBitsAreNotZeroSkipsTheFoodCheck()
    {
        var rig = Build(BuildingType.CoalMine, NoFoodCheck);
        rig.Mine.SetFill(FillCounter.Low, 0x10);

        Run(rig, 1);

        Assert.AreEqual((3, 0x10), (Work(rig).Phase, rig.Mine.FillLow), "he stands without eating");
    }

    [TestMethod]
    public void AMinerWithNoFoodWaitsAtTheCheckWithoutDrawingAndGoesOnWhenFoodComes()
    {
        var rig = Build(BuildingType.CoalMine, FoodCheck);

        Run(rig, 3);

        Assert.AreEqual(
            (1, true, 1),
            (Work(rig).Phase, Work(rig).Held, rig.Bench.Draws.Taken),
            "he waits, holding his node"
        );
        Assert.AreEqual(0x62, rig.Miner.Frame, "in the frame of the hungry wait");

        rig.Mine.SetFill(FillCounter.Low, 0x10);
        Run(rig, 1);

        Assert.AreEqual((3, 0), (Work(rig).Phase, rig.Mine.FillLow), "the food that comes is eaten");
    }

    [TestMethod]
    public void ATryThatMissesLetsTheNextTryDrawAndThreeMissesBringUpNothing()
    {
        var rig = Build(BuildingType.CoalMine, NoFoodCheck, FirstEntry, FirstEntry, FirstEntry);
        Lay(rig, 1, CoalType(rig) + 1, 3);

        Run(rig, 2);

        Assert.AreEqual(4, rig.Bench.Draws.Taken, "the wait and the three tries each drew once");
        Assert.AreEqual((9, true), (Work(rig).Phase, Work(rig).Dug.IsNone), "a deposit of another type is no hit");

        Run(rig, 1);

        Assert.AreEqual((0, false), (Work(rig).Phase, Work(rig).Held), "he waits again at once, with nothing to carry");
        Assert.AreEqual((ushort)0, rig.Mine.Progress, "the history word takes a 0");
    }

    [TestMethod]
    public void AHitOnTheSecondTryEndsTheTriesAndTakingTheLastUnitLeavesNoDeposit()
    {
        var rig = Build(BuildingType.CoalMine, NoFoodCheck, FirstEntry, SecondEntry);
        Lay(rig, 2, CoalType(rig), 1);

        Run(rig, 2);

        var (x, y) = NodeOfEntry(rig, 2);
        Assert.AreEqual(3, rig.Bench.Draws.Taken, "the third try is not made");
        Assert.AreEqual(
            (0, 0),
            (rig.Bench.Map.At(x, y).DepositAmount, rig.Bench.Map.At(x, y).DepositType),
            "no type stays"
        );
        Assert.AreEqual(CoalGood(rig), Work(rig).Dug);
    }

    [TestMethod]
    public void ATryRefusesANodeUnderAFlagEvenWithTheMinesDeposit()
    {
        var rig = Build(BuildingType.CoalMine, NoFoodCheck, FirstEntry, FirstEntry, FirstEntry);
        Lay(rig, 1, CoalType(rig), 3);
        var (x, y) = NodeOfEntry(rig, 1);
        rig.Bench.Map.At(x, y).Object = MapObject.Flag;

        Run(rig, 2);

        Assert.AreEqual((3, true), (rig.Bench.Map.At(x, y).DepositAmount, Work(rig).Dug.IsNone));
    }

    [TestMethod]
    public void AMineGoneFifteenCyclesWithoutAGoodReportsEmptyOnceAndTheWordShiftsOutTheBit()
    {
        var rig = Build(
            BuildingType.CoalMine,
            NoFoodCheck,
            FirstEntry,
            FirstEntry,
            FirstEntry,
            NoFoodCheck,
            FirstEntry,
            FirstEntry,
            FirstEntry
        );
        rig.Mine.Progress = 0x8000;

        Run(rig, 3);

        Assert.AreEqual((1, (ushort)0), (Reports(rig), rig.Mine.Progress), "the word held only the bit 15 cycles back");

        Run(rig, 3);

        Assert.AreEqual(1, Reports(rig), "the next empty cycle reports nothing: the bit is gone");
    }

    [TestMethod]
    public void TheMinesHandlerKeepsTheRankOfItsFoodRequestFromTheSettingOfItsTypeShiftedByTheFoodHeld()
    {
        foreach (var (type, _, rank) in FoodRanks)
        {
            var rig = Build(type);
            var flag = rig.Bench.Flags[rig.Mine.Flag];

            rig.Rules.Turn(rig.Mine);
            Assert.AreEqual(rank, flag.RequestOf(RequestWord.First).Rank, $"{type.Name}: no food held");

            rig.Mine.SetFill(FillCounter.Low, 0x11);
            rig.Rules.Turn(rig.Mine);
            Assert.AreEqual(
                rank >> 2,
                flag.RequestOf(RequestWord.First).Rank,
                $"{type.Name}: one on site, one on the way"
            );

            rig.Mine.SetFill(FillCounter.Low, 0x44);
            rig.Rules.Turn(rig.Mine);
            Assert.AreEqual(0, flag.RequestOf(RequestWord.First).Rank, $"{type.Name}: eight held ask for no more");
        }
    }

    [TestMethod]
    public void AMineWithNoWorkerInsideLeavesItsRequestAlone()
    {
        var rig = Build(BuildingType.CoalMine);
        rig.Mine.WorkerInside = false;

        rig.Rules.Turn(rig.Mine);

        Assert.AreEqual(0, rig.Bench.Flags[rig.Mine.Flag].RequestOf(RequestWord.First).Rank);
    }

    [TestMethod]
    public void TheGoldCountOfTheMapDoesNotFollowADig()
    {
        var rig = Build(BuildingType.GoldMine, NoFoodCheck, FirstEntry);
        var gold = rig.Bench.Tables.DiggingOf(BuildingType.GoldMine)!;
        Lay(rig, 1, gold.Deposit, 3);
        rig.Bench.Map.Resource1Total = 956;

        Run(rig, 3);

        var (x, y) = NodeOfEntry(rig, 1);
        Assert.AreEqual((2, 956), (rig.Bench.Map.At(x, y).DepositAmount, rig.Bench.Map.Resource1Total));
    }
}
