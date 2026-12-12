using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The branches of the building pass's turn of a site that the emergency program and the computer-only take-down add (0x42d4e9, 0x42d55f,
// 0x42d6b9, 0x42d82d; docs/rules/emergency-program.md). The sites of player 1, a person or a computer player; the recording of the original's
// values for the branches is in emergency-program.txt.
[TestClass]
public sealed class EmergencySitePassTests
{
    const int SiteFlag = 1;

    // The site's slot: slot 0 is the castle's in a game, and a first slot of 0 means none.
    const int SiteSlot = 2;

    readonly List<(Building Site, WorkerRequest Request)> _asked = [];

    sealed class SiteRules(JobParts parts) : JobRules<Carrier>(parts)
    {
        public override WorkerRequest? SiteWorker(SiteStage stage, RuleTables tables) =>
            stage == SiteStage.Levelling
                ? new WorkerRequest { Job = new Woodcutter(), Tool = TestCatalog.GoodOf(3) }
                : new WorkerRequest { Job = new Sawmiller(), Tool = TestCatalog.GoodOf(4) };
    }

    (BehaviourBench Bench, PlayerBlocks Players, SitePass Pass, Building Site) Build(
        bool computer,
        BuildingType type,
        ushort progress = 1,
        params ushort[] draws
    )
    {
        var bench = new BehaviourBench(draws);
        bench.RaiseAndOwn();
        bench.Flags.Add(4, 4);
        bench.Flags.Add(8, 6);
        bench.Flags[SiteFlag].AskFor(RequestWord.First, ConstructionTables.PlankClass);
        bench.Flags[SiteFlag].AskFor(RequestWord.Second, ConstructionTables.StoneClass);
        while (bench.Buildings.Count < SiteSlot)
        {
            bench.Buildings.Add(new Building(BuildingType.Farm, 1, 1, 1));
        }

        var site = new Building(type, 7, 5, SiteFlag, constructing: true)
        {
            Player = 1,
            Progress = progress,
            Site = new BuildingSite
            {
                Planks = 7,
                Stones = 2,
                TargetHeight = 3,
            },
        };
        bench.Buildings.Add(site);
        var tables = ConstructionTables.Tables();
        var players = TestPlayers.Blocks(computer);
        players.Emergency(1).Arm(7, 2);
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
        var settings = new DistributionSettings(tables.DistributionDefaults);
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
            (building, request) => _asked.Add((building, request)),
            players,
            bench.Buildings,
            bench.Draws,
            removal
        );

        return (bench, players, pass, site);
    }

    static int Rank(BehaviourBench bench, RequestWord word) => bench.Flags[SiteFlag].RequestOf(word).Rank;

    [TestMethod]
    public void APlankEmergencyTakesTheRankForPlanksFromEverySiteButTheFirstThree()
    {
        var (bench, players, pass, site) = Build(computer: false, BuildingType.Woodcutter);
        players.Emergency(1).PlankShortage = true;

        pass.Turn(site);
        Rank(bench, RequestWord.First)
            .Should()
            .Be(0, because: "a person's site in a plank emergency asks for no plank");
        bench.Draws.Taken.Should().Be(0, because: "a person's site is never taken down");
        site.IsDemolishing.Should().BeFalse();

        players.Emergency(1).FirstWoodcutter = SiteSlot;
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
        players.Emergency(1).PlankShortage = true;

        pass.Turn(site);

        site.IsDemolishing.Should().BeTrue();
    }

    [TestMethod]
    public void AComputerPlayersSiteInAPlankEmergencyStaysWhereTheDrawIsNotBelowTheLimit()
    {
        var (bench, players, pass, site) = Build(computer: true, BuildingType.Woodcutter, 1, 0x7ff);
        players.Emergency(1).PlankShortage = true;

        pass.Turn(site);

        site.IsDemolishing.Should().BeFalse();
        bench.Draws.Taken.Should().Be(1);
        Rank(bench, RequestWord.First).Should().Be(0);
    }

    [TestMethod]
    public void AComputerPlayersFirstSiteIsNotTakenDownInAPlankEmergency()
    {
        var (bench, players, pass, site) = Build(computer: true, BuildingType.Woodcutter, 1, 0);
        players.Emergency(1).PlankShortage = true;
        players.Emergency(1).FirstWoodcutter = SiteSlot;

        pass.Turn(site);

        site.IsDemolishing.Should().BeFalse();
        bench.Draws.Taken.Should().Be(0);
    }

    [TestMethod]
    public void AStoneEmergencyTakesOnlyTheFirstStonecuttersSiteOfAComputerPlayerDown()
    {
        var (bench, players, pass, site) = Build(computer: true, BuildingType.Stonecutter, 1, 0, 0);
        players.Emergency(1).StoneShortage = true;

        pass.Turn(site);
        site.IsDemolishing.Should().BeFalse(because: "a site that is not the first stonecutter's draws nothing");
        Rank(bench, RequestWord.Second).Should().Be(0);
        bench.Draws.Taken.Should().Be(0);

        players.Emergency(1).FirstStonecutter = SiteSlot;
        pass.Turn(site);
        site.IsDemolishing.Should().BeTrue();
    }

    [TestMethod]
    public void AStoneEmergencyLeavesTheStoneRankOfTheFirstWoodcutterAndSawmill()
    {
        var (bench, players, pass, site) = Build(computer: false, BuildingType.Sawmill);
        players.Emergency(1).StoneShortage = true;
        players.Emergency(1).FirstSawmill = SiteSlot;

        pass.Turn(site);

        Rank(bench, RequestWord.Second).Should().Be(0x3e);
    }

    [TestMethod]
    public void ARestrictedPlayersSiteAsksForNoBuilderUnlessItIsOneOfTheFirstThree()
    {
        var (_, players, pass, site) = Build(computer: false, BuildingType.Woodcutter);
        players.Emergency(1).Restricted = true;

        pass.Turn(site);
        _asked.Should().BeEmpty();
        site.RequestFailed.Should().BeTrue();
        site.Progress.Should().Be((ushort)1);

        site.RequestFailed = false;
        players.Emergency(1).FirstSawmill = SiteSlot;
        pass.Turn(site);
        _asked.Should().HaveCount(1);
    }

    [TestMethod]
    public void AProgramThatIsOverRestrictsNothing()
    {
        var (_, players, pass, site) = Build(computer: false, BuildingType.Woodcutter);
        players.Emergency(1).Restricted = true;
        players.Emergency(1).Over = true;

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
            players.Emergency(1).Restricted = true;
            for (var direction = 0; direction < Direction.Count; direction++)
            {
                var (dx, dy) = Direction.Steps[direction];
                bench.Map.At(7 + dx, 5 + dy).Height = 3;
            }

            bench.Map.At(7, 5).Height = 2;
            pass.Turn(site);

            _asked.Count.Should().Be(asks ? 1 : 0, type.Name);
            site.RequestFailed.Should().Be(!asks, type.Name);
        }
    }
}
