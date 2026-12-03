using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class PaletteFileTests
{
    static byte[] Triples(byte red, byte green, byte blue)
    {
        var bytes = new byte[768];
        for (var color = 0; color < 256; color++)
        {
            bytes[color * 3] = red;
            bytes[color * 3 + 1] = green;
            bytes[color * 3 + 2] = blue;
        }

        return bytes;
    }

    [TestMethod]
    public void EachComponentIsReducedToSixBits()
    {
        var palette = PaletteFile.Read(Triples(0xFF, 0x80, 0x07));

        palette[1]
            .Should()
            .Be(
                new Rgb
                {
                    R = 63,
                    G = 32,
                    B = 1,
                }
            );
    }

    [TestMethod]
    public void ColorZeroIsBlackWhateverTheFileHolds()
    {
        var palette = PaletteFile.Read(Triples(0xFF, 0xFF, 0xFF));

        palette[0]
            .Should()
            .Be(
                new Rgb
                {
                    R = 0,
                    G = 0,
                    B = 0,
                }
            );
    }

    [TestMethod]
    public void ColorOneKeepsItsOwnComponentsNextToTheBlackColorZero()
    {
        var palette = PaletteFile.Read(Triples(0xFC, 0x04, 0x08));

        palette[1]
            .Should()
            .Be(
                new Rgb
                {
                    R = 63,
                    G = 1,
                    B = 2,
                }
            );
    }

    [TestMethod]
    public void ThePaletteHolds256Colors()
    {
        PaletteFile.Read(Triples(0, 0, 0)).Colors.Count.Should().Be(256);
    }

    [TestMethod]
    public void TheGameShowsEachSixBitComponentTimesFour()
    {
        var palette = PaletteFile.Read(Triples(0xFF, 0x80, 0x07));

        palette.Rgba(1).ToArray().Should().Equal([252, 128, 4, 255]);
    }

    // Source: graphics-images.md, "The palette": 256 colors, indexes 0 to 255. An index outside it throws
    // ArgumentOutOfRangeException: the engine's chosen API contract (no rules document states an outcome).
    [TestMethod]
    public void TheLastColorIsIndex255()
    {
        var palette = PaletteFile.Read(Triples(0xFF, 0x80, 0x07));

        palette[255]
            .Should()
            .Be(
                new Rgb
                {
                    R = 63,
                    G = 32,
                    B = 1,
                }
            );
        palette.Rgba(255).ToArray().Should().Equal([252, 128, 4, 255]);
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(256)]
    public void AnIndexOutsideZeroTo255IsOutOfRange(int index)
    {
        var palette = PaletteFile.Read(Triples(0, 0, 0));

        FluentActions.Invoking(() => palette[index]).Should().ThrowExactly<ArgumentOutOfRangeException>();
        FluentActions
            .Invoking(() =>
            {
                _ = palette.Rgba(index);
            })
            .Should()
            .ThrowExactly<ArgumentOutOfRangeException>();
    }

    // Source: #269. 1 << 30 times 4 overflows int to 0, which would otherwise read as color 0.
    [TestMethod]
    [DataRow(1 << 30)]
    [DataRow(int.MaxValue)]
    [DataRow(int.MinValue)]
    [DataRow(-1)]
    [DataRow(256)]
    public void AnIndexOutsideThePaletteIsRefusedWithTheValue(int index)
    {
        var palette = PaletteFile.Read(Triples(0, 0, 0));

        var failure = FluentActions
            .Invoking(() =>
            {
                _ = palette.Rgba(index);
            })
            .Should()
            .ThrowExactly<ArgumentOutOfRangeException>()
            .Which;

        failure.Message.Should().Contain(index.ToString());
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(256)]
    public void TheIndexerRefusesAnIndexOutsideThePaletteWithTheValue(int index)
    {
        var palette = PaletteFile.Read(Triples(0, 0, 0));

        var failure = FluentActions
            .Invoking(() => palette[index])
            .Should()
            .ThrowExactly<ArgumentOutOfRangeException>()
            .Which;

        failure.Message.Should().Contain(index.ToString());
    }

    [TestMethod]
    public void APaletteShorterThan768BytesIsUnreadableWithItsSize()
    {
        var failure = FluentActions
            .Invoking(() => PaletteFile.Read(new byte[767]))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("767");
        failure.Message.Should().Contain("768");
    }

    [TestMethod]
    public void APaletteLongerThan768BytesIsUnreadable()
    {
        FluentActions.Invoking(() => PaletteFile.Read(new byte[769])).Should().ThrowExactly<InvalidDataException>();
    }
}
