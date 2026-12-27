using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class NameTableTests
{
    [TestMethod]
    public void AKnownCodeGetsItsName()
    {
        var names = Table((8, 1), (0x17, 1), (0x48, 2), (0x53, 1), (0x5d, 1), (1, 3));
        names.ObjectName(8).Should().Be("tree");
        names.ObjectName(0x17).Should().Be("tree");
        names.ObjectName(0x5d).Should().Be("felled-tree");
        names.ObjectName(0x53).Should().Be("stump");
        names.ObjectName(1).Should().Be("flag");
        NameTable.StateName(8).Should().Be("digs");
        NameTable.StateName(3).Should().Be("walks-along-road");
        NameTable.StateName(9).Should().Be("builds");
        NameTable.StateName(0x4a).Should().Be("leaves-site");
    }

    [TestMethod]
    public void TheSawmillersJobAndStatesGetTheirNames()
    {
        NameTable.StateName(0x18).Should().Be("saws");
        NameTable.StateName(0xb).Should().Be("steps-out-with-good");
        NameTable.StateName(0xd).Should().Be("puts-down-good");
    }

    [TestMethod]
    public void TheMillersJobAndStateGetTheirNames()
    {
        NameTable.StateName(0x23).Should().Be("grinds");
    }

    [TestMethod]
    public void TheWeaponsmithsStateGetsTheNameOfHisActivityAndOfHisEvents()
    {
        NameTable.StateName(0x27).Should().Be("makes-weapons");
        NameTable.StateName(0x27).Should().Be(EventType.MakesWeapons);
    }

    [TestMethod]
    public void TheBakersJobAndStateGetTheirNames()
    {
        NameTable.StateName(0x24).Should().Be("bakes");
    }

    [TestMethod]
    public void TheButchersJobAndStateGetTheirNames()
    {
        NameTable.StateName(0x26).Should().Be("butchers");
    }

    [TestMethod]
    public void ThePigFarmersJobAndStateGetTheirNames()
    {
        NameTable.StateName(0x25).Should().Be("tends-pigs");
    }

    [TestMethod]
    public void TheStonecuttersJobAndStatesGetTheirNames()
    {
        NameTable.StateName(0x15).Should().Be("looks-for-heap");
        NameTable.StateName(0x16).Should().Be("walks-to-heap");
        NameTable.StateName(0x17).Should().Be("cuts-stone");
    }

    [TestMethod]
    public void TheForestersJobStatesAndSaplingsGetTheirNames()
    {
        NameTable.StateName(0x13).Should().Be("looks-for-spot");
        NameTable.StateName(0x14).Should().Be("plants");
        var names = Table((0x67, 1), (0x68, 1));
        names.ObjectName(MapObject.SaplingCode).Should().Be("sapling");
        names.ObjectName(MapObject.SecondSaplingCode).Should().Be("sapling");
        names.CodesNamed("sapling").ToArray().Should().Equal([0x67, 0x68]);
    }

    [TestMethod]
    public void TheGeologistsStatesAndSignsGetTheirNames()
    {
        NameTable.StateName(0x2a).Should().Be("looks-for-deposit");
        NameTable.StateName(0x2b).Should().Be("tests-ground");
        var names = Table((0x70, 0), (0x71, 0), (0x76, 0), (0x78, 0));
        names.ObjectName(0x70).Should().Be("sign-type-1-large");
        names.ObjectName(0x71).Should().Be("sign-type-1-small");
        names.ObjectName(0x76).Should().Be("sign-type-4-large");
        names.ObjectName(0x78).Should().Be("sign-nothing-found");
    }

    [TestMethod]
    public void TheNameTableHoldsNoBuildingType()
    {
        // A building type takes its name from its catalog entry (ADR 0020), whose name cites its evidence
        // (BuildingTables).
        foreach (var entry in NameTable.Entries)
        {
            entry.Name.Should().NotBe("castle");
            entry.Name.Should().NotBe("woodcutter-hut");
            entry.Name.Should().NotBe("storehouse");
        }
    }

    [TestMethod]
    public void TheNameTableHoldsNoGood()
    {
        // A good takes its name from its catalog entry (ADR 0020); the table names objects, jobs, states, and building types.
        foreach (var entry in NameTable.Entries)
        {
            entry.Name.Should().NotBe("log");
            entry.Name.Should().NotBe("shield");
        }

        NameTable.IsName("fish").Should().BeFalse();
    }

    [TestMethod]
    public void AnUnknownCodeGetsNoName()
    {
        NameTable.StateName(0x43).Should().BeNull();
        Table().ObjectName(5).Should().BeNull();
    }

    [TestMethod]
    public void TheNameTableHoldsNoJob()
    {
        // A job takes its name from its type and its catalog entry (ADR 0020), whose name cites its evidence (JobTests).
        NameTable.IsName("carrier").Should().BeFalse();
        NameTable.IsName("knight-level-0").Should().BeFalse();
        NameTable
            .Entries.Select(entry => entry.Kind)
            .Distinct()
            .ToArray()
            .Should()
            .BeEquivalentTo(new[] { NameTable.CodeKind.Object, NameTable.CodeKind.State });
    }

    [TestMethod]
    public void TheStateNamesTheJobModulesStateAreInTheTableWithTheirEvidence()
    {
        NameTable
            .Entries.Single(entry => entry.Kind == NameTable.CodeKind.State && entry.Code == 0x11)
            .Evidence.Should()
            .Be("the code of the Activity record (src/Domain/Settlers/Activity.cs)");
    }

    [TestMethod]
    public void TheSharedStateOfAnAddedConverterIsAnEntryCitingItsStandInEvidence()
    {
        var entry = NameTable.Entries.Single(entry =>
            entry.Kind == NameTable.CodeKind.State && entry.Code == SettlerEncoder.ConvertsState
        );

        entry.Name.Should().Be(SettlerEncoder.ConvertsName);
        entry.Evidence.Should().Contain("ADR 0022");
    }

    [TestMethod]
    public void EveryEntryCitesItsEvidence()
    {
        NameTable.Entries.Any().Should().BeTrue();
        foreach (var entry in NameTable.Entries)
        {
            string.IsNullOrWhiteSpace(entry.Evidence)
                .Should()
                .BeFalse(because: $"{entry.Kind} {entry.Code} {entry.Name}");
        }
    }

    [TestMethod]
    public void ANameResolvesToEveryCodeItNames()
    {
        var names = Table();
        names.CodesNamed("tree").ToArray().Should().Equal([.. Enumerable.Range(8, 16)]);
        names.CodesNamed("felled-tree").Count().Should().Be(10);
        names.CodesNamed("no-such-name").Any().Should().BeFalse();
    }

    [TestMethod]
    public void TheCoreStateCodesTheGeneratorChecksAreTheStatesTheTableNamesItself()
    {
        // The list the History Edition source declares for the generator is checked against the same codes in that source's
        // test project (the class of this name there); here the table's own states are the ones the modules do not name. The shared
        // word of an added converter's work is no state of the original, so the generator checks no code of it.
        var modules = JobTableNames.States.Select(state => state.Code).ToHashSet();
        var core = NameTable
            .Entries.Where(entry =>
                entry.Kind == NameTable.CodeKind.State
                && !modules.Contains(entry.Code)
                && entry.Code != SettlerEncoder.ConvertsState
            )
            .Select(entry => entry.Code);

        core.ToList()
            .Should()
            .BeEquivalentTo(new[] { 1, 2, 3, 4, 5, 6, 7, 0xf, 0x10, 0x19, 0x1a, 0x1b, 0x1c, 0x42, 0x4a });
    }

    [TestMethod]
    public void AStoneIsACodeOfClassTwo()
    {
        var names = Table((0x48, 2), (0x49, 0), (0x4a, 1), (8, 1));
        names.ObjectName(0x48).Should().Be("stone");
        names.ObjectName(0x49).Should().BeNull();
        names.ObjectName(0x4a).Should().BeNull();
        names.ObjectName(8).Should().Be("tree");
    }

    [TestMethod]
    public void TheStonesAreTheCodesTheClassTableCallsClassTwo()
    {
        var names = Table((0x48, 2), (0x4b, 2), (0x49, 3));
        names.CodesNamed("stone").ToArray().Should().Equal([0x48, 0x4b]);
    }

    [TestMethod]
    public void AClassTwoCodeTheDocNamesOtherwiseKeepsItsName()
    {
        var names = Table((0x50, 2), (0x1c, 2), (0x6a, 2));
        names.ObjectName(0x50).Should().Be("rock");
        names.ObjectName(0x1c).Should().BeNull();
        names.ObjectName(0x6a).Should().Be("field");
    }

    [TestMethod]
    public void TheHighBitOfACodeIsIgnoredAsTheClassLookupIgnoresIt()
    {
        var names = Table((0x48, 2));
        names.ObjectName(0xC8).Should().Be("stone");
        names.ObjectName(0x88).Should().Be("tree");
    }

    static NameTable Table(params (int Code, int Class)[] classes)
    {
        var table = new ObjectClass[RuleTables.ClassCount];
        foreach (var (code, @class) in classes)
        {
            table[code] = (byte)@class;
        }

        return new NameTable(new RuleTables(table, MadeProgram.MadeStartStock()));
    }
}
