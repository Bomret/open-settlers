using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The rule tables give the engine values that no consumer can change, and each lookup keeps its answer in range and out of
// range. The tables are built from made-up values that differ from one another, so a lookup that reads the wrong entry shows.
[TestClass]
public sealed class RuleTablesShapeTests
{
    static readonly Type[] Mutable =
    [
        typeof(List<>),
        typeof(IList<>),
        typeof(ICollection<>),
        typeof(Dictionary<,>),
        typeof(IDictionary<,>),
        typeof(HashSet<>),
        typeof(ISet<>),
        typeof(Span<>),
        typeof(Memory<>),
    ];

    static bool GivesMutableView(Type type) =>
        type.IsArray
        || type.IsByRef
        || (type.IsGenericType && Mutable.Contains(type.GetGenericTypeDefinition()))
        || (type.IsGenericType && type.GetGenericArguments().Any(GivesMutableView));

    static IEnumerable<string> Offenders(Type type)
    {
        const BindingFlags Members =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var field in type.GetFields(Members).Where(f => GivesMutableView(f.FieldType)))
        {
            yield return $"{type.Name}.{field.Name}";
        }

        foreach (var method in type.GetMethods(Members).Where(m => GivesMutableView(m.ReturnType)))
        {
            yield return $"{type.Name}.{method.Name}";
        }
    }

    [TestMethod]
    public void NoPublicMemberOfTheRuleTablesGivesAnArrayOrAnotherMutableView()
    {
        Offenders(typeof(RuleTables)).ToList().Should().BeEmpty();
    }

    static RuleTables Distinct() =>
        new(
            [.. Enumerable.Range(0, RuleTables.ClassCount).Select(i => (ObjectClass)(i % 4))],
            MadeProgram.MadeStartStock(),
            stepTimes: [.. Enumerable.Range(0, RuleTables.StepTimeCount).Select(i => (ushort)(1000 + i))],
            scanWindows: [.. Enumerable.Range(0, RuleTables.ScanWindowCount).Select(i => (ushort)(300 + i))],
            roadCapacities: [.. Enumerable.Range(0, RuleTables.RoadCapacityCount).Select(i => (byte)(10 + i))],
            walkRows:
            [
                .. Enumerable
                    .Range(0, RuleTables.WalkRowCount * RuleTables.WalkRowSize)
                    .Select(i => (byte)(4 * (i % 6 + 1))),
            ]
        );

    [TestMethod]
    public void TheLookupsThatReadAnEntryOutsideTheirTableThrow()
    {
        var tables = Distinct();

        FluentActions
            .Invoking(() => tables.RoadCapacity(RuleTables.RoadCapacityCount))
            .Should()
            .Throw<IndexOutOfRangeException>();
        FluentActions
            .Invoking(() => tables.ScanWindow(RuleTables.ScanWindowCount))
            .Should()
            .Throw<IndexOutOfRangeException>();
        FluentActions
            .Invoking(() => tables.WalkDirection(RuleTables.WalkRowCount, 0))
            .Should()
            .Throw<IndexOutOfRangeException>();
        FluentActions
            .Invoking(() => tables.ClassOf(new MapObject { Code = RuleTables.ClassCount }))
            .Should()
            .Throw<IndexOutOfRangeException>();
    }

    [TestMethod]
    public void TheLookupsGiveTheEntryOfTheirIndexInRange()
    {
        var tables = Distinct();

        tables.RoadCapacity(5).Should().Be((byte)15);
        tables.ScanWindow(3).Should().Be((ushort)303);
        tables.WalkDirection(2, 0).Should().Be(4, because: "the entry 16 holds the code 4 * 5");
    }

    [TestMethod]
    public void TheStartStockHoldsTheGoodsOfEachRowAtTheLevels0To40()
    {
        var tables = MadeProgram.Made();

        tables.StartStock.Length.Should().Be(RuleTables.StartStockRows);
        for (var row = 0; row < RuleTables.StartStockRows; row++)
        {
            tables.StartStock[row].Count.Should().Be(TestCatalog.Names.Length);
            tables.StartStock[row][TestCatalog.GoodOf(5)].Should().Be((byte)(row * 10 + 4), because: $"row {row}");
        }
    }

    [TestMethod]
    public void TheFigureTablesGiveTheFrameRowOrRowZeroPastTheFrames()
    {
        var rows = new sbyte[RuleTables.FrameRowCount];
        rows[10] = -1;
        var figures = new FigureTables(frameRows: rows);

        figures.FrameRow(10).Should().Be(-1);
        figures.FrameRow(RuleTables.FrameRowCount).Should().Be(0);
    }

    [TestMethod]
    public void TheFigureTablesGiveTheCarriedWordOrZeroPastTheGoods()
    {
        var carried = new short[RuleTables.CarriedFigureCount];
        carried[7] = 0x0b00;
        var figures = new FigureTables(carriedFigures: carried);

        figures.CarriedWord(7).Should().Be((short)0x0b00);
        figures.CarriedWord(RuleTables.CarriedFigureCount).Should().Be((short)0);
    }

    [TestMethod]
    public void TheFigureTablesRefuseWaitingCarrierTablesOfALengthThatIsNoPowerOfTwo()
    {
        FluentActions.Invoking(() => new FigureTables(idlePhases: new short[12])).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => new FigureTables(idleFigures: new short[100])).Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public void TheFigureTablesAreCopiedAndHoldNoArrayOfTheCaller()
    {
        var bases = new short[2 * RuleTables.FigureBaseRowCount];
        var figures = new FigureTables(figureBases: bases);
        bases[0] = 99;

        figures.Bases[0].Should().Be((short)0);
        Offenders(typeof(FigureTables)).ToList().Should().BeEmpty();
    }

    [TestMethod]
    public void TheStartStockIsCopiedAndHoldsNoRowOfTheCaller()
    {
        var rows = MadeProgram.MadeStartStock();
        var tables = new RuleTables(new ObjectClass[RuleTables.ClassCount], rows);
        ((Dictionary<Good, byte>)rows[2])[TestCatalog.GoodOf(5)] = 99;

        tables.StartStock[2][TestCatalog.GoodOf(5)].Should().Be((byte)24);
    }

    [TestMethod]
    public void AStartStockRowPastTheLastIsNoRow()
    {
        var tables = MadeProgram.Made();

        FluentActions
            .Invoking(() => tables.StartStock[RuleTables.StartStockRows])
            .Should()
            .ThrowExactly<IndexOutOfRangeException>();
    }
}
