using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The branches of the building pass's turn of a site that the emergency program and the computer-only take-down add (0x42d4e9, 0x42d55f,
// 0x42d66d, 0x42d6b9, 0x42d7d6, 0x42d82d; docs/rules/emergency-program.md). The sites of a person are player 0's and those of a computer
// player player 1's, which is where the engine puts a computer player. The site-* and digger-* scenarios of emergency-program.txt, the output of
// the emulator verb sitepass, are replayed: each leaves the building, the flag's ranks, the worker requests, the take-down, and the generator as
// the recording does.
[TestClass]
public sealed class EmergencySitePassTests
{
    const string Recording = "emergency-program.txt";

    const int SiteFlag = 1;

    // The site's slot: slot 0 is the castle's in a game, and a first slot of 0 means none.
    const int SiteSlot = 2;

    readonly List<(Building Site, WorkerRequest Request)> _asked = [];

    // The game's generator as the draws: a draw steps it and returns its first word (IRandomDraws).
    sealed class GeneratorDraws(RandomGenerator start) : IRandomDraws
    {
        public RandomGenerator Generator { get; private set; } = start;

        public int Taken { get; private set; }

        public ushort Draw()
        {
            Taken++;
            Generator = Generator.Step();

            return Generator.W0;
        }
    }

    (BehaviourBench Bench, PlayerBlocks Players, SitePass Pass, Building Site) Build(
        bool computer,
        BuildingType type,
        ushort progress = 1,
        params ushort[] draws
    ) => BuildWith(computer, type, progress, SiteSlot, new BehaviourBench(draws), null, null, null);

    (BehaviourBench Bench, PlayerBlocks Players, SitePass Pass, Building Site) BuildWith(
        bool computer,
        BuildingType type,
        ushort progress,
        int slot,
        BehaviourBench bench,
        IRandomDraws? draws,
        RuleTables? tables,
        DistributionSettings? settings
    )
    {
        // The person of the tests is player 0 and the computer player player 1: the engine refuses a computer player 0.
        var player = computer ? 1 : 0;
        bench.RaiseAndOwn();
        bench.Flags.Add(4, 4);
        bench.Flags.Add(8, 6);
        bench.Flags[SiteFlag].AskFor(RequestWord.First, ConstructionTables.PlankClass);
        bench.Flags[SiteFlag].AskFor(RequestWord.Second, ConstructionTables.StoneClass);
        while (bench.Buildings.Count < slot)
        {
            bench.Buildings.Add(new Building(BuildingType.Farm, 1, 1, 1));
        }

        var site = new Building(type, 7, 5, SiteFlag, constructing: true)
        {
            Player = player,
            Progress = progress,
            Site = new BuildingSite
            {
                Planks = 7,
                Stones = 2,
                TargetHeight = 3,
            },
        };
        bench.Buildings.Add(site);
        tables ??= ConstructionTables.Tables();
        var players = TestPlayers.Blocks(computer);
        players.Emergency(player).Arm(7, 2);
        var removal = new Removal(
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
        );
        settings ??= new DistributionSettings(tables.DistributionDefaults);
        var modules = JobModules.Build(
            new JobParts
            {
                Movement = null!,
                Settings = null!,
                Buildings = null!,
                Flags = null!,
                History = null!,
                Draws = null!,
                LayGood = null!,
                Hut = null!,
            }
        );
        var pass = new SitePass(
            bench.Map,
            bench.Flags,
            tables,
            [settings, settings],
            modules,
            (building, request) =>
            {
                _asked.Add((building, request));
                if (_failRequests)
                {
                    building.RequestFailed = true;
                }
            },
            players,
            bench.Buildings,
            draws ?? bench.Draws,
            removal
        );

        return (bench, players, pass, site);
    }

    bool _failRequests;

    static int Rank(BehaviourBench bench, RequestWord word) => bench.Flags[SiteFlag].RequestOf(word).Rank;

