using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The typed accessors the rules read in place of the program's bytes. The tables are built here from made-up values.
[TestClass]
public sealed class RuleTablesTests
{
    [TestMethod]
    public void TablesGivenNoJobDataHoldNoneAndAnyJobIsAnError()
    {
        var tables = new RuleTables(new ObjectClass[RuleTables.ClassCount], MadeProgram.MadeStartStock());

        FluentActions
            .Invoking(() => tables.Get<FigureAdds>(new Woodcutter()))
            .Should()
            .ThrowExactly<InvalidOperationException>();
        FluentActions
            .Invoking(() => tables.Get<BuilderFigureAdds>(Job.Of(99)))
            .Should()
            .ThrowExactly<InvalidOperationException>();
        FluentActions
            .Invoking(() => tables.Get<WorkerRequest>(new Builder()))
            .Should()
            .ThrowExactly<InvalidOperationException>();
    }

    [TestMethod]
    public void AnObjectClassNamesWhatTheRulesAskOfIt()
    {
        new ObjectClass { Value = 0 }
            .IsEmpty.Should()
            .BeTrue();
        (new ObjectClass { Value = 1 }.IsEmpty is false && new ObjectClass { Value = 1 }.IsLarge is false)
            .Should()
            .BeTrue();
        (new ObjectClass { Value = 2 }.IsStone && new ObjectClass { Value = 2 }.IsLarge).Should().BeTrue();
        (new ObjectClass { Value = 3 }.IsFlag && new ObjectClass { Value = 3 }.IsFlagOrBuilding).Should().BeTrue();
        (new ObjectClass { Value = 4 }.IsBuilding && new ObjectClass { Value = 4 }.IsSmallBuilding).Should().BeTrue();
        (new ObjectClass { Value = 5 }.IsLargeBuilding && !new ObjectClass { Value = 5 }.IsCastle).Should().BeTrue();
        (new ObjectClass { Value = 6 }.IsCastle && new ObjectClass { Value = 6 }.IsLargeBuilding).Should().BeTrue();
    }

    [TestMethod]
    public void TheClassOfAnObjectIsTheTablesEntryOfItsCode()
    {
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[MapObject.Flag.Code] = 3;

        var tables = new RuleTables(classes, MadeProgram.MadeStartStock());

        tables.ClassOf(MapObject.Flag).IsFlag.Should().BeTrue();
        tables.ClassOf(MapObject.None).IsEmpty.Should().BeTrue();
    }

    [TestMethod]
    public void AWalkRowEntryNamesADirectionOrNone()
    {
        var rows = new byte[RuleTables.WalkRowCount * RuleTables.WalkRowSize];
        rows[RuleTables.WalkRowSize * 2 + 0] = 4;
        rows[RuleTables.WalkRowSize * 2 + 1] = 24;
        rows[RuleTables.WalkRowSize * 2 + 2] = 6;
        rows[RuleTables.WalkRowSize * 2 + 3] = 28;

        var tables = new RuleTables(
            new ObjectClass[RuleTables.ClassCount],
            MadeProgram.MadeStartStock(),
            walkRows: rows
        );

        tables.WalkDirection(2, 0).Should().Be(0, because: "4 is east");
        tables.WalkDirection(2, 1).Should().Be(5, because: "24 is north");
        tables.WalkDirection(2, 2).Should().Be(-1, because: "6 is no multiple of 4");
        tables.WalkDirection(2, 3).Should().Be(-1, because: "28 is past north");
        tables.WalkDirection(0, 0).Should().Be(-1, because: "an empty row names none");
    }

    // Facts chosen against the original's rules (the log's handover counts low here, coal counts against resource 1), so a rule that
    // derives a fact from a good's code, not from its entry, reads a wrong value.
    static RuleTables WithGoods() =>
        new(
            new ObjectClass[RuleTables.ClassCount],
            MadeProgram.MadeStartStock(),
            catalog: new ContentCatalog([
                new GoodEntry
                {
                    Name = "log",
                    OriginalCode = 7,
                    Request = new GoodClass { Class = 2, Word = RequestWord.Second },
                    Counter = FillCounter.Low,
                    HandoverCounter = FillCounter.Low,
                    CountsAgainstResource1 = true,
                    TransportRank = 4,
                    PushOutResidue = 0,
                },
                new GoodEntry
                {
                    Name = "ai-token",
                    Counter = FillCounter.None,
                    HandoverCounter = FillCounter.High,
                    CountsAgainstResource1 = false,
                    TransportRank = 9,
                    PushOutResidue = 0,
                },
                new GoodEntry
                {
                    Name = "coal",
                    OriginalCode = 13,
                    Counter = FillCounter.High,
                    HandoverCounter = FillCounter.Low,
                    CountsAgainstResource1 = false,
                    TransportRank = 1,
                    PushOutResidue = 0,
                },
            ])
        );

