using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain.Computer;
using OpenSettlers.Domain.Transport;

namespace OpenSettlers.Tests;

// The identity of a content set's rules covers every table the rules hold, so a game never goes on under changed rules unseen.
[TestClass]
public sealed class RulesIdentityTests
{
    // Another value than the default of each parameter of the rule tables' constructor.
    static readonly Dictionary<string, object> Changes = new()
    {
        ["classes"] = Changed(new ObjectClass[RuleTables.ClassCount], 2),
        ["startStock"] = Changed(NoStock(), new Dictionary<Good, byte> { [Good.Log] = 3 }),
        ["stepTimes"] = Changed(new ushort[RuleTables.StepTimeCount], (ushort)1),
        ["scanWindows"] = Changed(new ushort[RuleTables.ScanWindowCount], (ushort)1),
        ["figureBases"] = Changed(new short[2 * RuleTables.FigureBaseRowCount], (short)1),
        ["figureOffsets"] = Changed(new short[512], (short)1),
        ["walkRows"] = Changed(new byte[RuleTables.WalkRowCount * RuleTables.WalkRowSize], (byte)1),
        ["carriedFigures"] = Changed(new short[RuleTables.CarriedFigureCount], (short)1),
        ["roadCapacities"] = Changed(new byte[RuleTables.RoadCapacityCount], (byte)1),
        ["frameRows"] = Changed(new sbyte[RuleTables.FrameRowCount], (sbyte)1),
        ["idlePhases"] = Changed(new short[RuleTables.IdlePhaseCount], (short)1),
        ["idleFigures"] = Changed(new short[RuleTables.IdleFigureCount], (short)1),
        ["idleOffsets"] = Changed(new sbyte[RuleTables.IdleOffsetCount], (sbyte)1),
        ["distribution"] = new DistributionStep[][] { [], [], [Step()] },
        ["distributionDefaults"] = new Dictionary<DistributionSetting, ushort> { [DistributionSetting.MillGrain] = 1 },
        ["militaryDefaults"] = new Dictionary<MilitarySetting, int> { [MilitarySetting.Kept(1)] = 3 },
        ["jobData"] = new (Job, object)[] { (new Woodcutter(), Adds(walk: 1)) },
        ["catalog"] = TestCatalog.Default,
        ["noBuildingDoor"] = (byte)1,
        ["enemyScan"] = new EnemyScan([
            [(1, 0)],
            [(2, 0)],
            [(3, 0)],
        ]),
        ["fightBlows"] = new FightBlows(
            [.. Enumerable.Repeat((byte)FightBlows.EndOfSequence, FightBlows.Sequences * FightBlows.RowSize)],
            [1, 1, 1, 1, 1],
            new byte[FightBlows.Values * FightBlows.RowSize]
        ),
        ["characters"] = MadeProgram.MadeCharacters(),
        ["roadAvoidance"] = MadeProgram.MadeAvoidance(),
        ["objectCounters"] = new ObjectCounterTable(new byte[ObjectCounterTable.Count]),
        ["attackChances"] = MadeProgram.MadeAttackChances(),
    };

    [TestMethod]
    public void AChangeToAnyTableOfTheRulesChangesTheIdentity()
    {
        var parameters = typeof(RuleTables).GetConstructors().Single().GetParameters();
        Changes.Keys.Should().BeEquivalentTo(parameters.Select(parameter => parameter.Name));
        var plain = RulesIdentity.Of(Tables(null));

        Changes
            .Keys.Where(name => RulesIdentity.Of(Tables(name)) == plain)
            .Should()
            .BeEmpty(because: "a save tells the rules it was made with");
        RulesIdentity.Of(Tables(null)).Should().Be(plain);
    }

    // The rule tables of the constructor's defaults, with the one named changed.
    static RuleTables Tables(string? changed)
    {
        var constructor = typeof(RuleTables).GetConstructors().Single();
        var arguments = constructor
            .GetParameters()
            .Select(parameter =>
                parameter.Name == changed ? Changes[changed!]
                : parameter.Name == "classes" ? new ObjectClass[RuleTables.ClassCount]
                : parameter.Name == "startStock" ? NoStock()
                : parameter.DefaultValue
            );

        return (RuleTables)constructor.Invoke([.. arguments]);
    }

    // The last entry changes: a table that is read in part shows.
    static T[] Changed<T>(T[] table, T last)
    {
        table[^1] = last;

        return table;
    }

    static IReadOnlyDictionary<Good, byte>[] NoStock() =>
        [.. Enumerable.Repeat(new Dictionary<Good, byte>(), RuleTables.StartStockRows)];

    static DistributionStep Step() =>
        new()
        {
            Class = new GoodClass { Class = 1, Word = RequestWord.First },
            Goods = [Good.Plank],
        };

    static FigureAdds Adds(ushort walk) =>
        new()
        {
            Walk = walk,
            Carrying = 0,
            Cutting = 0,
        };
}