    [TestMethod]
    public void APlankEmergencyTakesTheRankForPlanksFromEverySiteButTheFirstThree()
    {
        var (bench, players, pass, site) = Build(computer: false, BuildingType.Woodcutter);
        players.Emergency(site.Player).PlankShortage = true;

        pass.Turn(site);
        Rank(bench, RequestWord.First)
            .Should()
            .Be(0, because: "a person's site in a plank emergency asks for no plank");
        bench.Draws.Taken.Should().Be(0, because: "a person's site is never taken down");
        site.IsDemolishing.Should().BeFalse();

        players.Emergency(site.Player).FirstWoodcutter = SiteSlot;
        pass.Turn(site);
        Rank(bench, RequestWord.First)
            .Should()
            .Be(0x3e, because: "the first woodcutter's site asks as it does without the emergency");
    }

    [TestMethod]
    public void AComputerPlayersSiteInAPlankEmergencyGoesWhereTheDrawIsBelowTheComplementOfItsProgressShiftedBy5()
    {
        // progress 1: the complement 0xfffe shifted right by 5 is 0x7ff.
        var (_, players, pass, site) = Build(computer: true, BuildingType.Woodcutter, 1, 0x7fe);
        players.Emergency(site.Player).PlankShortage = true;

        pass.Turn(site);

        site.IsDemolishing.Should().BeTrue();
    }

    [TestMethod]
    public void AComputerPlayersSiteInAPlankEmergencyStaysWhereTheDrawIsNotBelowTheLimit()
    {
        var (bench, players, pass, site) = Build(computer: true, BuildingType.Woodcutter, 1, 0x7ff);
        players.Emergency(site.Player).PlankShortage = true;

        pass.Turn(site);

        site.IsDemolishing.Should().BeFalse();
        bench.Draws.Taken.Should().Be(1);
        Rank(bench, RequestWord.First).Should().Be(0);
    }

    [TestMethod]
    public void AComputerPlayersFirstSiteIsNotTakenDownInAPlankEmergency()
    {
        var (bench, players, pass, site) = Build(computer: true, BuildingType.Woodcutter, 1, 0);
        players.Emergency(site.Player).PlankShortage = true;
        players.Emergency(site.Player).FirstWoodcutter = SiteSlot;

        pass.Turn(site);

        site.IsDemolishing.Should().BeFalse();
        bench.Draws.Taken.Should().Be(0);
    }

    [TestMethod]
    public void AStoneEmergencyTakesOnlyTheFirstStonecuttersSiteOfAComputerPlayerDown()
    {
        var (bench, players, pass, site) = Build(computer: true, BuildingType.Stonecutter, 1, 0, 0);
        players.Emergency(site.Player).StoneShortage = true;

        pass.Turn(site);
        site.IsDemolishing.Should().BeFalse(because: "a site that is not the first stonecutter's draws nothing");
        Rank(bench, RequestWord.Second).Should().Be(0);
        bench.Draws.Taken.Should().Be(0);

        players.Emergency(site.Player).FirstStonecutter = SiteSlot;
        pass.Turn(site);
        site.IsDemolishing.Should().BeTrue();
    }

    [TestMethod]
    public void AStoneEmergencyLeavesTheStoneRankOfTheFirstWoodcutterAndSawmill()
    {
        var (bench, players, pass, site) = Build(computer: false, BuildingType.Sawmill);
        players.Emergency(site.Player).StoneShortage = true;
        players.Emergency(site.Player).FirstSawmill = SiteSlot;

        pass.Turn(site);

        Rank(bench, RequestWord.Second).Should().Be(0x3e);
    }

    [TestMethod]
    public void ARestrictedPlayersSiteAsksForNoBuilderUnlessItIsOneOfTheFirstThree()
    {
        var (_, players, pass, site) = Build(computer: false, BuildingType.Woodcutter);
        players.Emergency(site.Player).Restricted = true;

        pass.Turn(site);
        _asked.Should().BeEmpty();
        site.RequestFailed.Should().BeTrue();
        site.Progress.Should().Be((ushort)1);

        site.RequestFailed = false;
        players.Emergency(site.Player).FirstSawmill = SiteSlot;
        pass.Turn(site);
        _asked.Should().HaveCount(1);
    }

