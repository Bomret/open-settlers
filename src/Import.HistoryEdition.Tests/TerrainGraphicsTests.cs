using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class TerrainGraphicsTests
{
    const string Archive = "loca/SPAD.PA";

    // A mask of width x height whose rows each cover all but the first pixel.
    static byte[] Mask(int width, int height, short offsetY = 0)
    {
        var bytes = new List<byte> { 0, 0 };
        bytes.AddRange(BitConverter.GetBytes((ushort)width));
        bytes.AddRange(BitConverter.GetBytes((ushort)height));
        bytes.AddRange(BitConverter.GetBytes((short)0));
        bytes.AddRange(BitConverter.GetBytes(offsetY));
        for (var row = 0; row < height; row++)
        {
            bytes.AddRange([1, (byte)(width - 1), 0, 0]);
        }

        return [.. bytes];
    }

    static byte[] Texture(int width, int height, byte index)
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

    static Dictionary<int, byte[]> Payloads(Func<int, byte[]?>? replace = null)
    {
        // Palette indexes 10 and 11 hold the red components 40 and 44; the rest is black.
        var palette = new byte[768];
        palette[3 * 10] = 40;
        palette[3 * 11] = 44;
        var payloads = new Dictionary<int, byte[]> { [3] = palette };
        for (var n = 60; n <= 221; n++)
        {
            payloads[n] = replace?.Invoke(n) ?? Mask(32, 9 + n % 3);
        }

        for (var n = 260; n <= 292; n++)
        {
            payloads[n] = replace?.Invoke(n) ?? Texture(32, 20, (byte)(n - 250));
        }

        return payloads;
    }

    static FakeInstall Install(Dictionary<int, byte[]> payloads) =>
        new FakeInstall().Put(Archive, ArchiveBytes.Build(293, payloads));

    static OpenSettlers.Import.HistoryEdition.Install Open(FakeInstall fake)
    {
        OpenSettlers.Import.HistoryEdition.Install.TryOpen(fake.Root, out var install, out _).Should().BeTrue();

        return install!;
    }

    [TestMethod]
    public void LoadingReadsMaskLayersAndTexturesInEntryOrder()
    {
        using var fake = Install(Payloads());

        var graphics = TerrainGraphics.Load(Open(fake));

        graphics.Masks.Should().HaveCount(162);
        graphics.Textures.Should().HaveCount(33);
        graphics.Masks[0].Height.Should().Be(9 + 60 % 3);
        ((int)graphics.Masks[0].Layer[0]).Should().Be(0);
        ((int)graphics.Masks[0].Layer[1]).Should().Be(255);
        graphics.Textures[0][..4].Should().Equal([40, 0, 0, 255]);
        graphics.Textures[1][^4..].Should().Equal([44, 0, 0, 255]);
        graphics.Textures[0].Should().HaveCount(32 * 20 * 4);
        graphics.Masks[0].Layer.Should().HaveCount(32 * 41);
    }

    [TestMethod]
    public void AMaskKeepsItsOffsetAndAnEntryNumberFindsItsLayer()
    {
        using var fake = Install(Payloads(n => n == 141 ? Mask(32, 9, -8) : null));

        var graphics = TerrainGraphics.Load(Open(fake));

        graphics.Masks[TerrainGraphics.MaskLayer(141)].OffsetY.Should().Be(-8);
        TerrainGraphics.MaskLayer(60).Should().Be(0);
        TerrainGraphics.TextureLayer(260).Should().Be(0);
    }

    [TestMethod]
    public void AMissingArchiveIsAnErrorThatNamesIt()
    {
        using var fake = new FakeInstall();

        var problem = FluentActions
            .Invoking(() => TerrainGraphics.Load(Open(fake)))
            .Should()
            .ThrowExactly<FileNotFoundException>()
            .Which;

        problem.Message.Should().Contain(Archive);
    }

    [TestMethod]
    public void AnAbsentMaskNamesItsEntry()
    {
        var payloads = Payloads();
        payloads.Remove(100);
        using var fake = Install(payloads);

        var problem = FluentActions
            .Invoking(() => TerrainGraphics.Load(Open(fake)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        problem.Message.Should().Contain("entry 100");
    }

    [TestMethod]
    public void AMaskTheRulesNeverPickIsAllowedToBeAbsent()
    {
        var payloads = Payloads();
        payloads.Remove(65);
        payloads.Remove(141 + 5);
        using var fake = Install(payloads);

        var graphics = TerrainGraphics.Load(Open(fake));

        graphics.Masks[TerrainGraphics.MaskLayer(65)].Width.Should().Be(0);
        TerrainRules.UsesMask(65).Should().BeFalse();
        TerrainRules.UsesMask(146).Should().BeFalse();
        TerrainRules.UsesMask(100).Should().BeTrue();
        TerrainRules.UsesMask(181).Should().BeTrue();
    }

    [TestMethod]
    public void AnUnreadableMaskNamesItsEntry()
    {
        using var fake = Install(Payloads(n => n == 77 ? [1, 2, 3] : null));

        var problem = FluentActions
            .Invoking(() => TerrainGraphics.Load(Open(fake)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        problem.Message.Should().Contain("entry 77");
    }

    [TestMethod]
    [DataRow(33, 9)]
    [DataRow(32, 42)]
    public void AMaskLargerThanThirtyTwoByFortyOneIsRefusedWithItsSize(int width, int height)
    {
        using var fake = Install(Payloads(n => n == 100 ? Mask(width, height) : null));

        var problem = FluentActions
            .Invoking(() => TerrainGraphics.Load(Open(fake)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        problem.Message.Should().Contain($"{width} x {height}");
    }

    [TestMethod]
    public void AMaskOfExactlyThirtyTwoByFortyOneIsTaken()
    {
        using var fake = Install(Payloads(n => n == 100 ? Mask(32, 41) : null));

        var graphics = TerrainGraphics.Load(Open(fake));

        graphics.Masks[TerrainGraphics.MaskLayer(100)].Height.Should().Be(41);
    }

    [TestMethod]
    public void ATextureThatIsNotThirtyTwoByTwentyNamesItsEntry()
    {
        using var fake = Install(Payloads(n => n == 270 ? Texture(16, 20, 1) : null));

        var problem = FluentActions
            .Invoking(() => TerrainGraphics.Load(Open(fake)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        problem.Message.Should().Contain("entry 270");
    }

    [TestMethod]
    public void AMissingPaletteNamesItsEntry()
    {
        var payloads = Payloads();
        payloads.Remove(3);
        using var fake = Install(payloads);

        var problem = FluentActions
            .Invoking(() => TerrainGraphics.Load(Open(fake)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        problem.Message.Should().Contain("entry 3");
    }
}
