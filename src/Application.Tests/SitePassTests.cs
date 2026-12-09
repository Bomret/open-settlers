using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The building pass's turn of a building site (0x42d328 for a large site, 0x42d55f for any, docs/rules/construction-materials.md): the
// rank of the flag's requests for planks and stones from what the site holds on site and on the way, and the large site's wait for
// the ground to be levelled. Tables of made-up values; the rank values the program gives are in ConstructionMaterialsTests.
[TestClass]
public sealed class SitePassTests
{
    const int SiteFlag = 1;

    // The requests the site's pass sent to the castle, in order, with the building each came from (MSTest makes an instance for each test).
    readonly List<(Building Site, WorkerRequest Request)> _asked = [];

    (BehaviourBench Bench, SitePass Pass, Building Site) Bench(
        BuildingType type,
        BuildingNeeds needs,
        ushort progress = 1,
        IReadOnlyList<JobRules>? modules = null
    )
    {
        var bench = new BehaviourBench();
        bench.Flags.Add(4, 4);
        bench.Flags.Add(8, 6);
        bench.Flags[SiteFlag].AskFor(RequestWord.First, ConstructionTables.PlankClass);
        bench.Flags[SiteFlag].AskFor(RequestWord.Second, ConstructionTables.StoneClass);
        var site = new Building(type, 7, 5, SiteFlag, constructing: true)
        {
            Progress = progress,
            Site = new BuildingSite
            {
                Planks = needs.Planks,
                Stones = needs.Stones,
                TargetHeight = 3,
            },
        };
        bench.Buildings.Add(site);
        var tables = ConstructionTables.Tables();

        return (
            bench,
            new SitePass(
                bench.Map,
                bench.Flags,
                tables,
                [new DistributionSettings(tables.DistributionDefaults)],
                modules
                    ?? JobModules.Build(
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
                    ),
                (building, request) => _asked.Add((building, request))
            ),
            site
        );
    }

    // A module that names the workers of both stages of a site, as the digger's and the builder's modules do for their own jobs.
    sealed class SiteRules(JobParts parts) : JobRules<Carrier>(parts)
    {
        public override WorkerRequest? SiteWorker(SiteStage stage, RuleTables tables) =>
            stage == SiteStage.Levelling
                ? new WorkerRequest { Job = new Woodcutter(), Tool = TestCatalog.GoodOf(3) }
                : new WorkerRequest { Job = new Sawmiller(), Tool = TestCatalog.GoodOf(4) };
    }

    // The node of the site and its six neighbours at one height, then the node itself at another.
    static void Uneven(BehaviourBench bench, int ground = 3, int node = 2)
    {
        for (var direction = 0; direction < Direction.Count; direction++)
        {
            var (dx, dy) = Direction.Steps[direction];
            bench.Map.At(7 + dx, 5 + dy).Height = ground;
        }

        bench.Map.At(7, 5).Height = node;
    }

    static int Rank(BehaviourBench bench, RequestWord word) => bench.Flags[SiteFlag].RequestOf(word).Rank;

    [TestMethod]
    public void ASiteWithNothingAsksForPlanksAtTheRankTheStartGives()
    {
        var (bench, pass, site) = Bench(BuildingType.Woodcutter, new BuildingNeeds { Planks = 2, Stones = 0 });

        pass.Turn(site);

        // 0xff shifted right by the goods held (0), by 2 where no builder is inside, with bit 0 cleared.
        Rank(bench, RequestWord.First).Should().Be(0x3e);
        Rank(bench, RequestWord.Second).Should().Be(0, because: "a site that needs no stone asks for none");
    }

    [TestMethod]
    public void ASiteWithItsBuilderInsideAsksAtFullRank()
    {
        var (bench, pass, site) = Bench(BuildingType.Woodcutter, new BuildingNeeds { Planks = 2, Stones = 0 });
        site.WorkerInside = true;

        pass.Turn(site);

        Rank(bench, RequestWord.First).Should().Be(0xfe);
    }