    [TestMethod]
    public void ARestrictedPlayersLargeSiteAsksForADiggerOnlyAsAWoodcuttersStonecuttersOrSawmillsSite()
    {
        foreach (var (type, asks) in new[] { (BuildingType.Sawmill, true), (BuildingType.Farm, false) })
        {
            _asked.Clear();
            var (bench, players, pass, site) = Build(computer: false, type, 0);
            players.Emergency(site.Player).Restricted = true;
            Unlevel(bench);
            pass.Turn(site);

            _asked.Count.Should().Be(asks ? 1 : 0, type.Name);
            site.RequestFailed.Should().Be(!asks, type.Name);
        }
    }

    // The site's node 2 below the height 3 of the site and of its six neighbours: the ground is not levelled.
    static void Unlevel(BehaviourBench bench)
    {
        for (var direction = 0; direction < Direction.Count; direction++)
        {
            var (dx, dy) = Direction.Steps[direction];
            bench.Map.At(7 + dx, 5 + dy).Height = 3;
        }

        bench.Map.At(7, 5).Height = 2;
    }

    public static IEnumerable<object[]> RecordedSites =>
        EmulatorFixture
            .Load(Recording)
            .Where(scenario =>
                scenario.Name.StartsWith("site-", StringComparison.Ordinal)
                || scenario.Name.StartsWith("digger-", StringComparison.Ordinal)
            )
            .Select(scenario => new object[] { scenario.Name });

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    // The building types of the item's byte 4 (bits 2 to 6) that the recorded sites take.
    static BuildingType TypeOf(int code) =>
        new[]
        {
            BuildingType.Woodcutter,
            BuildingType.Stonecutter,
            BuildingType.Sawmill,
            BuildingType.Toolmaker,
            BuildingType.Farm,
        }.Single(type => TestCatalog.CodeOf(type) == code);

