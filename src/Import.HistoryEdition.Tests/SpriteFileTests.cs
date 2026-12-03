using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class SpriteFileTests
{
    // Colors 1 and 2 are red and green at 6 bits; color 0 is black.
    static Palette Colors()
    {
        var bytes = new byte[768];
        bytes[3] = 0xFC;
        bytes[7] = 0xFC;

        return PaletteFile.Read(bytes);
    }

    static byte[] Sprite(ushort width, ushort height, short x, short y, params byte[] body) =>
        GraphicEntries.Entry(1, 0, width, height, x, y, body);

    [TestMethod]
    public void ARowIsRunsOfSkippedAndDrawnPixelsEndedByAZeroCount()
    {
        // Row 0: skip 1, draw 2 (5, 6), end. Row 1: draw 1 (7), skip 1, draw 1 (8), end.
        var entry = Sprite(4, 2, 0, 0, 1, 2, 5, 6, 0, 0, 0, 1, 7, 1, 1, 8, 0, 0);

        var sprite = SpriteFile.Read(entry);

        sprite.Indices.Should().Equal([0, 5, 6, 0, 7, 0, 8, 0]);
        sprite.Drawn.Should().Equal([false, true, true, false, true, false, true, false]);
    }

    [TestMethod]
    public void TheSkipOfTheEndingPairIsIgnored()
    {
        var sprite = SpriteFile.Read(Sprite(2, 1, 0, 0, 0, 1, 9, 200, 0));

        sprite.Drawn.Should().Equal([true, false]);
    }

    [TestMethod]
    public void ARowOfNothingIsDrawnAsTransparent()
    {
        var sprite = SpriteFile.Read(Sprite(3, 2, 0, 0, 0, 0, 0, 0));

        sprite.Drawn.Any(d => d).Should().BeFalse();
    }

    [TestMethod]
    public void ThePixelsAreDrawnInTheGamesPaletteOverATransparentBackground()
    {
        var sprite = SpriteFile.Read(Sprite(2, 1, 0, 0, 1, 1, 2, 0, 0));

        sprite.ToRgba(Colors()).Should().Equal([0, 0, 0, 0, 0, 252, 0, 255]);
    }

    [TestMethod]
    public void ADrawnPixelOfIndexZeroIsOpaqueBlack()
    {
        var sprite = SpriteFile.Read(Sprite(2, 1, 0, 0, 1, 1, 0, 0, 0));

        sprite.ToRgba(Colors()).Should().Equal([0, 0, 0, 0, 0, 0, 0, 255]);
    }

    [TestMethod]
    public void AOneColorSpriteDrawsEveryDrawnPixelInThatColorAndIgnoresItsStoredPixels()
    {
        var sprite = SpriteFile.Read(Sprite(4, 1, 0, 0, 0, 2, 2, 2, 1, 1, 2, 0, 0));

        sprite.ToRgba(Colors(), 1).Should().Equal([252, 0, 0, 255, 252, 0, 0, 255, 0, 0, 0, 0, 252, 0, 0, 255]);
    }

    [TestMethod]
    [DataRow(256)]
    [DataRow(-1)]
    public void AOneColorOutsideThePaletteIsRefusedWithTheValue(int color)
    {
        var sprite = SpriteFile.Read(Sprite(1, 1, 0, 0, 0, 1, 2, 0, 0));

        var failure = FluentActions
            .Invoking(() => sprite.ToRgba(Colors(), color))
            .Should()
            .ThrowExactly<ArgumentOutOfRangeException>()
            .Which;

        failure.Message.Should().Contain(color.ToString());
    }

    [TestMethod]
    public void TheSignedOffsetsAreKeptAndOnlyDescribeWhereTheSpriteSits()
    {
        var sprite = SpriteFile.Read(Sprite(1, 1, -32768, 32767, 0, 1, 1, 0, 0));

        ((int)sprite.Header.OffsetX).Should().Be(-32768);
        ((int)sprite.Header.OffsetY).Should().Be(32767);
        sprite.Indices.Length.Should().Be(1);
    }

    [TestMethod]
    public void ARowWhoseRunsOverrunTheWidthIsUnreadableAndNamesTheRow()
    {
        // Row 1: skip 1, draw 2 in a width of 2.
        var entry = Sprite(2, 2, 0, 0, 0, 1, 1, 0, 0, 1, 2, 1, 2, 0, 0);

        var failure = FluentActions
            .Invoking(() => SpriteFile.Read(entry))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("row 1");
        failure.Message.Should().Contain("width 2");
    }

    [TestMethod]
    public void ARunThatEndsExactlyAtTheWidthIsReadable()
    {
        var sprite = SpriteFile.Read(Sprite(2, 1, 0, 0, 1, 1, 7, 0, 0));

        sprite.Drawn[1].Should().BeTrue();
    }

    [TestMethod]
    public void AStreamThatEndsInsideARunIsUnreadable()
    {
        // The run draws 3 pixels, the entry holds 2.
        var entry = Sprite(4, 1, 0, 0, 0, 3, 1, 2);

        var failure = FluentActions
            .Invoking(() => SpriteFile.Read(entry))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("past the end");
    }

    [TestMethod]
    public void AStreamThatEndsInsideARowNamesTheRow()
    {
        // Row 0 is complete. The body ends where row 1 would start its first pair.
        var entry = Sprite(4, 2, 0, 0, 0, 2, 7, 7, 0, 0);

        var failure = FluentActions
            .Invoking(() => SpriteFile.Read(entry))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("inside row 1");
    }

    [TestMethod]
    public void AStreamWithFewerRowsThanTheHeightIsUnreadable()
    {
        var entry = Sprite(2, 3, 0, 0, 0, 0, 0, 0);

        var failure = FluentActions
            .Invoking(() => SpriteFile.Read(entry))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("3 rows");
    }

    [TestMethod]
    public void AnEntryShorterThanItsHeaderIsUnreadable()
    {
        FluentActions.Invoking(() => SpriteFile.Read(new byte[9])).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    public void ASpriteWithNoWidthOrHeightHasNothingToPreview()
    {
        FluentActions
            .Invoking(() => SpriteFile.Read(Sprite(0, 1, 0, 0, 0, 0)))
            .Should()
            .ThrowExactly<InvalidDataException>();
        FluentActions.Invoking(() => SpriteFile.Read(Sprite(1, 0, 0, 0))).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    [DataRow((ushort)65535, (ushort)65535)]
    [DataRow((ushort)40000, (ushort)40000)]
    public void AHeightThatTheStreamCannotHoldIsUnreadableWithAReasonBeforeAnythingIsAllocated(
        ushort width,
        ushort height
    )
    {
        var failure = FluentActions
            .Invoking(() => SpriteFile.Read(Sprite(width, height, 0, 0, 0, 0, 0, 0)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain($"{height} rows");
    }

    // Every row an end pair, so the stream holds exactly the rows the height needs and only the side bound can refuse
    // it. The bound is a stand-in: a width or height of more than 2048 pixels is refused (65535 x 4096 fits an 8 KB entry).
    [TestMethod]
    [DataRow(65535, 4096)]
    [DataRow(2049, 1)]
    [DataRow(1, 2049)]
    public void ASpriteWiderOrTallerThanAnImageSideHoldsIsUnreadableBeforeAnythingIsAllocated(int width, int height)
    {
        var failure = FluentActions
            .Invoking(() => SpriteFile.Read(Sprite((ushort)width, (ushort)height, 0, 0, new byte[height * 2])))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain($"{width} x {height}");
        failure.Message.Should().Contain("an image holds");
    }

    // The side bound is inclusive: a graphic exactly 2048 wide or tall reads.
    [TestMethod]
    [DataRow(2048, 1)]
    [DataRow(1, 2048)]
    public void AGraphicOfTheBoundSideIsReadable(int width, int height)
    {
        var read = SpriteFile.Read(Sprite((ushort)width, (ushort)height, 0, 0, new byte[height * 2]));

        read.Indices.Length.Should().Be(width * height);
    }
}
