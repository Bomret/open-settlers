using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static OpenSettlers.Testing.ProgramImage;
using static OpenSettlers.Tests.FlameListImage;

namespace OpenSettlers.Tests;

// The flame lists of the original's burning draw, read from a program image built in code (docs/rules/removal.md, "The burning
// draw"): a header of 25 word offsets from 0x44e114, each list 3-byte flames of a size byte and a signed x and y, ended by a byte
// of 0x80 or more.
[TestClass]
public sealed class FlameListsTests
{
    static Flame Small(int x, int y) =>
        new()
        {
            Size = FlameSize.Small,
            X = x,
            Y = y,
        };

    static Flame Large(int x, int y) =>
        new()
        {
            Size = FlameSize.Large,
            X = x,
            Y = y,
        };

    [TestMethod]
    public void EachTypeTakesTheListOfItsNumberWithSizesAndSignedOffsets()
    {
        var lists = FlameLists.Read(Executable(Lists));

        lists.Of(BuildingType.Woodcutter, earlySite: false).ToArray().Should().Equal([Small(-3, 5), Large(4, -12)]);
        lists.Of(BuildingType.Fisher, earlySite: false).ToArray().Should().Equal([Small(0, 0)]);
        lists.Of(BuildingType.Farm, earlySite: false).ToArray().Should().Equal([Large(2, 3)]);
        lists
            .Of(BuildingType.Butcher, earlySite: false)
            .ToArray()
            .Should()
            .Equal([.. lists.Of(BuildingType.Farm, earlySite: false)]);
    }

    [TestMethod]
    public void AnEarlySiteTakesList0WhateverItsType()
    {
        var lists = FlameLists.Read(Executable(Lists));

        lists.Of(BuildingType.Woodcutter, earlySite: true).ToArray().Should().Equal([Large(1, -2)]);
        lists.Of(BuildingType.Sawmill, earlySite: true).ToArray().Should().Equal([Large(1, -2)]);
    }

    [TestMethod]
    [DataRow("ai-hut")]
    [DataRow("")]
    public void ATypeWithNoOriginalCodeGivesNoFlames(string name)
    {
        var lists = FlameLists.Read(Executable(Lists));

        lists.Of(new BuildingType { Name = name }, earlySite: false).Should().BeEmpty();
    }

    [TestMethod]
    public void AHeaderOffsetPastTheImageFailsTheLoad()
    {
        var exe = Executable(exe =>
        {
            Lists(exe);
            BitConverter.GetBytes((short)0x7000).CopyTo(exe, At(FlameLists.Address) + 2 * 3);
        });

        FluentActions.Invoking(() => FlameLists.Read(exe)).Should().Throw<InvalidDataException>();
    }

    [TestMethod]
    public void AnUnterminatedListThatRunsPastTheImageFailsTheLoad()
    {
        // The section ends 8 bytes after the last list starts, and none of those bytes ends it.
        var size = FlameLists.Address - ImageBase - SectionStart + 120 + 8;
        var exe = Executable(
            exe =>
            {
                Lists(exe);
                BitConverter.GetBytes((short)120).CopyTo(exe, At(FlameLists.Address) + 2 * 24);
            },
            size
        );

        FluentActions.Invoking(() => FlameLists.Read(exe)).Should().Throw<InvalidDataException>();
    }

    [TestMethod]
    [DataRow((byte)4)]
    [DataRow((byte)0x7f)]
    public void ASizeByteNeither0Nor8FailsTheLoad(byte size)
    {
        var exe = Executable(exe =>
        {
            Lists(exe);
            exe[At(FlameLists.Address) + 70] = size;
        });

        FluentActions.Invoking(() => FlameLists.Read(exe)).Should().Throw<InvalidDataException>();
    }

    [TestMethod]
    [DataRow(FlameSize.Small, 0, 456)]
    [DataRow(FlameSize.Small, 7, 463)]
    [DataRow(FlameSize.Large, 0, 464)]
    [DataRow(FlameSize.Large, 7, 471)]
    public void AFlameDrawsTheEntryOf136PlusItsSizeAndPhasePlus320(FlameSize size, int phase, int entry)
    {
        FlameLists.Entry(size, phase).Should().Be(entry);
    }

    [TestMethod]
    [DataRow(0, 0, 502)]
    [DataRow(1, 3, 509)]
    [DataRow(3, 3, 517)]
    public void AMarkDrawsTheEntryOf182PlusFourTimesTheDistancePlusThePhasePlus320(int distance, int phase, int entry)
    {
        ObjectSprites.DistanceMarkEntry(distance, phase).Should().Be(entry);
    }
}
