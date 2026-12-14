using System;
using System.Collections.Generic;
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

    static Rig Build(BuildingType type, params ushort[] draws) => BuildFor(null, type, draws);

    // The rig with the player blocks of a game, whose player 1 is the mine's (a computer player where the blocks name one), and a removal.
    static Rig BuildFor(PlayerBlocks? players, BuildingType type, params ushort[] draws) =>
        BuildForPlayer(players, 1, type, draws);

    // The same with the mine of the player given: a person's mine is player 0's, a computer player's player 1's.
    static Rig BuildForPlayer(PlayerBlocks? players, int player, BuildingType type, params ushort[] draws)
    {
        var bench = new BehaviourBench(ConstructionTables.Tables(), draws);
        if (players is not null)
        {
            bench.RaiseAndOwn();
        }

        var flag = bench.Flags.Add(HutX + 1, HutY + 1);
        var mine = new Building(type, HutX, HutY, flag) { WorkerInside = true, Player = players is null ? 0 : player };
        mine.MineHistory = MineHistory.FromWord(mine.Progress);
        var slot = bench.Buildings.Add(mine);
        bench.Map.At(HutX, HutY).LinkTo(slot);
        bench.Map.At(HutX, HutY).Object = MapObject.Hut;
        bench.Map.At(HutX + 1, HutY + 1).LinkTo(flag);
        var walkHome = new WalkHomeBehavior(
            bench.Movement,
            bench.Storages,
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
            Settings = [new DistributionSettings(defaults)],
            Buildings = bench.Buildings,
            Flags = bench.Flags,
            History = bench.History,
            Draws = bench.Draws,
            LayGood = layGood,
            Hut = hut,
            Players = players,
            Removal = players is null
                ? null
                : new Removal(
                    bench.Movement,
                    bench.Settlers,
                    bench.Buildings,
                    bench.Flags,
                    bench.Roads,
                    bench.History,
                    new NoCarriers(),
                    new CodePriorities(),
                    _ => { },
                    _ => true,
                    _ => { },
                    players: players
                ),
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

        (((int, int, bool))((Work(rig).Phase, rig.Mine.FillLow, Work(rig).Held)))
            .Should()
            .Be((3, 0, true), because: "the food is eaten and he stands");

        Run(rig, 1);
        var (x, y) = NodeOfEntry(rig, 1);

        rig.Bench.Map.At(x, y).DepositAmount.Should().Be(1, because: "the try took one unit off the deposit");
        Work(rig).Dug.Should().Be(CoalGood(rig), because: "the good of the mine is his load");
        Work(rig).Phase.Should().Be(9, because: "he has come up");

        Run(rig, 1);

        var step = (WaitsOutStep)rig.Miner.Activity;
        ((PutsDownGood)step.Then).Good.Should().Be(CoalGood(rig), because: "he steps out with the good");
        (((int, int))((rig.Miner.X, rig.Miner.Y))).Should().Be((HutX + 1, HutY + 1), because: "onto the mine's flag");
        rig.Mine.MineHistory.Word.Should()
            .Be((ushort)1, because: "the cycle that brought a good puts a 1 in the history word");
    }

    [TestMethod]
    public void ADrawWhoseLowThreeBitsAreNotZeroSkipsTheFoodCheck()
    {
        var rig = Build(BuildingType.CoalMine, NoFoodCheck);
        rig.Mine.SetFill(FillCounter.Low, 0x10);

        Run(rig, 1);

        (((int, int))((Work(rig).Phase, rig.Mine.FillLow))).Should().Be((3, 0x10), because: "he stands without eating");
    }

    [TestMethod]
    public void AMinerWithNoFoodWaitsAtTheCheckWithoutDrawingAndGoesOnWhenFoodComes()
    {
        var rig = Build(BuildingType.CoalMine, FoodCheck);

        Run(rig, 3);

        (((int, bool, int))((Work(rig).Phase, Work(rig).Held, rig.Bench.Draws.Taken)))
            .Should()
            .Be((1, true, 1), because: "he waits, holding his node");
        rig.Miner.Frame.Should().Be(0x62, because: "in the frame of the hungry wait");

        rig.Mine.SetFill(FillCounter.Low, 0x10);
        Run(rig, 1);

        (((int, int))((Work(rig).Phase, rig.Mine.FillLow)))
            .Should()
            .Be((3, 0), because: "the food that comes is eaten");
    }

    [TestMethod]
    public void ATryThatMissesLetsTheNextTryDrawAndThreeMissesBringUpNothing()
    {
        var rig = Build(BuildingType.CoalMine, NoFoodCheck, FirstEntry, FirstEntry, FirstEntry);
        Lay(rig, 1, CoalType(rig) + 1, 3);

        Run(rig, 2);

        rig.Bench.Draws.Taken.Should().Be(4, because: "the wait and the three tries each drew once");
        (((int, bool))((Work(rig).Phase, Work(rig).Dug.IsNone)))
            .Should()
            .Be((9, true), because: "a deposit of another type is no hit");

        Run(rig, 1);

        (((int, bool))((Work(rig).Phase, Work(rig).Held)))
            .Should()
            .Be((0, false), because: "he waits again at once, with nothing to carry");
        rig.Mine.MineHistory.Word.Should().Be((ushort)0, because: "the history word takes a 0");
    }

    [TestMethod]
    public void AHitOnTheSecondTryEndsTheTriesAndTakingTheLastUnitLeavesNoDeposit()
    {
        var rig = Build(BuildingType.CoalMine, NoFoodCheck, FirstEntry, SecondEntry);
        Lay(rig, 2, CoalType(rig), 1);

        Run(rig, 2);

        var (x, y) = NodeOfEntry(rig, 2);
        rig.Bench.Draws.Taken.Should().Be(3, because: "the third try is not made");
        (((int, int))((rig.Bench.Map.At(x, y).DepositAmount, rig.Bench.Map.At(x, y).DepositType)))
            .Should()
            .Be((0, 0), because: "no type stays");
        Work(rig).Dug.Should().Be(CoalGood(rig));
    }

    [TestMethod]
    public void ATryRefusesANodeUnderAFlagEvenWithTheMinesDeposit()
    {
        var rig = Build(BuildingType.CoalMine, NoFoodCheck, FirstEntry, FirstEntry, FirstEntry);
        Lay(rig, 1, CoalType(rig), 3);
        var (x, y) = NodeOfEntry(rig, 1);
        rig.Bench.Map.At(x, y).Object = MapObject.Flag;

        Run(rig, 2);

        (((int, bool))((rig.Bench.Map.At(x, y).DepositAmount, Work(rig).Dug.IsNone))).Should().Be((3, true));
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
        rig.Mine.MineHistory = MineHistory.FromWord(0x8000);

        Run(rig, 3);

        (((int, ushort))((Reports(rig), rig.Mine.MineHistory.Word)))
            .Should()
            .Be((1, (ushort)0), because: "the word held only the bit 15 cycles back");

        Run(rig, 3);

        Reports(rig).Should().Be(1, because: "the next empty cycle reports nothing: the bit is gone");
    }

    // 0x4346ef: the stretch that finds the word at 0x8000 takes a computer player's mine down, and the same stretch of a person's mine takes none.
    // The scenarios of the emulator verb mineempty (emergency-program.txt), the stretch 9 (0x43463a) of a miner of a mine of a person (player 0) or
    // of a computer player (player 1, as the engine has none as player 0): the mine's word, whether the mine is reported empty and taken down, and,
    // where the take-down sent the miner home or the timer carried so that the turn ends, the miner's frame, timer, and mode. The recording skips the
    // take-down, so it does not show what the take-down does to the worker; where the turn goes on in the original (end=next) the engine runs the
    // next stretch too, except after a take-down (docs/rules/mining.md). The second party's block (byte 2 bit 7 without a computer player) has no
    // engine player.
    [TestMethod]
    [DynamicData(nameof(RecordedMines))]
    public void TheEmptyMineStretchLeavesTheMineTheMinerAndTheCallsAsTheOriginalDoes(string name)
    {
        var scenario = EmulatorFixture.Load("emergency-program.txt").Single(entry => entry.Name == name);
        var parts = scenario.Command.Split(':');
        var computer = Hex(parts[1].Split(';')[parts[1].Split(';').Length - 1].Split('/')[0]) == 0xc0;
        var rig = BuildForPlayer(
            TestPlayers.Blocks(computer),
            computer ? 1 : 0,
            MineOfCode(Hex(parts[2])),
            NoFoodCheck,
            NoFoodCheck,
            NoFoodCheck,
            NoFoodCheck
        );
        rig.Mine.MineHistory = MineHistory.FromWord((ushort)Hex(parts[4]));
        // The timer the stretch starts from after the turn's time check: one that carries on the addition of 0x180, or one that does not.
        var timer = parts.Length > 5 ? Hex(parts[5]) : 0;
        var carries = timer + 0x180 > 0xffff;
        const int Elapsed = 0xff80;
        var before = (ushort)(carries ? 0xff00 : 0xf000);
        rig.Bench.Clock = 0x2000;
        rig.Miner.Stamp = (ushort)(rig.Bench.Clock - Elapsed);
        rig.Miner.Timer = (ushort)(before + Elapsed);
        rig.Miner.Activity = new Mines { Phase = 9 };

        rig.Registry.Handle(rig.Slot, rig.Miner);

        var recorded = scenario.Lines.Single();
        var calls = recorded["calls"] == "-" ? [] : recorded["calls"].Split(',');
        ((int)rig.Mine.MineHistory.Word).Should().Be(Hex(recorded["word"]), because: "the mine's word");
        rig.Mine.IsDemolishing.Should().Be(calls.Any(call => call.StartsWith("rm=")), because: "the take-down");
        Reports(rig)
            .Should()
            .Be(calls.Any(call => call.StartsWith("msg=")) ? 1 : 0, because: "the report of the empty mine");
        var settler = Convert.FromHexString(recorded["settler"]);
        if (rig.Mine.IsDemolishing || carries)
        {
            rig.Miner.Frame.Should().Be(settler[1], because: "the frame of the loading");
            var written = settler[2] | (settler[3] << 8);
            ((ushort)(rig.Miner.Timer - before))
                .Should()
                .Be((ushort)(written - timer), because: "the time the stretch adds to the timer");
            if (!rig.Mine.IsDemolishing)
            {
                // The mode byte is the next stretch (0x43463d, the first instruction). A worker the take-down sent home has the activity of
                // the way home, whose mode the recording does not show (the verb skips the take-down).
                Work(rig).Phase.Should().Be(settler[11], because: "the mode byte, the next stretch");
            }
        }
    }

    public static IEnumerable<object[]> RecordedMines =>
        EmulatorFixture
            .Load("emergency-program.txt")
            .Where(scenario =>
                scenario.Name.StartsWith("mine-", StringComparison.Ordinal)
                && !scenario.Name.Contains("second-party", StringComparison.Ordinal)
            )
            .Select(scenario => new object[] { scenario.Name });

    static int Hex(string word) => int.Parse(word, System.Globalization.NumberStyles.HexNumber);

    // The type of the recorded mine: the codes 5 to 8 of the made-up catalog.
    static BuildingType MineOfCode(int code) =>
        ConstructionTables.Mines.Single(type => TestCatalog.CodeOf(type) == code);

    public static IEnumerable<object[]> RecordedGranites =>
        EmulatorFixture
            .Load("emergency-program.txt")
            .Where(scenario => scenario.Name.StartsWith("granite-", StringComparison.Ordinal))
            .Select(scenario => new object[] { scenario.Name });

    // The scenarios of the emulator verb granite (0x43dae0 to 0x43dbb9, emergency-program.txt): the start of a miner of a mine of the type of the player
    // given sets the stonecutter bit of that player's emergency flags for a granite mine only, whatever the program's state, and changes no other bit.
    [TestMethod]
    [DynamicData(nameof(RecordedGranites))]
    public void TheStartOfAMinerLeavesTheEmergencyFlagsOfEachPlayerAsTheOriginalDoes(string name)
    {
        var scenario = EmulatorFixture.Load("emergency-program.txt").Single(entry => entry.Name == name);
        var parts = scenario.Command.Split(':');
        var blocks = parts[1].Split(';');
        var player = Hex(parts[3]);
        var players = TestPlayers.Blocks(false);
        var rig = BuildForPlayer(players, player, MineOfCode(Hex(parts[2])), NoFoodCheck);
        for (var index = 0; index < Territory.Players; index++)
        {
            var flags =
                index < blocks.Length && blocks[index].Split('/') is { Length: > 1 } fields ? Hex(fields[1]) : 0;
            var state = players.Emergency(index);
            state.Over = (flags & 1) != 0;
            state.PlankShortage = (flags & 2) != 0;
            state.StoneShortage = (flags & 4) != 0;
            state.WoodcutterReady = (flags & 8) != 0;
            state.SawmillReady = (flags & 0x10) != 0;
            state.StonecutterReady = (flags & 0x20) != 0;
            state.Restricted = (flags & 0x40) != 0;
        }

        rig.Rules.Start(rig.Slot, rig.Miner, rig.Mine);

        var after = scenario.Lines.Single()["blocks"].Split(';').Select(block => Hex(block.Split('/')[1])).ToArray();
        var flagsAfter = Enumerable
            .Range(0, Territory.Players)
            .Select(index =>
            {
                var state = players.Emergency(index);

                return (state.Over ? 1 : 0)
                    | (state.PlankShortage ? 2 : 0)
                    | (state.StoneShortage ? 4 : 0)
                    | (state.WoodcutterReady ? 8 : 0)
                    | (state.SawmillReady ? 0x10 : 0)
                    | (state.StonecutterReady ? 0x20 : 0)
                    | (state.Restricted ? 0x40 : 0);
            })
            .ToArray();
        flagsAfter.Should().Equal(after, because: "the flags of the four players' emergency programs");
    }

    [TestMethod]
    public void TheMinesHandlerKeepsTheRankOfItsFoodRequestFromTheSettingOfItsTypeShiftedByTheFoodHeld()
    {
        foreach (var (type, _, rank) in FoodRanks)
        {
            var rig = Build(type);
            var flag = rig.Bench.Flags[rig.Mine.Flag];

            rig.Rules.Turn(rig.Mine);
            flag.RequestOf(RequestWord.First).Rank.Should().Be(rank, because: $"{type.Name}: no food held");

            rig.Mine.SetFill(FillCounter.Low, 0x11);
            rig.Rules.Turn(rig.Mine);
            ((int)flag.RequestOf(RequestWord.First).Rank)
                .Should()
                .Be(rank >> 2, because: $"{type.Name}: one on site, one on the way");

            rig.Mine.SetFill(FillCounter.Low, 0x44);
            rig.Rules.Turn(rig.Mine);
            ((int)flag.RequestOf(RequestWord.First).Rank)
                .Should()
                .Be(0, because: $"{type.Name}: eight held ask for no more");
        }
    }

    [TestMethod]
    public void AMineWithNoWorkerInsideLeavesItsRequestAlone()
    {
        var rig = Build(BuildingType.CoalMine);
        rig.Mine.WorkerInside = false;

        rig.Rules.Turn(rig.Mine);

        ((int)rig.Bench.Flags[rig.Mine.Flag].RequestOf(RequestWord.First).Rank).Should().Be(0);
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
        (((int, int))((rig.Bench.Map.At(x, y).DepositAmount, rig.Bench.Map.Resource1Total))).Should().Be((2, 956));
    }
}
