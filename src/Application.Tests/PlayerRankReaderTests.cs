using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;
using static OpenSettlers.Application.Testing.HutBench;

namespace OpenSettlers.Tests;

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

    // 0x42e59d: a plank emergency of the player's emergency program sets the toolmaker's plank rank to 0; the iron rank stays.
    [TestMethod]
    public void AToolmakersPlankRankIsZeroInAPlankEmergencyOfItsPlayer()
    {
        var rig = Build(BuildingType.Toolmaker, 1);
        var players = TestPlayers.Blocks(false);
        players.Emergency(1).Arm(7, 2);
        var parts = rig.Parts with { Players = players };
        var rules = JobModules.Build(parts).OfType<ToolmakerRules>().Single();

        rules.Turn(rig.Building);
        Rank(rig, Good.Plank).Should().Be(RankOf(1), because: "no emergency");

        players.Emergency(1).PlankShortage = true;
        rules.Turn(rig.Building);

        Rank(rig, Good.Plank).Should().Be(0);
        Rank(rig, Good.Iron).Should().Be(RankOf(1));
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