    [TestMethod]
    public void TheTransportPriorityIsTheRankOfTheGoodsEntryAndZeroForNoGood()
    {
        var tables = WithGoods();

        tables.TransportPriority(Good.Log).Should().Be(4);
        tables.TransportPriority(new Good { Name = "ai-token" }).Should().Be(9);
        tables.TransportPriority(Good.None).Should().Be(0);
    }

    [TestMethod]
    public void TheClassOfAGoodIsTheRequestOfItsEntryAndNullForAGoodForStorage()
    {
        var tables = WithGoods();

        tables.ClassOfGood(Good.Log).Should().Be(new GoodClass { Class = 2, Word = RequestWord.Second });
        tables
            .ClassOfGood(TestCatalog.GoodOf(13))
            .Should()
            .BeNull(because: "an entry with no request goes to storage at once");
        tables.ClassOfGood(Good.None).Should().BeNull();
    }

    [TestMethod]
    public void EveryRuleFactOfAGoodTheCatalogLacksStopsWithAnErrorNamingIt()
    {
        var tables = WithGoods();
        var lacking = Good.Plank;

        foreach (
            var read in new Action[]
            {
                () => tables.TransportPriority(lacking),
                () => tables.ClassOfGood(lacking),
                () => tables.FillCounterOf(lacking),
                () => tables.HandoverCounterOf(lacking),
                () => tables.CountsAgainstResource1(lacking),
            }
        )
        {
            var error = FluentActions.Invoking(read).Should().ThrowExactly<InvalidOperationException>().Which;
            error.Message.Should().Contain("plank");
        }
    }

    [TestMethod]
    public void ALostGoodCountsAgainstTheByteItsEntryNames()
    {
        var tables = WithGoods();

        tables.FillCounterOf(Good.Log).Should().Be(FillCounter.Low);
        tables.FillCounterOf(TestCatalog.GoodOf(13)).Should().Be(FillCounter.High);
        tables.FillCounterOf(new Good { Name = "ai-token" }).Should().Be(FillCounter.None);
    }

    [TestMethod]
    public void TheHandoverFillsTheCounterOfTheGoodsEntryWhateverItsCode()
    {
        var tables = WithGoods();

        tables.HandoverCounterOf(Good.Log).Should().Be(FillCounter.Low, because: "the original's rule would say high");
        tables.HandoverCounterOf(TestCatalog.GoodOf(13)).Should().Be(FillCounter.Low);
        tables.HandoverCounterOf(new Good { Name = "ai-token" }).Should().Be(FillCounter.High);
    }

    [TestMethod]
    public void ALostGoodCountsAgainstResource1WhereItsEntryStatesIt()
    {
        var tables = WithGoods();

        tables.CountsAgainstResource1(Good.Log).Should().BeTrue(because: "the original's rule would say no");
        tables.CountsAgainstResource1(TestCatalog.GoodOf(13)).Should().BeFalse(because: "coal counts against nothing");
        tables.CountsAgainstResource1(Good.None).Should().BeFalse();
    }

    [TestMethod]
    public void ABuildingTypeTakesTheSizeAndTheNeedsOfItsTableEntries()
    {
        var sizes = new byte[TestCatalog.BuildingSlots];
        sizes[TestCatalog.CodeOf(BuildingType.Mill)] = 1;
        sizes[TestCatalog.CodeOf(BuildingType.Baker)] = 2;
        var needs = new byte[2 * TestCatalog.BuildingSlots];
        needs[2 * TestCatalog.CodeOf(BuildingType.Baker)] = 7;
        needs[2 * TestCatalog.CodeOf(BuildingType.Baker) + 1] = 3;

        var tables = new RuleTables(
            new ObjectClass[RuleTables.ClassCount],
            MadeProgram.MadeStartStock(),
            catalog: TestCatalog.StandIn(TestCatalog.Buildings(sizes: sizes, needs: needs))
        );

        tables.SizeOf(BuildingType.Farm).Should().Be(BuildingSize.Mine);
        tables.SizeOf(BuildingType.Mill).Should().Be(BuildingSize.Small);
        tables.SizeOf(BuildingType.Baker).Should().Be(BuildingSize.Large);
        tables.NeedsOf(BuildingType.Baker).Should().Be(new BuildingNeeds { Planks = 7, Stones = 3 });
        tables.NeedsOf(BuildingType.Mill).Should().Be(new BuildingNeeds { Planks = 0, Stones = 0 });
    }

    [TestMethod]
    public void TheCastleAndNoBuildingAreNoSizeAndNeedNothing()
    {
        var tables = MadeProgram.Made();

        tables.SizeOf(BuildingType.Castle).Should().Be(BuildingSize.None);
        tables.SizeOf(BuildingType.None).Should().Be(BuildingSize.None);
        tables.NeedsOf(BuildingType.Castle).Should().Be(new BuildingNeeds { Planks = 0, Stones = 0 });
    }