    [TestMethod]
    public void TheRankFallsByAHalfForEachPlankOnSiteOrOnTheWay()
    {
        var (bench, pass, site) = Bench(BuildingType.Woodcutter, new BuildingNeeds { Planks = 3, Stones = 0 });
        site.WorkerInside = true;
        site.FillLow = 0x01; // one on the way

        pass.Turn(site);
        Rank(bench, RequestWord.First).Should().Be(0x7e);

        site.FillLow = 0x11; // one on site, one on the way
        pass.Turn(site);
        Rank(bench, RequestWord.First).Should().Be(0x3e);
    }

    [TestMethod]
    public void ASiteNeverAsksForMoreThanItNeeds()
    {
        var (bench, pass, site) = Bench(BuildingType.Woodcutter, new BuildingNeeds { Planks = 2, Stones = 0 });
        site.WorkerInside = true;
        site.FillLow = 0x11; // one on site, one on the way: the two it needs

        pass.Turn(site);

        Rank(bench, RequestWord.First).Should().Be(0);
    }

    [TestMethod]
    public void StonesStartFromTheFullByteWhateverThePlayerWordHolds()
    {
        var (bench, pass, site) = Bench(BuildingType.Sawmill, new BuildingNeeds { Planks = 3, Stones = 2 });
        site.WorkerInside = true;

        pass.Turn(site);

        Rank(bench, RequestWord.First).Should().Be(0xfe);
        Rank(bench, RequestWord.Second).Should().Be(0xfe);
    }

    [TestMethod]
    public void TheStonesAreCountedInTheHighFillByte()
    {
        var (bench, pass, site) = Bench(BuildingType.Sawmill, new BuildingNeeds { Planks = 3, Stones = 2 });
        site.WorkerInside = true;
        site.FillHigh = 0x01;

        pass.Turn(site);

        Rank(bench, RequestWord.First).Should().Be(0xfe, because: "no plank is held");
        Rank(bench, RequestWord.Second).Should().Be(0x7e);
    }

    [TestMethod]
    public void ALargeSiteAsksForNothingUntilTheGroundAroundItIsLevelled()
    {
        var (bench, pass, site) = Bench(
            BuildingType.Sawmill,
            new BuildingNeeds { Planks = 3, Stones = 2 },
            progress: 0
        );
        for (var direction = 0; direction < Direction.Count; direction++)
        {
            var (dx, dy) = Direction.Steps[direction];
            bench.Map.At(7 + dx, 5 + dy).Height = 3;
        }

        bench.Map.At(7, 5).Height = 2;
        pass.Turn(site);

        site.Progress.Should().Be((ushort)0);
        Rank(bench, RequestWord.First).Should().Be(0);

        bench.Map.At(7, 5).Height = 3;
        pass.Turn(site);

        site.Progress.Should().Be((ushort)1, because: "the levelled site starts");
        Rank(bench, RequestWord.First).Should().Be(0x3e);
    }

    [TestMethod]
    public void ALargeSiteOnUnevenGroundAsksForADiggerAndNotForItsBuilder()
    {
        var (bench, pass, site) = Bench(
            BuildingType.Sawmill,
            new BuildingNeeds { Planks = 3, Stones = 2 },
            progress: 0
        );
        Uneven(bench);

        pass.Turn(site);

        _asked.Count.Should().Be(1);
        _asked[0].Site.Should().BeSameAs(site);
        _asked[0].Request.Should().Be(new WorkerRequest { Job = new Digger(), Tool = ConstructionTables.DiggerTool });
        site.Progress.Should().Be((ushort)0, because: "the site waits for the ground");
    }

    [TestMethod]
    public void ASiteWhoseLastRequestFailedWaitsForTheRetryScanBeforeItAsksAgain()
    {
        var (bench, pass, site) = Bench(
            BuildingType.Sawmill,
            new BuildingNeeds { Planks = 3, Stones = 2 },
            progress: 0
        );
        Uneven(bench);
        site.RequestFailed = true;

        pass.Turn(site);
        _asked.Count.Should().Be(0);

        site.RequestFailed = false;
        pass.Turn(site);
        _asked.Count.Should().Be(1);
    }

