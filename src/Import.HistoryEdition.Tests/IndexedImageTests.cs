using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class IndexedImageTests
{
    // Color 1 is (63, 32, 1) at 6 bits, color 2 is (0, 63, 0), color 0 is black.
    static Palette Palette()
    {
        var bytes = new byte[768];
        bytes[3] = 0xFC;
        bytes[4] = 0x80;
        bytes[5] = 0x04;
        bytes[7] = 0xFC;

        return PaletteFile.Read(bytes);
    }

    [TestMethod]
    public void EachIndexBecomesItsPaletteColorAsFourBytes()
    {
        var rgba = IndexedImage.ToRgba([1, 2], Palette());

        rgba.Should().Equal([252, 128, 4, 255, 0, 252, 0, 255]);
    }

    [TestMethod]
    public void IndexZeroIsOpaqueBlack()
    {
        var rgba = IndexedImage.ToRgba([0], Palette());

        rgba.Should().Equal([0, 0, 0, 255]);
    }

    [TestMethod]
    public void TheResultHoldsFourBytesPerPixelInPixelOrder()
    {
        var rgba = IndexedImage.ToRgba([2, 1, 2], Palette());

        rgba.Length.Should().Be(12);
        ((int)rgba[1]).Should().Be(252);
        ((int)rgba[4]).Should().Be(252);
        ((int)rgba[9]).Should().Be(252);
    }

    [TestMethod]
    public void AnEmptyImageConvertsToNoBytes()
    {
        IndexedImage.ToRgba([], Palette()).Length.Should().Be(0);
    }

    // The size is tested through RgbaLength: an input of this many pixels would need gigabytes to build.
    [TestMethod]
    public void TheRgbaOfAnInputIsFourBytesPerIndex()
    {
        IndexedImage.RgbaLength(3).Should().Be(12);
    }

    [TestMethod]
    public void AnInputWhoseRgbaDoesNotFitAnArrayIsRefusedInsteadOfWrapping()
    {
        FluentActions
            .Invoking(() => IndexedImage.RgbaLength(int.MaxValue / 2))
            .Should()
            .ThrowExactly<ArgumentException>();
    }

    [TestMethod]
    public void ARawImageConvertsThroughItsPixels()
    {
        var image = GraphicFile.ReadRaw(GraphicEntries.Entry(1, 0, 2, 1, 0, 0, [1, 2]));

        var rgba = IndexedImage.ToRgba(image.Pixels.Span, Palette());

        rgba.Length.Should().Be(8);
    }
}