    // A scenario of the verb sitepass E:BLOCKS:SLOT:BUILDING:FLAG:RNG[:fail] on the engine's pass: its blocks' first block is the site's player,
    // its building item is the site, and its generator words are the game's generator.
    [TestMethod]
    [DynamicData(nameof(RecordedSites))]
    public void TheSitePassLeavesTheBuildingTheRanksTheRequestsAndTheGeneratorAsTheOriginalDoes(string name)
    {
        var scenario = EmulatorFixture.Load(Recording).Single(entry => entry.Name == name);
        var parts = scenario.Command.Split(':');
        var entry = parts[1];
        var block = parts[2].Split(';')[0].Split('/');
        var slot = Hex(parts[3]);
        var item = Convert.FromHexString(parts[4]);
        var words = parts[6].Split(',').Select(Hex).ToArray();
        _failRequests = parts.Length > 7 && parts[7] == "fail";
        var byte2 = Hex(block[0]);
        var flags = block.Length > 1 && block[1].Length > 0 ? Hex(block[1]) : 0;
        int[] slots = block.Length > 3 && block[3].Length > 0 ? [.. block[3].Split(',').Select(Hex)] : [0, 0, 0];
        var plankSetting = block.Length > 6 && block[6].Length > 0 ? Hex(block[6].Split(',')[0]) : 0;
        var computer = byte2 == 0xc0;
        // The entry d is the digger handler's request, for a large site; the entry p starts at 0x42d55f, after the digger handler, which the
        // pass of a small site never runs (a large site with a worker inside or on the way and no progress returns in the digger handler first).
        var sizes = Enumerable.Repeat((byte)(entry == "d" ? 2 : 1), TestCatalog.BuildingSlots).ToArray();
        var tables = ConstructionTables.Tables(sizes: sizes);
        var draws = new GeneratorDraws(
            new RandomGenerator
            {
                W0 = (ushort)words[0],
                W1 = (ushort)words[1],
                W2 = (ushort)words[2],
            }
        );
        var (bench, players, pass, site) = BuildWith(
            computer,
            TypeOf((item[4] & 0x7c) >> 2),
            (ushort)(item[12] | (item[13] << 8)),
            slot,
            new BehaviourBench(),
            draws,
            tables,
            new DistributionSettings(
                new Dictionary<DistributionSetting, ushort>
                {
                    [DistributionSetting.ConstructionPlanks] = (ushort)plankSetting,
                }
            )
        );
        var state = players.Emergency(site.Player);
        state.Over = (flags & 1) != 0;
        state.PlankShortage = (flags & 2) != 0;
        state.StoneShortage = (flags & 4) != 0;
        state.Restricted = (flags & 0x40) != 0;
        (state.FirstWoodcutter, state.FirstSawmill, state.FirstStonecutter) = (slots[0], slots[1], slots[2]);
        site.RequestFailed = (item[5] & 4) != 0;
        site.WorkerInside = (item[5] & 0x40) != 0;
        site.WorkerOnTheWay = (item[5] & 0x80) != 0;
        site.FillLow = item[8];
        site.FillHigh = item[9];
        site.Site = new BuildingSite
        {
            Planks = item[16],
            Stones = item[17],
            TargetHeight = 3,
        };
        bench.Flags[SiteFlag].RankRequest(RequestWord.First, 0);
        bench.Flags[SiteFlag].RankRequest(RequestWord.Second, 0);
        // The entry d is the digger's request of a site whose ground is not levelled, the entry p the turn after the ground is level.
        if (entry == "d")
        {
            Unlevel(bench);
        }
        else
        {
            for (var index = 0; index < bench.Map.Count; index++)
            {
                bench.Map.At(index).Height = 3;
            }
        }

        pass.Turn(site);

        var recorded = scenario.Lines.Single();
        var status = (site.RequestFailed ? 4 : 0) | (site.WorkerInside ? 0x40 : 0) | (site.WorkerOnTheWay ? 0x80 : 0);
        var bld = Convert.FromHexString(recorded["bld"]);
        status.Should().Be(bld[5], because: "the status byte of the building");
        ((int)site.Progress).Should().Be(bld[12] | (bld[13] << 8), because: "the progress word");
        var flag = Convert.FromHexString(recorded["flag"]);
        (Rank(bench, RequestWord.First), Rank(bench, RequestWord.Second))
            .Should()
            .Be((flag[1], flag[3]), because: "the ranks of the flag's two requests");
        var calls = recorded["calls"] == "-" ? [] : recorded["calls"].Split(',');
        var recordedAsks = calls
            .Where(call => call.StartsWith("req=", StringComparison.Ordinal))
            .Select(call => (Job: Hex(call[4..].Split('/')[0]), Tool: Hex(call[4..].Split('/')[1])))
            .ToArray();
        // The made-up tables give the builder's and the digger's requests a tool of their own, which stand for the original's 0x22 and 0x20.
        _asked
            .Select(asked =>
                (
                    Job: asked.Request.Job.OriginalCode ?? -1,
                    Tool: asked.Request.Tool == ConstructionTables.BuilderTool ? 0x22
                    : asked.Request.Tool == ConstructionTables.DiggerTool ? 0x20
                    : -1
                )
            )
            .Should()
            .Equal(recordedAsks, because: "the worker requests the pass makes");
        site.IsDemolishing.Should()
            .Be(calls.Any(call => call.StartsWith("rm=", StringComparison.Ordinal)), "the take-down");
        var rng = recorded["rng"].Split(',').Select(Hex).ToArray();
        (draws.Generator.W0, draws.Generator.W1, draws.Generator.W2)
            .Should()
            .Be(((ushort)rng[0], (ushort)rng[1], (ushort)rng[2]), because: "the generator after the pass");
    }
}