    [TestMethod]
    public void ADiggerInsideOrOnTheWayLeavesTheGroundToHim()
    {
        var (bench, pass, site) = Bench(
            BuildingType.Sawmill,
            new BuildingNeeds { Planks = 3, Stones = 2 },
            progress: 0
        );
        Uneven(bench);
        site.WorkerOnTheWay = true;
        pass.Turn(site);
        site.WorkerOnTheWay = false;
        site.WorkerInside = true;
        pass.Turn(site);

        _asked.Count.Should().Be(0);
        site.Progress.Should().Be((ushort)0);
    }

    [TestMethod]
    public void ALevelLargeSiteAsksForNoDiggerBeforeItStartsAndAsksForItsBuilder()
    {
        var (bench, pass, site) = Bench(
            BuildingType.Sawmill,
            new BuildingNeeds { Planks = 3, Stones = 2 },
            progress: 0
        );
        Uneven(bench, node: 3);

        pass.Turn(site);

        _asked.Count.Should().Be(1);
        _asked[0].Request.Job.Should().Be(new Builder());
    }

    [TestMethod]
    public void ASiteAsksForTheWorkersTheModulesNameForItsTwoStages()
    {
        var modules = new JobRules[]
        {
            new SiteRules(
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
            ),
        };
        var (bench, pass, site) = Bench(
            BuildingType.Sawmill,
            new BuildingNeeds { Planks = 3, Stones = 2 },
            progress: 0,
            modules: modules
        );
        Uneven(bench);

        pass.Turn(site);
        _asked.Single().Request.Should().Be(new WorkerRequest { Job = new Woodcutter(), Tool = TestCatalog.GoodOf(3) });

        _asked.Clear();
        bench.Map.At(7, 5).Height = 3;
        pass.Turn(site);
        _asked.Single().Request.Should().Be(new WorkerRequest { Job = new Sawmiller(), Tool = TestCatalog.GoodOf(4) });
    }

    sealed class OtherSiteRules(JobParts parts) : JobRules<Digger>(parts)
    {
        public override WorkerRequest? SiteWorker(SiteStage stage, RuleTables tables) =>
            stage == SiteStage.Building
                ? new WorkerRequest { Job = new Forester(), Tool = TestCatalog.GoodOf(5) }
                : null;
    }

    [TestMethod]
    public void TwoModulesThatNameTheWorkerOfOneStageRefuseTheAskNamingBoth()
    {
        var parts = new JobParts
        {
            Movement = null!,
            Settings = null!,
            Buildings = null!,
            Flags = null!,
            History = null!,
            Draws = null!,
            LayGood = null!,
            Hut = null!,
        };
        var modules = new JobRules[] { new SiteRules(parts), new OtherSiteRules(parts) };
        var (bench, pass, site) = Bench(
            BuildingType.Sawmill,
            new BuildingNeeds { Planks = 3, Stones = 2 },
            progress: 0,
            modules: modules
        );
        Uneven(bench, node: 3);

        var refusal = FluentActions
            .Invoking(() => pass.Turn(site))
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which;

        refusal.Message.Should().Contain(nameof(SiteRules));
        refusal.Message.Should().Contain(nameof(OtherSiteRules));
        refusal.Message.Should().Contain(nameof(SiteStage.Building));
    }

    [TestMethod]
    public void ASiteAsksForNoWorkerWhereNoModuleNamesOneForItsStage()
    {
        var (bench, pass, site) = Bench(
            BuildingType.Sawmill,
            new BuildingNeeds { Planks = 3, Stones = 2 },
            progress: 0,
            modules: []
        );
        Uneven(bench);

        pass.Turn(site);
        bench.Map.At(7, 5).Height = 3;
        pass.Turn(site);

        _asked.Count.Should().Be(0);
    }

    [TestMethod]
    public void ASmallSiteOnUnevenGroundNeverAsksForADigger()
    {
        var (bench, pass, site) = Bench(BuildingType.Woodcutter, new BuildingNeeds { Planks = 2, Stones = 0 });
        Uneven(bench);

        pass.Turn(site);

        _asked.TrueForAll(asked => asked.Request.Job != new Digger()).Should().BeTrue();
    }
}
