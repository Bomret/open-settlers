using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class SpriteKindTests
{
    static readonly string[] Files = ["loca/SPAD.PA", "loca/SPAE.PA", "loca/SPAF.PA"];

    // Width 2, height 1: one drawn pixel of index 1 on the right, offsets -5 and -6.
    static byte[] Sprite() => GraphicEntries.Entry(1, 0, 2, 1, -5, -6, [1, 1, 1, 0, 0]);

    static FakeInstall InstallWith(byte[] archive)
    {
        var fake = new FakeInstall();
        foreach (var file in Files)
        {
            fake.Put(file, archive);
        }

        return fake;
    }

    static List<Asset> List(FakeInstall fake)
    {
        Install.TryOpen(fake.Root, out var install, out _);
        var all = AssetKind.Discover().OfType<ArchiveEntryKind>().ToList();

        return [.. new SpriteKind().Enumerate(install!, all)];
    }

    static SpritePreview Preview(int entry, int rows = 4000)
    {
        using var fake = InstallWith(
            ArchiveBytes.Build(rows, new Dictionary<int, byte[]> { [entry] = Sprite(), [3] = Palette() })
        );

        return (SpritePreview)List(fake).First(a => a.File == Files[0] && a.Entry == entry.ToString()).Load();
    }

    // Color 1 is (63, 0, 0) at 6 bits, color 31 (0, 63, 0), color 64 (0, 0, 63).
    static byte[] Palette()
    {
        var bytes = new byte[768];
        bytes[3] = 0xFC;
        bytes[31 * 3 + 1] = 0xFC;
        bytes[64 * 3 + 2] = 0xFC;

        return bytes;
    }

    // The bases and ends come from the call sites in docs/rules/graphics-images.md, not from the Ranges table.
    [TestMethod]
    [DataRow(321)]
    [DataRow(372)]
    [DataRow(448)]
    [DataRow(455)]
    [DataRow(456)]
    [DataRow(471)]
    [DataRow(472)]
    [DataRow(473)]
    [DataRow(474)]
    [DataRow(481)]
    [DataRow(482)]
    [DataRow(490)]
    [DataRow(493)]
    [DataRow(495)]
    [DataRow(502)]
    [DataRow(517)]
    [DataRow(521)]
    [DataRow(610)]
    [DataRow(619)]
    [DataRow(750)]
    [DataRow(793)]
    [DataRow(810)]
    [DataRow(853)]
    [DataRow(1250)]
    [DataRow(1273)]
    [DataRow(1314)]
    [DataRow(1362)]
    [DataRow(1378)]
    [DataRow(1443)]
    [DataRow(1850)]
    [DataRow(2390)]
    [DataRow(2500)]
    [DataRow(2670)]
    [DataRow(2701)]
    [DataRow(2740)]
    [DataRow(2965)]
    [DataRow(3000)]
    [DataRow(3010)]
    [DataRow(3032)]
    [DataRow(3040)]
    [DataRow(3150)]
    [DataRow(3450)]
    [DataRow(3738)]
    [DataRow(3764)]
    [DataRow(3768)]
    [DataRow(3779)]
    public void TheSpriteKindClaimsTheFirstAndLastEntryThatACallSiteReaches(int entry)
    {
        new SpriteKind().Claims(entry).Should().BeTrue();
    }

    [TestMethod]
    public void TheSpriteKindClaimsEveryEntryOfTheSixStepRangeOnlyAtItsSources()
    {
        var kind = new SpriteKind();

        kind.Claims(3456).Should().BeTrue();
        kind.Claims(3732).Should().BeTrue();
        kind.Claims(3457).Should().BeFalse();
        kind.Claims(3461).Should().BeFalse();
    }

    [TestMethod]
    [DataRow(320)]
    [DataRow(1597)]
    [DataRow(1598)]
    [DataRow(1500)]
    [DataRow(373)]
    [DataRow(447)]
    [DataRow(494)]
    [DataRow(522)]
    [DataRow(630)]
    [DataRow(645)]
    [DataRow(794)]
    [DataRow(854)]
    [DataRow(2391)]
    [DataRow(2499)]
    [DataRow(3041)]
    [DataRow(3999)]
    [DataRow(3880)]
    [DataRow(3780)]
    [DataRow(260)]
    [DataRow(1363)]
    [DataRow(3451)]
    [DataRow(3765)]
    public void TheSpriteKindClaimsNoEntryNextToItsRangesOrOneNoRoutineIsKnownToRead(int entry)
    {
        new SpriteKind().Claims(entry).Should().BeFalse();
    }

    [TestMethod]
    public void TheSpriteKindClaimsNoAliasDestinationAndNoEntryOfAnotherImageKind()
    {
        var kind = new SpriteKind();
        var others = new ArchiveEntryKind[] { new PaletteKind(), new RawImageKind() };
        var destinations = ArchiveFile
            .Read(ArchiveBytes.Build(4000, Enumerable.Range(1, 3999).ToDictionary(n => n, _ => new byte[] { 1 })))
            .Entries.Where(e => e.AliasOf != null);

        destinations.Any(e => kind.Claims(e.Number)).Should().BeFalse();
        Enumerable
            .Range(1, ushort.MaxValue)
            .Any(n => kind.Claims(n) && others.Any(o => o.Claims(n)))
            .Should()
            .BeFalse();
    }

    [TestMethod]
    public void ASpriteIsPreviewedAsItsSizeOffsetsAndRgbaWithTheBackgroundTransparent()
    {
        var preview = Preview(610);

        preview.Width.Should().Be(2);
        preview.Height.Should().Be(1);
        preview.OffsetX.Should().Be(-5);
        preview.OffsetY.Should().Be(-6);
        preview.Rgba.Should().Equal([0, 0, 0, 0, 252, 0, 0, 255]);
        preview.OneColor.Should().BeNull();
    }

    [TestMethod]
    public void ASpriteTheProgramDrawsInOneColorIsPreviewedInThatColor()
    {
        var preview = Preview(750);

        preview.OneColor.Should().Be(31);
        preview.Rgba.Should().Equal([0, 0, 0, 0, 0, 252, 0, 255]);
    }

    [TestMethod]
    public void AnOverlayOfAPlayerColoredSettlerIsPreviewedInTheFirstPlayersColor()
    {
        var preview = Preview(2500);

        preview.OneColor.Should().Be(0x40);
        preview.Rgba.Should().Equal([0, 0, 0, 0, 0, 0, 252, 255]);
    }

    [TestMethod]
    public void AnOverlayWithNoDrawnPixelIsPreviewedAsATransparentImageOfItsSize()
    {
        using var fake = InstallWith(
            ArchiveBytes.Build(
                4000,
                new Dictionary<int, byte[]> { [3010] = GraphicEntries.Entry(1, 0, 2, 1, 0, 0, [0, 0]), [3] = Palette() }
            )
        );

        var preview = (SpritePreview)List(fake).First(a => a.File == Files[0] && a.Entry == "3010").Load();

        preview.Width.Should().Be(2);
        preview.Rgba.Should().Equal(new byte[8]);
    }

    [TestMethod]
    public void TheFiguresOf1850To2390AreDrawnInTheirOwnColorsAndTheOverlaysInThePlayerColor()
    {
        SpriteKind.OneColorOf(1850).Should().BeNull();
        SpriteKind.OneColorOf(2390).Should().BeNull();
        SpriteKind.OneColorOf(2500).Should().Be(0x40);
        SpriteKind.OneColorOf(3040).Should().Be(0x40);
        SpriteKind.OneColorOf(3041).Should().BeNull();
    }

    [TestMethod]
    public void TheShadowFontIsDrawnInColorOne()
    {
        Preview(810).OneColor.Should().Be(1);
        SpriteKind.OneColorOf(853).Should().Be(1);
        SpriteKind.OneColorOf(854).Should().BeNull();
    }

    [TestMethod]
    public void AnAliasOfASpriteIsListedAsTheSpriteItRepeats()
    {
        using var fake = InstallWith(
            ArchiveBytes.Build(3800, new Dictionary<int, byte[]> { [3450] = Sprite(), [3] = Palette() })
        );

        var alias = List(fake).First(a => a.File == Files[0] && a.Entry == "3451");

        alias.IsAlias.Should().BeTrue();
        ((SpritePreview)alias.Load()).Width.Should().Be(2);
    }

    [TestMethod]
    public void ARowThatOverrunsTheWidthIsUnreadableWithFileEntryAndReasonAndTheNextSpriteStillLoads()
    {
        var overrun = GraphicEntries.Entry(1, 0, 1, 1, 0, 0, [0, 2, 1, 1, 0, 0]);
        using var fake = InstallWith(
            ArchiveBytes.Build(
                700,
                new Dictionary<int, byte[]>
                {
                    [610] = overrun,
                    [611] = Sprite(),
                    [3] = Palette(),
                }
            )
        );

        var assets = List(fake).Where(a => a.File == Files[0]).ToList();

        var failure = FluentActions
            .Invoking(() => assets.Single(a => a.Entry == "610").Load())
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        failure.Message.Should().Contain("past the width 1");
        assets.Single(a => a.Entry == "611").Load().Should().BeAssignableTo<SpritePreview>();
    }

    [TestMethod]
    public void ASpriteWhoseArchiveHasNoPaletteIsUnreadableAndNamesThePalette()
    {
        using var fake = InstallWith(ArchiveBytes.Build(700, new Dictionary<int, byte[]> { [610] = Sprite() }));

        var asset = List(fake).First(a => a.Entry == "610");

        var failure = FluentActions.Invoking(() => asset.Load()).Should().ThrowExactly<InvalidDataException>().Which;
        failure.Message.Should().Contain("no entry 3");
    }

    [TestMethod]
    public void TheSpriteKindRegistersItselfThroughDiscover()
    {
        AssetKind.Discover().Select(k => k.Name).ToList().Should().Contain("sprite");
    }
}
