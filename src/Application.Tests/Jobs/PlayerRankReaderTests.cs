using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static OpenSettlers.Application.Testing.HutBench;

namespace OpenSettlers.Tests.Jobs;

// The rules that keep the rank of a building's request read the distribution words of the building's own player (docs/rules/distribution.md).
// Each player of the four has its own start rank for every setting (RankOf), so a rule that reads another player's table, such as player 0's,
// writes another rank. A building of player 1 stands at 4,4 with its flag at 5,5 and its worker inside, and no good is held.
[TestClass]
public sealed class PlayerRankReaderTests
{
    // The start rank every setting of the player has: 0x20, 0x50, 0x80, and 0xb0.
    static byte RankOf(int player) => (byte)(0x20 + (0x30 * player));

    sealed class Rig
    {
        public required BehaviourBench Bench { get; init; }

        public required JobParts Parts { get; init; }

        public required Building Building { get; init; }
    }

    static Rig Build(BuildingType type, int player, IReadOnlyList<DistributionSettings>? settings = null)
    {
        var bench = new BehaviourBench(ConstructionTables.Tables(), 0, 0);
        var flag = bench.Flags.Add(HutX + 1, HutY + 1);
        var building = new Building(type, HutX, HutY, flag) { WorkerInside = true, Player = player };
        var slot = bench.Buildings.Add(building);
        bench.Map.At(HutX, HutY).LinkTo(slot);
        bench.Map.At(HutX, HutY).Object = MapObject.Hut;
        bench.Map.At(HutX + 1, HutY + 1).LinkTo(flag);
        var walkHome = new WalkHomeBehavior(
            bench.Movement,
            bench.Storages,
            bench.Flags,
            bench.Roads,
            bench.History,
            bench.Draws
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
        var parts = new JobParts
        {
            Movement = bench.Movement,
            Settings = [.. settings ?? Enumerable.Range(0, Territory.Players).Select(Words)],
            Buildings = bench.Buildings,
            Flags = bench.Flags,
            History = bench.History,
            Draws = bench.Draws,
            LayGood = layGood,
            Hut = hut,
        };

        return new Rig
        {
            Bench = bench,
            Parts = parts,
            Building = building,
        };
    }

    // The words of one player: every setting at the player's start rank.
    static DistributionSettings Words(int player) =>
        new(DistributionSetting.All.ToDictionary(entry => entry.Setting, _ => (ushort)(RankOf(player) << 8)));

    static T Rules<T>(Rig rig)
        where T : JobRules => JobModules.Build(rig.Parts).OfType<T>().Single();

    static int Rank(Rig rig, Good good) =>
        rig.Bench.Flags[rig.Building.Flag].RequestOf(rig.Bench.Tables.ClassOfGood(good)!.Value.Word).Rank;

    [TestMethod]
    public void AMinesFoodRankStartsFromTheFoodSettingOfItsOwnPlayer()
    {
        var rig = Build(BuildingType.CoalMine, 1);

        Rules<MinerRules>(rig).Turn(rig.Building);

        rig.Bench.Flags[rig.Building.Flag].RequestOf(RequestWord.First).Rank.Should().Be(RankOf(1));
    }

    [TestMethod]
    public void AMillsGrainRankStartsFromTheGrainSettingOfItsOwnPlayer()
    {
        var rig = Build(BuildingType.Mill, 1);

        Rules<MillerRules>(rig).Turn(rig.Building);

        Rank(rig, Good.Grain).Should().Be(RankOf(1));
    }

    [TestMethod]
    public void APigFarmsGrainRankStartsFromTheGrainSettingOfItsOwnPlayer()
    {
        var rig = Build(BuildingType.PigFarm, 1);

        Rules<PigFarmerRules>(rig).Turn(rig.Building);

        Rank(rig, Good.Grain).Should().Be(RankOf(1));
    }

    [TestMethod]
    public void AToolmakersPlankAndIronRanksStartFromTheSettingsOfItsOwnPlayer()
    {
        var rig = Build(BuildingType.Toolmaker, 1);

        Rules<ToolmakerRules>(rig).Turn(rig.Building);

        Rank(rig, Good.Plank).Should().Be(RankOf(1));
        Rank(rig, Good.Iron).Should().Be(RankOf(1));
    }

    [TestMethod]
    public void ABoatBuildersPlankRankStartsFromTheSettingOfItsOwnPlayer()
    {
        var rig = Build(BuildingType.BoatBuilder, 1);

        Rules<BoatBuilderRules>(rig).Turn(rig.Building);

        Rank(rig, Good.Plank).Should().Be(RankOf(1));
    }

    // Bit 1 of the player byte +0x163 (the emergency program's plank shortage) sets the rank to 0 (0x42e4a4). The recording holds the flag's
    // request words of the emulator's boat builder while the bit is set (pass 428) and after it is clear again (pass 626).
    [TestMethod]
    public void ABoatBuilderUnderAPlankEmergencyAsksWithRankZero()
    {
        var recorded = EmulatorFixture
            .Load("boat-builder-emergency.txt")
            .Single()
            .Lines.ToDictionary(line => line["pass"], line => Convert.ToByte(line["req"][2..4], 16));
        var rig = Build(BuildingType.BoatBuilder, 1);
        var players = TestPlayers.Blocks(false);
        players.Emergency(1).PlankShortage = true;
        var rules = JobModules.Build(rig.Parts with { Players = players }).OfType<BoatBuilderRules>().Single();
        rig.Bench.Flags[rig.Building.Flag].RankRequest(RequestWord.First, 0x40);

        rules.Turn(rig.Building);

        Rank(rig, Good.Plank).Should().Be(recorded["428"]);

        players.Emergency(1).PlankShortage = false;
        rules.Turn(rig.Building);

        recorded["626"].Should().NotBe(recorded["428"]);
        Rank(rig, Good.Plank).Should().Be(RankOf(1));
    }

    // A failed worker request leaves the generation counter at 0xffff (0x42c720, 0x42c75d), so bit 6 holds and the handler keeps both ranks.
    [TestMethod]
    public void AToolmakerWhoseRequestForAWorkerFailedKeepsBothRanks()
    {
        var rig = Build(BuildingType.Toolmaker, 1);
        rig.Building.WorkerInside = false;
        rig.Building.RequestFailed = true;

        Rules<ToolmakerRules>(rig).Turn(rig.Building);

        (Rank(rig, Good.Plank), Rank(rig, Good.Iron)).Should().Be((RankOf(1), RankOf(1)));
    }

    public static IEnumerable<object[]> RecordedToolmakers =>
        EmulatorFixture
            .Load("emergency-program.txt")
            .Where(scenario => scenario.Name.StartsWith("toolmaker-", StringComparison.Ordinal))
            .Select(scenario => new object[] { scenario.Name });

    static int Hex(string word) => int.Parse(word, System.Globalization.NumberStyles.HexNumber);

    // The scenarios of the emulator verb toolmaker (0x42e522; emergency-program.txt): the handler's turn of a toolmaker of a person (player 0) with the
    // player's flags and words, which leaves the flag's two ranks as the recording does. A plank emergency (0x42e59d) sets the plank rank to 0 and
    // leaves the iron rank; a toolmaker whose request for a worker failed keeps its ranks, as a mill's does.
    [TestMethod]
    [DynamicData(nameof(RecordedToolmakers))]
    public void AToolmakersTurnLeavesTheRanksOfItsFlagAsTheOriginalDoes(string name)
    {
        var scenario = EmulatorFixture.Load("emergency-program.txt").Single(entry => entry.Name == name);
        var parts = scenario.Command.Split(':');
        var block = parts[1].Split('/');
        var flags = Hex(block[1]);
        var words = block[6].Split(',').Select(Hex).ToArray();
        var item = Convert.FromHexString(parts[2]);
        var settings = new DistributionSettings(
            new Dictionary<DistributionSetting, ushort>
            {
                [DistributionSetting.ToolmakerPlanks] = (ushort)words[2],
                [DistributionSetting.ToolmakerIron] = (ushort)(words.Length > 3 ? words[3] : 0),
            }
        );
        var rig = Build(BuildingType.Toolmaker, 0, [.. Enumerable.Repeat(settings, Territory.Players)]);
        var players = TestPlayers.Blocks(false);
        var state = players.Emergency(0);
        state.Arm(0, 0);
        state.PlankShortage = (flags & 2) != 0;
        state.StoneShortage = (flags & 4) != 0;
        state.Restricted = (flags & 0x40) != 0;
        rig.Building.WorkerInside = (item[5] & 0x40) != 0;
        rig.Building.RequestFailed = (item[5] & 4) != 0 || (parts.Length > 4 && parts[4] == "fail");
        var rules = JobModules.Build(rig.Parts with { Players = players }).OfType<ToolmakerRules>().Single();

        rules.Turn(rig.Building);

        var flag = Convert.FromHexString(scenario.Lines.Single()["flag"]);
        (Rank(rig, Good.Plank), Rank(rig, Good.Iron))
            .Should()
            .Be((flag[1], flag[3]), because: "the ranks of the plank and the iron request");
    }

    [TestMethod]
    public void AToolmakersPickFollowsTheToolWeightsOfThePlayerItMakesTheToolFor()
    {
        // Player 0 weighs only the hatchet and player 1 only the pliers: a weight alone always wins the pick.
        var settings = Enumerable
            .Range(0, Territory.Players)
            .Select(player => new DistributionSettings(
                new Dictionary<DistributionSetting, ushort>
                {
                    [player == 0 ? DistributionSetting.HatchetWeight : DistributionSetting.PliersWeight] = 0x4000,
                }
            ))
            .ToList();
        var rig = Build(BuildingType.Toolmaker, 1, settings);
        var rules = Rules<ToolmakerRules>(rig);

        rules.PickTool(1).Should().Be(Good.Pliers);
        rules.PickTool(0).Should().Be(Good.Hatchet);
    }

    [TestMethod]
    public void AToolmakersWorkOfPlayer1EndsWithTheToolPlayer1WeighsAlone()
    {
        var settings = Enumerable
            .Range(0, Territory.Players)
            .Select(player => new DistributionSettings(
                new Dictionary<DistributionSetting, ushort>
                {
                    [player == 0 ? DistributionSetting.HatchetWeight : DistributionSetting.PliersWeight] = 0x4000,
                }
            ))
            .ToList();
        var rig = Build(BuildingType.Toolmaker, 1, settings);
        var registry = new ActivityRegistry();
        foreach (var rules in JobModules.Build(rig.Parts))
        {
            rules.Register(registry);
        }

        // The last stroke of the work: its timer has run out, so the next handling picks the tool.
        var worker = new Settler(
            new Toolmaker(),
            1,
            HutX,
            HutY,
            (ushort)(rig.Bench.Clock - 1),
            new MakesTools { Stroke = 3 }
        );
        worker.Timer = 0;
        var slot = rig.Bench.Place(worker);

        registry.Handle(slot, worker);

        var carried = worker.Activity switch
        {
            StepsOutWithGood stepsOut => stepsOut.Good,
            WaitsOutStep { Then: PutsDownGood put } => put.Good,
            _ => throw new InvalidOperationException($"the worker is {worker.Activity}"),
        };
        carried.Should().Be(Good.Pliers);
    }
}
