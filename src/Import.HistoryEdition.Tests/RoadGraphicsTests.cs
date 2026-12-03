using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class RoadGraphicsTests
{
    const string Archive = "loca/SPAD.PA";

    // A mask of width x height whose rows each cover all but the first pixel.
    static byte[] Mask(int width, int height, short offsetX = 0, short offsetY = 0)
    {
        var bytes = new List<byte> { 0, 0 };
        bytes.AddRange(BitConverter.GetBytes((ushort)width));
        bytes.AddRange(BitConverter.GetBytes((ushort)height));
        bytes.AddRange(BitConverter.GetBytes(offsetX));
        bytes.AddRange(BitConverter.GetBytes(offsetY));
        for (var row = 0; row < height; row++)
        {
            bytes.AddRange([1, (byte)(width - 1), 0, 0]);
        }

        return [.. bytes];
    }

    static byte[] Texture(byte index, int width = 32, int height = 20)
    {
        var bytes = new List<byte> { 0, 0 };
        bytes.AddRange(BitConverter.GetBytes((ushort)width));
        bytes.AddRange(BitConverter.GetBytes((ushort)height));
        bytes.AddRange(new byte[4]);
        bytes.AddRange(new byte[width * height]);
        for (var i = 10; i < bytes.Count; i++)
        {
            bytes[i] = index;
        }

        return [.. bytes];
    }

    static Dictionary<int, byte[]> Payloads()
    {
        // Palette indexes 10 and 19 hold the red components 40 and 76; the rest is black.
        var palette = new byte[768];
        palette[3 * 10] = 40;
        palette[3 * 19] = 76;
        var payloads = new Dictionary<int, byte[]> { [3] = palette };
        for (var n = RoadGraphics.FirstMask; n <= RoadGraphics.LastMask; n++)
        {
            payloads[n] = Mask(16, 9 + n % 4, 0, (short)(n - 240));
        }

        for (var n = RoadGraphics.FirstTexture; n <= RoadGraphics.LastTexture; n++)
        {
            payloads[n] = Texture((byte)(n - 290));
        }

        return payloads;
    }

    static Install Open(FakeInstall fake)
    {
        Install.TryOpen(fake.Root, out var install, out _).Should().BeTrue();

        return install!;
    }

    [TestMethod]
    public void LoadingReadsTheStripMasksAndTheRoadTexturesInEntryOrder()
    {
        using var fake = new FakeInstall().Put(Archive, ArchiveBytes.Build(311, Payloads()));

        var graphics = RoadGraphics.Load(Open(fake));

        graphics.Masks.Should().HaveCount(27);
        graphics.Textures.Should().HaveCount(10);
        graphics.Masks[RoadGraphics.MaskLayer(230)].Height.Should().Be(9 + 230 % 4);
        graphics.Textures[RoadGraphics.TextureLayer(300)][..4].Should().Equal([40, 0, 0, 255]);
        graphics.Textures[RoadGraphics.TextureLayer(309)][..4].Should().Equal([76, 0, 0, 255]);
    }

    [TestMethod]
    public void AMissingArchiveAndAnAbsentEntryNameThemselves()
    {
        using var empty = new FakeInstall();
        var missing = FluentActions
            .Invoking(() => RoadGraphics.Load(Open(empty)))
            .Should()
            .ThrowExactly<FileNotFoundException>()
            .Which;
        missing.Message.Should().Contain(Archive);

        var payloads = Payloads();
        payloads.Remove(240);
        using var fake = new FakeInstall().Put(Archive, ArchiveBytes.Build(311, payloads));
        var absent = FluentActions
            .Invoking(() => RoadGraphics.Load(Open(fake)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        absent.Message.Should().Contain("entry 240");
    }

    // The messages are the form of TerrainGraphics.Entry: "<what> (entry <n>) of loca/SPAD.PA is unreadable: <reason>".
    static InvalidDataException Refused(Action<Dictionary<int, byte[]>> change)
    {
        var payloads = Payloads();
        change(payloads);
        using var fake = new FakeInstall().Put(Archive, ArchiveBytes.Build(311, payloads));

        return FluentActions
            .Invoking(() => RoadGraphics.Load(Open(fake)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
    }

    [TestMethod]
    public void AnAbsentPaletteNamesItsEntry()
    {
        var failure = Refused(payloads => payloads.Remove(3));

        failure.Message.Should().Contain("the palette (entry 3) of loca/SPAD.PA is unreadable");
    }

    [TestMethod]
    public void AnUnreadableMaskNamesItsEntry()
    {
        var failure = Refused(payloads => payloads[235] = [1, 2, 3]);

        failure.Message.Should().Contain("the road mask (entry 235) of loca/SPAD.PA is unreadable");
    }

    [TestMethod]
    [DataRow(33, 9)]
    [DataRow(16, 42)]
    public void AMaskLargerThanTheLayerNamesItsEntryAndItsSize(int width, int height)
    {
        var failure = Refused(payloads => payloads[250] = Mask(width, height));

        failure.Message.Should().Contain("the road mask (entry 250)");
        failure.Message.Should().Contain($"the mask is {width} x {height}, larger than the 32 x 41");
    }

    [TestMethod]
    [DataRow(31, 20)]
    [DataRow(32, 19)]
    public void ATextureThatIsNot32By20NamesItsEntryAndItsSize(int width, int height)
    {
        var failure = Refused(payloads => payloads[305] = Texture(10, width, height));

        failure.Message.Should().Contain("the road texture (entry 305)");
        failure.Message.Should().Contain($"the texture is {width} x {height}, not the 32 x 20");
    }

    [TestMethod]
    public void AnAbsentTextureNamesItsEntry()
    {
        var failure = Refused(payloads => payloads.Remove(309));

        failure.Message.Should().Contain("the road texture (entry 309) of loca/SPAD.PA is unreadable");
    }
}
