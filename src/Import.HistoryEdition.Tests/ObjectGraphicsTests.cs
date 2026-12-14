using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;
using static OpenSettlers.Testing.GraphicEntries;
using static OpenSettlers.Tests.ObjectPayloads;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class ObjectGraphicsTests
{
    const string Archive = "loca/SPAD.PA";

    static OpenSettlers.Import.HistoryEdition.Install Open(FakeInstall fake)
    {
        OpenSettlers.Import.HistoryEdition.Install.TryOpen(fake.Root, out var install, out _).Should().BeTrue();

        return install!;
    }

    static FakeInstall Install(Dictionary<int, byte[]> payloads, int rows = 1500) =>
        new FakeInstall().Put(Archive, ArchiveBytes.Build(rows, payloads));

    [TestMethod]
    public void ACoveredPixelIsOpaqueEvenAtPaletteIndexZeroAndAnUncoveredPixelIsTransparent()
    {
        var image = ObjectImages.From(SpriteFile.Read(Sprite()), PaletteFile.Read(Palette()));

        image.Rgba.Should().Equal([0, 0, 0, 0, 0, 0, 0, 255, 28, 0, 0, 255]);
        image.OffsetX.Should().Be(-1);
        image.OffsetY.Should().Be(-2);
    }

    [TestMethod]
    public void APaddedImageKeepsItsSizeAndOffsetsAndItsRowsMoveToTheLayersStride()
    {
        var image = new ObjectImage
        {
            Width = 2,
            Height = 2,
            OffsetX = -1,
            OffsetY = -2,
            Rgba = [1, 1, 1, 255, 2, 2, 2, 255, 3, 3, 3, 255, 4, 4, 4, 255],
        };

        var padded = image.Padded(3, 3);

        (((int, int, int, int))((padded.Width, padded.Height, padded.OffsetX, padded.OffsetY)))
            .Should()
            .Be((2, 2, -1, -2));
        padded
            .Rgba.Should()
            .Equal([
                1,
                1,
                1,
                255,
                2,
                2,
                2,
                255,
                0,
                0,
                0,
                0,
                3,
                3,
                3,
                255,
                4,
                4,
                4,
                255,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
            ]);
    }

    [TestMethod]
    public void LoadingReadsEverySpriteOfTheObjectsByItsEntryAtItsOwnSize()
    {
        using var fake = Install(Payloads());

        var graphics = ObjectGraphics.Load(Open(fake));

        graphics.Sprites[1250].Width.Should().Be(3);
        graphics.Sprites[1251].Height.Should().Be(2);
        graphics.Sprites[1251].OffsetX.Should().Be(5);
        (graphics.Sprites[1250].Rgba.Length / 4).Should().Be(3 * 1);
        graphics.Sprites[1369].Width.Should().Be(3);
    }

    [TestMethod]
    public void TheTallestSpriteIsTheHeadroom()
    {
        using var fake = Install(Payloads());

        ObjectGraphics.Load(Open(fake)).Headroom.Should().Be(2);
    }

    [TestMethod]
    public void TheCastleSpriteIsEntry1428()
    {
        using var fake = Install(Payloads());

        var graphics = ObjectGraphics.Load(Open(fake));

        // Emulator: peek:44fd2f:4 prints 66B8B200, the stub of the building type 0xe0 loading the object number 0xB2
        // (178); the entry is that plus the 1250 of 0x44da4d (ADR 0008).
#pragma warning disable MSTEST0032 // The assertion pins the constant to its value.
        ObjectSprites.CastleEntry.Should().Be(1428);
#pragma warning restore MSTEST0032
        graphics.Sprites[ObjectSprites.CastleEntry].OffsetX.Should().Be(7);
    }

    [TestMethod]
    public void TheFlagSpriteIsRead()
    {
        using var fake = Install(Payloads(flag: true));

        var graphics = ObjectGraphics.Load(Open(fake));

        graphics.Sprites[ObjectSprites.FlagEntry].OffsetX.Should().Be(9);
    }

    [TestMethod]
    public void TheGoodsAndTheFlagsFurtherFramesAndTheWaterAreRead()
    {
        var payloads = Payloads();
        payloads[ObjectSprites.GoodEntry(Good.Log)!.Value] = Square(3, 1);
        payloads[ObjectSprites.FlagEntry + 3] = Square(2, 2);
        payloads[ObjectSprites.WaterFirstEntry] = Square(4, 4);
        using var fake = Install(payloads);

        var graphics = ObjectGraphics.Load(Open(fake));

        graphics.Sprites[ObjectSprites.GoodEntry(Good.Log)!.Value].OffsetX.Should().Be(3);
        graphics.Sprites[ObjectSprites.FlagEntry + 3].OffsetX.Should().Be(2);
        graphics.Sprites[ObjectSprites.WaterFirstEntry].OffsetX.Should().Be(4);
    }

    // Each player's flag waves through its own four frames after player 0's (docs/rules/flags.md), so the frames of players 1 to 3 are read
    // with their shadows.
    [TestMethod]
    public void TheFlagFramesOfEveryPlayerAreReadWithTheirShadows()
    {
        var payloads = Payloads();
        var last = ObjectSprites.FlagEntry + 4 * 3 + 3;
        payloads[ObjectSprites.FlagEntry + 4] = Square(5, 2);
        payloads[last] = Square(6, 2);
        payloads[last + ObjectGraphics.ShadowOffset] = ShadowMask();
        using var fake = Install(payloads, rows: 1700);

        var graphics = ObjectGraphics.Load(Open(fake));

        graphics.Sprites[ObjectSprites.FlagEntry + 4].OffsetX.Should().Be(5);
        graphics.Sprites[last].OffsetX.Should().Be(6);
        graphics.Shadows.ContainsKey(last).Should().BeTrue();
    }

    [TestMethod]
    public void TheHutSpriteIsRead()
    {
        var payloads = Payloads();
        payloads[ObjectSprites.WoodcutterEntry] = Square(11, 3);
        using var fake = Install(payloads);

        var graphics = ObjectGraphics.Load(Open(fake));

        // Emulator: peek:44e63b:4 prints 66B8A800, the stub the jump table at 0x44e3aa reaches for the building type 2 (the
        // woodcutter's hut) loading the object number 0xA8 (168); the entry is that plus the 1250 of 0x44da4d (ADR 0008).
#pragma warning disable MSTEST0032 // The assertion pins the constant to its value.
        ObjectSprites.WoodcutterEntry.Should().Be(1418);
#pragma warning restore MSTEST0032
        graphics.Sprites[ObjectSprites.WoodcutterEntry].OffsetX.Should().Be(11);
    }

    // A site draws the scaffold of its type (docs/rules/construction.md, "Drawing a site"), so both scaffolds are read with their shadows.
    [TestMethod]
    public void TheScaffoldSpritesAreRead()
    {
        var payloads = Payloads();
        payloads[ObjectSprites.ScaffoldSmallEntry] = Square(6, 2);
        payloads[ObjectSprites.ScaffoldLargeEntry] = Square(8, 2);
        payloads[ObjectSprites.ScaffoldSmallEntry + ObjectGraphics.ShadowOffset] = ShadowMask();
        using var fake = Install(payloads, rows: 1700);

        var graphics = ObjectGraphics.Load(Open(fake));

        graphics.Sprites[ObjectSprites.ScaffoldSmallEntry].OffsetX.Should().Be(6);
        graphics.Sprites[ObjectSprites.ScaffoldLargeEntry].OffsetX.Should().Be(8);
        graphics.Shadows.ContainsKey(ObjectSprites.ScaffoldSmallEntry).Should().BeTrue();
    }

    [TestMethod]
    public void AnAbsentEntryHasNoSprite()
    {
        using var fake = Install(Payloads());

        var graphics = ObjectGraphics.Load(Open(fake));

        graphics.Sprites.ContainsKey(1300).Should().BeFalse();
    }

    [TestMethod]
    public void AnArchiveWithNoObjectSpriteIsRefusedWithAMessage()
    {
        using var fake = Install(new Dictionary<int, byte[]> { [3] = new byte[768] });

        var problem = FluentActions
            .Invoking(() => ObjectGraphics.Load(Open(fake)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        problem.Message.Should().Contain("no object sprite");
        problem.Message.Should().Contain("1250");
    }

    [TestMethod]
    public void AnUnreadableSpriteNamesItsEntry()
    {
        var payloads = Payloads();
        payloads[1260] = [1, 2, 3];
        using var fake = Install(payloads);

        var problem = FluentActions
            .Invoking(() => ObjectGraphics.Load(Open(fake)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        problem.Message.Should().Contain("entry 1260");
    }

    [TestMethod]
    public void AMissingArchiveIsAnErrorThatNamesIt()
    {
        using var fake = new FakeInstall();

        var problem = FluentActions
            .Invoking(() => ObjectGraphics.Load(Open(fake)))
            .Should()
            .ThrowExactly<FileNotFoundException>()
            .Which;

        problem.Message.Should().Contain(Archive);
    }

    [TestMethod]
    public void TheShadowOfAnObjectIsTheMaskAtItsEntryPlus250AndTheGoodsAndWaterHaveNone()
    {
        var payloads = Payloads();
        payloads[1250 + ObjectGraphics.ShadowOffset] = ShadowMask();
        payloads[ObjectSprites.GoodEntry(Good.Log)!.Value + ObjectGraphics.ShadowOffset] = ShadowMask();
        using var fake = Install(payloads, rows: 1700);

        var graphics = ObjectGraphics.Load(Open(fake));

        graphics.Shadows[1250].Width.Should().Be(2);
        graphics.Shadows.ContainsKey(1251).Should().BeFalse();
        graphics.Shadows.ContainsKey(ObjectSprites.GoodEntry(Good.Log)!.Value).Should().BeFalse();
        graphics.Shadows.ContainsKey(ObjectSprites.WaterFirstEntry).Should().BeFalse();
    }

    [TestMethod]
    public void AnArchiveWithNoShadowMaskLoadsWithNoShadows()
    {
        using var fake = Install(Payloads());

        var graphics = ObjectGraphics.Load(Open(fake));

        graphics.Shadows.Should().BeEmpty();
        graphics.Sprites.Should().NotBeEmpty();
    }

    [TestMethod]
    public void AnUnreadableShadowMaskNamesItAndItsEntry()
    {
        var payloads = Payloads();
        payloads[1250 + ObjectGraphics.ShadowOffset] = [1, 2, 3];
        using var fake = Install(payloads, rows: 1700);

        var problem = FluentActions
            .Invoking(() => ObjectGraphics.Load(Open(fake)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        problem.Message.Should().Contain("the shadow mask");
        problem.Message.Should().Contain("entry 1500");
    }

    [TestMethod]
    public void AShadowMaskCoversItsPixelsInTheShadowColor()
    {
        var mask = new Mask
        {
            Header = new GraphicHeader
            {
                First = 0,
                Second = 0,
                Width = 2,
                Height = 1,
                OffsetX = 3,
                OffsetY = -4,
            },
            Covered = [false, true],
        };

        var image = ObjectImages.Shadow(mask, PaletteFile.Read(Palette()));

        image.Rgba.Should().Equal([0, 0, 0, 0, 36, 0, 0, 255]);
        image.OffsetX.Should().Be(3);
        image.OffsetY.Should().Be(-4);
    }
}
