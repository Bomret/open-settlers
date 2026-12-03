using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;
using static OpenSettlers.Testing.GraphicEntries;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class MaskFileTests
{
    static string Rows(Mask mask) =>
        string.Join(
            "/",
            Enumerable
                .Range(0, mask.Height)
                .Select(y =>
                    string.Concat(
                        Enumerable.Range(0, mask.Width).Select(x => mask.Covered[y * mask.Width + x] ? '#' : '.')
                    )
                )
        );

    [TestMethod]
    public void ARowIsRunsOfSkippedAndCoveredPixelsEndedByACoverOfZero()
    {
        var mask = MaskFile.Read(MaskEntry(6, 1, 1, 2, 1, 1, 0, 0));

        Rows(mask).Should().Be(".##.#.");
    }

    [TestMethod]
    public void TheSkipOfARunCountsFromTheEndOfThePreviousRun()
    {
        var mask = MaskFile.Read(MaskEntry(7, 1, 0, 1, 2, 1, 1, 2, 9, 0));

        Rows(mask).Should().Be("#..#.##");
    }

    [TestMethod]
    public void TheSkipOfTheEndPairIsIgnored()
    {
        var mask = MaskFile.Read(MaskEntry(3, 1, 0, 1, 200, 0));

        Rows(mask).Should().Be("#..");
    }

    [TestMethod]
    public void ARowOfOnlyTheEndPairCoversNothing()
    {
        var mask = MaskFile.Read(MaskEntry(2, 2, 2, 0, 0, 2, 0, 0));

        Rows(mask).Should().Be("../##");
    }

    [TestMethod]
    public void TheHeaderIsReadAndTheSizeIsItsWidthAndHeight()
    {
        var mask = MaskFile.Read(MaskEntry(3, 2, 0, 3, 0, 0, 0, 0));

        mask.Width.Should().Be(3);
        mask.Height.Should().Be(2);
        ((int)mask.Header.OffsetX).Should().Be(-1);
        ((int)mask.Header.OffsetY).Should().Be(-2);
        mask.Covered.Length.Should().Be(6);
    }

    [TestMethod]
    public void ARunThatEndsAtTheWidthIsReadable()
    {
        var mask = MaskFile.Read(MaskEntry(4, 1, 1, 3, 0, 0));

        Rows(mask).Should().Be(".###");
    }

    [TestMethod]
    public void ARunThatOverrunsTheWidthIsUnreadableWithItsRowAndColumn()
    {
        var failure = FluentActions
            .Invoking(() => MaskFile.Read(MaskEntry(4, 2, 0, 4, 0, 0, 2, 3, 0, 0)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("row 1");
        failure.Message.Should().Contain("width 4");
    }

    [TestMethod]
    public void ARunWhoseSkipPushesItPastTheWidthIsUnreadable()
    {
        FluentActions
            .Invoking(() => MaskFile.Read(MaskEntry(4, 1, 255, 1, 0, 0)))
            .Should()
            .ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    public void ARowWithNoEndPairBeforeTheEntryEndsIsAStreamPastTheEnd()
    {
        var failure = FluentActions
            .Invoking(() => MaskFile.Read(MaskEntry(4, 1, 0, 2)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("row 0");
        failure.Message.Should().Contain("past the end");
    }

    [TestMethod]
    public void FewerRowsThanTheHeightIsAStreamPastTheEnd()
    {
        var failure = FluentActions
            .Invoking(() => MaskFile.Read(MaskEntry(4, 2, 0, 1, 0, 0)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("row 1");
        failure.Message.Should().Contain("past the end");
    }

    [TestMethod]
    public void AHalfPairAtTheEndOfTheEntryIsAStreamPastTheEnd()
    {
        FluentActions
            .Invoking(() => MaskFile.Read(MaskEntry(4, 1, 0, 1, 0)))
            .Should()
            .ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    public void AnEntryShorterThanItsHeaderIsUnreadable()
    {
        FluentActions.Invoking(() => MaskFile.Read(new byte[9])).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    public void AWidthOrHeightOfZeroIsUnreadable()
    {
        FluentActions
            .Invoking(() => MaskFile.Read(MaskEntry(0, 1, 0, 0)))
            .Should()
            .ThrowExactly<InvalidDataException>();
        FluentActions.Invoking(() => MaskFile.Read(MaskEntry(1, 0))).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    [DataRow(65535, 65535)]
    [DataRow(40000, 40000)]
    public void AHeightThatNeedsMoreRowsThanTheEntryHoldsIsUnreadableBeforeAnythingIsAllocated(int width, int height)
    {
        var failure = FluentActions
            .Invoking(() => MaskFile.Read(MaskEntry((ushort)width, (ushort)height, 0, 0)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain($"{width} x {height}");
        failure.Message.Should().Contain("too few bytes");
    }

    // Every row an end pair, so the entry holds exactly the rows the height needs and only the side bound can refuse it.
    // The bound is a stand-in: a width or height of more than 2048 pixels is refused (65535 x 4096 fits an 8 KB entry).
    [TestMethod]
    [DataRow(65535, 4096)]
    [DataRow(2049, 1)]
    [DataRow(1, 2049)]
    public void AMaskWiderOrTallerThanAnImageSideHoldsIsUnreadableBeforeAnythingIsAllocated(int width, int height)
    {
        var failure = FluentActions
            .Invoking(() => MaskFile.Read(MaskEntry((ushort)width, (ushort)height, new byte[height * 2])))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain($"{width} x {height}");
        failure.Message.Should().Contain("an image holds");
    }

    [TestMethod]
    public void TheBytesAfterTheLastRowAreIgnored()
    {
        var mask = MaskFile.Read(MaskEntry(2, 1, 0, 2, 0, 0, 7, 7, 7));

        Rows(mask).Should().Be("##");
    }

    // Color 5 is (63, 0, 0) at 6 bits.
    static Palette Palette()
    {
        var bytes = new byte[768];
        bytes[15] = 0xFC;

        return PaletteFile.Read(bytes);
    }

    [TestMethod]
    public void TheMaskIsDrawnInOneColorWhereItCoversAndWithAlphaZeroWhereItDoesNot()
    {
        var mask = MaskFile.Read(MaskEntry(2, 1, 1, 1, 0, 0));

        mask.ToRgba(Palette(), 5).Should().Equal([252, 0, 0, 0, 252, 0, 0, 255]);
    }

    // Source: graphics-images.md, "The palette": the palette holds 256 colors (0 to 255) and color 0 is
    // forced to black whatever the entry holds.
    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(255, 252)]
    public void TheMaskColorsAtBothEndsOfThePaletteDrawThatColor(int color, int red)
    {
        var bytes = new byte[768];
        bytes[color * 3] = 0xFC;

        var mask = MaskFile.Read(MaskEntry(1, 1, 0, 1, 0, 0));
        var rgba = mask.ToRgba(PaletteFile.Read(bytes), color);

        rgba.Should().Equal([(byte)red, 0, 0, 255]);
    }

    // Source: #268. A color cast to byte would wrap: 256 to color 0, -1 to color 255.
    [TestMethod]
    [DataRow(256)]
    [DataRow(-1)]
    public void AMaskColorOutsideThePaletteIsRefusedWithTheValue(int color)
    {
        var mask = MaskFile.Read(MaskEntry(1, 1, 0, 1, 0, 0));

        var failure = FluentActions
            .Invoking(() => mask.ToRgba(PaletteFile.Read(new byte[768]), color))
            .Should()
            .ThrowExactly<ArgumentOutOfRangeException>()
            .Which;

        failure.Message.Should().Contain(color.ToString());
    }

    // The side bound is inclusive: a graphic exactly 2048 wide or tall reads.
    [TestMethod]
    [DataRow(2048, 1)]
    [DataRow(1, 2048)]
    public void AGraphicOfTheBoundSideIsReadable(int width, int height)
    {
        var read = MaskFile.Read(MaskEntry((ushort)width, (ushort)height, new byte[height * 2]));

        read.Covered.Length.Should().Be(width * height);
    }
}