    [TestMethod]
    public void ABuildingTypeTheCatalogLacksStopsTheRulesWithAnErrorNamingIt()
    {
        var tables = new RuleTables(new ObjectClass[RuleTables.ClassCount], MadeProgram.MadeStartStock());

        FluentActions
            .Invoking(() => tables.SizeOf(BuildingType.Sawmill))
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which.Message.Should()
            .Contain("sawmill");
        FluentActions
            .Invoking(() => tables.TakesSecondFigure(BuildingType.Sawmill))
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which.Message.Should()
            .Contain("sawmill");
    }

    [TestMethod]
    public void TheTableSizesSpanTheAddressesOfTheirTables()
    {
        var baseSpan = ProgramTablesImporter.FigureOffsetAddress - ProgramTablesImporter.FigureBaseAddress;
        var frameSpan = ProgramTablesImporter.CarriedFigureAddress - ProgramTablesImporter.FrameRowAddress;

        baseSpan.Should().Be(4 * RuleTables.FigureBaseRowCount);
        frameSpan.Should().Be(RuleTables.FrameRowCount);
    }

    static RuleTables WithJobData(params (Job, object)[] data) =>
        new(new ObjectClass[RuleTables.ClassCount], MadeProgram.MadeStartStock(), jobData: data);

    [TestMethod]
    public void JobDataIsKeptByJobAndByType()
    {
        var woodcutter = new FigureAdds
        {
            Walk = 1,
            Carrying = 2,
            Cutting = 3,
        };
        var stonecutter = new FigureAdds
        {
            Walk = 4,
            Carrying = 5,
            Cutting = 6,
        };
        var tables = WithJobData(
            (new Woodcutter(), woodcutter),
            (new Stonecutter(), stonecutter),
            (
                new Digger(),
                new FigureAdds
                {
                    Walk = 7,
                    Carrying = 8,
                    Cutting = 9,
                }
            ),
            (new Digger(), new WorkerRequest { Job = new Digger(), Tool = TestCatalog.GoodOf(16) }),
            (new Builder(), new WorkerRequest { Job = new Builder(), Tool = TestCatalog.GoodOf(17) })
        );

        tables.Get<FigureAdds>(new Woodcutter()).Should().Be(woodcutter);
        tables.Get<FigureAdds>(new Stonecutter()).Should().Be(stonecutter);
        tables
            .Get<FigureAdds>(new Digger())
            .Should()
            .Be(
                new FigureAdds
                {
                    Walk = 7,
                    Carrying = 8,
                    Cutting = 9,
                }
            );
        tables
            .Get<WorkerRequest>(new Digger())
            .Should()
            .Be(new WorkerRequest { Job = new Digger(), Tool = TestCatalog.GoodOf(16) });
        tables
            .Get<WorkerRequest>(new Builder())
            .Should()
            .Be(new WorkerRequest { Job = new Builder(), Tool = TestCatalog.GoodOf(17) });
    }

    [TestMethod]
    public void AJobWhoseDataTheTablesLackIsAnErrorAndNoDefault()
    {
        var tables = WithJobData(
            (
                new Woodcutter(),
                new FigureAdds
                {
                    Walk = 1,
                    Carrying = 2,
                    Cutting = 3,
                }
            )
        );

        var missingJob = FluentActions
            .Invoking(() => tables.Get<FigureAdds>(new Stonecutter()))
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which;
        FluentActions
            .Invoking(() => tables.Get<WorkerRequest>(new Woodcutter()))
            .Should()
            .ThrowExactly<InvalidOperationException>();
        missingJob.Message.Should().Contain("Stonecutter");
    }

    [TestMethod]
    public void ChangingTheGoodsOfADistributionStepAfterConstructionLeavesTheTableUnchanged()
    {
        var goods = new[] { Good.Plank };
        var order = new DistributionStep[][]
        {
            [new() { Class = ConstructionTables.PlankClass, Goods = goods }],
            [],
            [],
        };
        var tables = new RuleTables(
            new ObjectClass[RuleTables.ClassCount],
            MadeProgram.MadeStartStock(),
            distribution: order
        );

        goods[0] = Good.Stone;

        tables.DistributionOrder(2)[0].Goods.Single().Should().Be(Good.Plank);
    }

    [TestMethod]
    public void TheMadeUpJobDataHoldsExactlyTheDataTheJobTypesDeclare()
    {
        var declared = MadeProgram.Jobs().SelectMany(job => job.Data.Select(type => (job, type)));
        var made = MadeProgram.MadeJobData().Select(entry => (entry.Job, entry.Data.GetType()));

        made.ToList().Should().BeEquivalentTo(declared.ToList());
        declared.Any().Should().BeTrue(because: "the jobs declare data");
        MadeProgram
            .Made()
            .Get<WorkerRequest>(new Builder())
            .Should()
            .Be(new WorkerRequest { Job = new Builder(), Tool = Good.None });
    }
}
