using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;
using static OpenSettlers.Testing.GraphicEntries;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class GraphicFileTests
{
    [TestMethod]
    public void TheHeaderHoldsTwoSignedBytesTheSizeAndTheSignedOffsets()
    {
        var graphic = GraphicFile.Read(Entry(-1, -8, 640, 200, -3, -4, [9, 9, 9]));

        ((int)graphic.Header.First).Should().Be(-1);
        ((int)graphic.Header.Second).Should().Be(-8);
        ((int)graphic.Header.Width).Should().Be(640);
        ((int)graphic.Header.Height).Should().Be(200);
        ((int)graphic.Header.OffsetX).Should().Be(-3);
        ((int)graphic.Header.OffsetY).Should().Be(-4);
    }

    [TestMethod]
    public void EverythingAfterTheHeaderIsTheBody()
    {
        var graphic = GraphicFile.Read(Entry(1, 0, 2, 1, 0, 0, [7, 8]));

        graphic.Body.ToArray().Should().Equal([7, 8]);
    }

    [TestMethod]
    public void AnEntryShorterThanItsHeaderIsUnreadableWithItsSize()
    {
        var failure = FluentActions
            .Invoking(() => GraphicFile.Read(new byte[9]))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("9");
        failure.Message.Should().Contain("10");
    }

    [TestMethod]
    public void ARawImageHoldsOneIndexPerPixelRowByRow()
    {
        var image = GraphicFile.ReadRaw(Entry(1, 0, 3, 2, 0, 0, [1, 2, 3, 4, 5, 6]));

        ((int)image.Header.Width).Should().Be(3);
        ((int)image.Header.Height).Should().Be(2);
        image.Pixels.ToArray().Should().Equal([1, 2, 3, 4, 5, 6]);
    }

    [TestMethod]
    public void ARawImageWithTooFewPixelsIsUnreadableAndNamesTheExpectedSize()
    {
        var failure = FluentActions
            .Invoking(() => GraphicFile.ReadRaw(Entry(1, 0, 3, 2, 0, 0, [1, 2, 3, 4, 5])))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("3 x 2");
        failure.Message.Should().Contain("16");
        failure.Message.Should().Contain("15");
    }

    [TestMethod]
    public void ARawImageWithTooManyPixelsIsUnreadable()
    {
        FluentActions
            .Invoking(() => GraphicFile.ReadRaw(Entry(1, 0, 3, 2, 0, 0, [1, 2, 3, 4, 5, 6, 7])))
            .Should()
            .ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    public void TheLargestRawImageHeaderNamesAPositiveExpectedSize()
    {
        var failure = FluentActions
            .Invoking(() => GraphicFile.ReadRaw(Entry(1, 0, 65535, 65535, 0, 0, [1])))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("4294836235");
    }

    [TestMethod]
    public void ARawImageOfWidthZeroIsUnreadable()
    {
        var failure = FluentActions
            .Invoking(() => GraphicFile.ReadRaw(Entry(1, 0, 0, 2, 0, 0, [])))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("width or height is 0");
    }

    [TestMethod]
    public void ARawImageOfHeightZeroIsUnreadable()
    {
        FluentActions
            .Invoking(() => GraphicFile.ReadRaw(Entry(1, 0, 4, 0, 0, 0, [])))
            .Should()
            .ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    public void ARawImageShorterThanItsHeaderIsUnreadable()
    {
        FluentActions.Invoking(() => GraphicFile.ReadRaw(new byte[4])).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    public void TheFirstByteDoesNotChangeHowARawImageReads()
    {
        var tags = new sbyte[] { -1, 0, 1, 2 };

        var pixels = tags.Select(t => GraphicFile.ReadRaw(Entry(t, 0, 1, 1, 0, 0, [5])).Pixels.ToArray()).ToList();

        pixels.All(p => p.SequenceEqual(new byte[] { 5 })).Should().BeTrue();
    }
}
