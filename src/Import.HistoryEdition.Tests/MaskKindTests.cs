using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class MaskKindTests
{
    static readonly string[] Files = ["loca/SPAD.PA", "loca/SPAE.PA", "loca/SPAF.PA"];

    static FakeInstall InstallWith(byte[] archive)
    {
        var fake = new FakeInstall();
        foreach (var file in Files)
        {
            fake.Put(file, archive);
        }

        return fake;
    }

    static List<Asset> List<T>(FakeInstall fake)
        where T : ArchiveEntryKind, new()
    {
        Install.TryOpen(fake.Root, out var install, out _);
        var all = AssetKind.Discover().OfType<ArchiveEntryKind>().ToList();

        return [.. new T().Enumerate(install!, all)];
    }

    // Colors 0x40 and 0x80 are red and green, color 1 is blue.
    static byte[] Palette()
    {
        var bytes = new byte[768];
        bytes[0x40 * 3] = 0xFC;
        bytes[0x80 * 3 + 1] = 0xFC;
        bytes[3 + 2] = 0xFC;

        return bytes;
    }

    // A 2 x 1 mask that covers its second pixel.
    static byte[] Mask() => GraphicEntries.MaskEntry(2, 1, 1, 1, 0, 0);

    static MaskKind Kind => new();

    [TestMethod]
    public void TheMaskKindClaimsTheEntriesOfTheShadowsAndOfTheTexturedFill()
    {
        var claimed = Enumerable.Range(1, ushort.MaxValue).Where(Kind.Claims).ToList();

        claimed
            .Should()
            .Equal(
                new[] { 4 }
                    .Concat(Enumerable.Range(60, 162))
                    .Concat(Enumerable.Range(230, 27))
                    .Concat(Enumerable.Range(1500, 113))
                    .Concat([1619])
                    .Concat(Enumerable.Range(1628, 18))
                    .Concat(Enumerable.Range(1652, 20))
                    .Concat(Enumerable.Range(1674, 20))
                    .ToList()
            );
    }

    [TestMethod]
    [DataRow(3)]
    [DataRow(5)]
    [DataRow(59)]
    [DataRow(222)]
    [DataRow(229)]
    [DataRow(257)]
    [DataRow(260)]
    [DataRow(1499)]
    [DataRow(1620)]
    [DataRow(1627)]
    [DataRow(1646)]
    [DataRow(1651)]
    [DataRow(1672)]
    [DataRow(1673)]
    [DataRow(1694)]
    [DataRow(1750)]
    public void TheMaskKindClaimsNoEntryNextToItsRanges(int entry)
    {
        Kind.Claims(entry).Should().BeFalse();
    }

    [TestMethod]
    public void TheMaskKindClaimsNoAliasDestination()
    {
        var destinations = ArchiveFile
            .Read(ArchiveBytes.Build(4000, Enumerable.Range(1, 3999).ToDictionary(n => n, _ => new byte[] { 1 })))
            .Entries.Where(e => e.AliasOf != null);

        destinations.Any(e => Kind.Claims(e.Number)).Should().BeFalse();
    }

    [TestMethod]
    public void TheMaskKindClaimsNoEntryOfTheRawImagesOrThePalettes()
    {
        var others = new ArchiveEntryKind[] { new RawImageKind(), new PaletteKind(), new FillTextureKind() };

        Enumerable
            .Range(1, ushort.MaxValue)
            .Any(n => Kind.Claims(n) && others.Any(k => k.Claims(n)))
            .Should()
            .BeFalse();
    }

    [TestMethod]
    [DataRow(4, 0, 252, 0)]
    [DataRow(1500, 0, 252, 0)]
    [DataRow(1645, 0, 252, 0)]
    [DataRow(1693, 0, 252, 0)]
    [DataRow(60, 252, 0, 0)]
    [DataRow(221, 252, 0, 0)]
    [DataRow(230, 252, 0, 0)]
    [DataRow(256, 252, 0, 0)]
    public void EachRangeIsDrawnInTheColorTheProgramStoresForIt(int entry, int red, int green, int blue)
    {
        var covered = Preview(entry).Rgba.Skip(4).Take(4);

        covered.ToArray().Should().Equal([(byte)red, (byte)green, (byte)blue, 255]);
    }

    static RawImagePreview Preview(int entry)
    {
        using var fake = InstallWith(
            ArchiveBytes.Build(2000, new Dictionary<int, byte[]> { [3] = Palette(), [entry] = Mask() })
        );

        return (RawImagePreview)
            List<MaskKind>(fake).First(a => a.File == Files[0] && a.Entry == entry.ToString()).Load();
    }

    [TestMethod]
    public void AShadowIsDrawnAloneInPaletteColor0x80WithItsSizeAndTransparentElsewhere()
    {
        var preview = Preview(1500);

        preview.Width.Should().Be(2);
        preview.Height.Should().Be(1);
        preview.Rgba.Should().Equal([0, 252, 0, 0, 0, 252, 0, 255]);
    }

    [TestMethod]
    public void TheShadowOfEntry4IsDrawnInPaletteColor0x80()
    {
        Preview(4).Rgba.Should().Equal([0, 252, 0, 0, 0, 252, 0, 255]);
    }

    [TestMethod]
    public void ATexturedFillMaskIsDrawnAloneInTheFirstPlayersColor()
    {
        Preview(60).Rgba.Should().Equal([252, 0, 0, 0, 252, 0, 0, 255]);
    }

    [TestMethod]
    public void TheSummaryNamesTheEntryTheKindOfMaskAndTheColor()
    {
        Preview(1500).Summary.Should().Contain("shadow");
        Preview(1500).Summary.Should().Contain("0x80");
        Preview(60).Summary.Should().Contain("textured fill");
        Preview(60).Summary.Should().Contain("0x40");
    }

    [TestMethod]
    public void AnAliasOfAShadowIsListedWithItsSourceAndDrawnAsItsSource()
    {
        using var fake = InstallWith(
            ArchiveBytes.Build(2000, new Dictionary<int, byte[]> { [3] = Palette(), [1602] = Mask() })
        );

        var alias = List<MaskKind>(fake).First(a => a.File == Files[0] && a.Entry == "1613");

        alias.IsAlias.Should().BeTrue();
        alias.Load().Should().BeAssignableTo<RawImagePreview>();
    }

    [TestMethod]
    public void AMaskWhoseRunOverrunsTheWidthIsUnreadableWithItsFileAndEntryAndTheNextMaskStillLoads()
    {
        using var fake = InstallWith(
            ArchiveBytes.Build(
                2000,
                new Dictionary<int, byte[]>
                {
                    [3] = Palette(),
                    [60] = GraphicEntries.MaskEntry(2, 1, 1, 2, 0, 0),
                    [61] = Mask(),
                }
            )
        );

        var assets = List<MaskKind>(fake).Where(a => a.File == Files[1]).ToList();

        var failure = FluentActions
            .Invoking(() => assets.Single(a => a.Entry == "60").Load())
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        failure.Message.Should().Contain("width 2");
        assets.Single(a => a.Entry == "60").File.Should().Be(Files[1]);
        assets.Single(a => a.Entry == "61").Load().Should().BeAssignableTo<RawImagePreview>();
    }

    [TestMethod]
    public void AMaskWhoseStreamEndsPastTheEntryIsUnreadable()
    {
        using var fake = InstallWith(
            ArchiveBytes.Build(
                2000,
                new Dictionary<int, byte[]> { [3] = Palette(), [1500] = GraphicEntries.MaskEntry(2, 2, 0, 2, 0, 0) }
            )
        );

        var asset = List<MaskKind>(fake).First(a => a.Entry == "1500");

        var failure = FluentActions.Invoking(() => asset.Load()).Should().ThrowExactly<InvalidDataException>().Which;
        failure.Message.Should().Contain("past the end");
    }

    [TestMethod]
    public void AMaskOfAnArchiveWithNoPaletteIsUnreadableAndNamesThePalette()
    {
        using var fake = InstallWith(ArchiveBytes.Build(2000, new Dictionary<int, byte[]> { [1500] = Mask() }));

        var asset = List<MaskKind>(fake).First(a => a.Entry == "1500");

        var failure = FluentActions.Invoking(() => asset.Load()).Should().ThrowExactly<InvalidDataException>().Which;
        failure.Message.Should().Contain("no entry 3");
    }

    [TestMethod]
    public void TheMaskKindRegistersItselfThroughDiscover()
    {
        AssetKind.Discover().Select(k => k.Name).ToList().Should().Contain("mask");
    }

    [TestMethod]
    public void TheFillTextureKindClaimsTheTexturesTheFillReads()
    {
        var claimed = Enumerable.Range(1, ushort.MaxValue).Where(new FillTextureKind().Claims).ToList();

        claimed.Should().Equal(Enumerable.Range(260, 33).Concat(Enumerable.Range(300, 10)).ToList());
    }

    [TestMethod]
    public void AFillTextureIsPreviewedOpaqueInTheGamesPalette()
    {
        using var fake = InstallWith(
            ArchiveBytes.Build(
                400,
                new Dictionary<int, byte[]>
                {
                    [3] = Palette(),
                    [260] = GraphicEntries.Entry(1, 0, 2, 1, 0, 0, [0x40, 1]),
                }
            )
        );

        var preview = (RawImagePreview)List<FillTextureKind>(fake).First(a => a.Entry == "260").Load();

        preview.Width.Should().Be(2);
        preview.Rgba.Should().Equal([252, 0, 0, 255, 0, 0, 252, 255]);
    }

    [TestMethod]
    public void AFillTextureWhoseSizeDoesNotMatchItsWidthAndHeightIsUnreadable()
    {
        using var fake = InstallWith(
            ArchiveBytes.Build(
                400,
                new Dictionary<int, byte[]> { [3] = Palette(), [300] = GraphicEntries.Entry(1, 0, 2, 2, 0, 0, [1]) }
            )
        );

        var failure = FluentActions
            .Invoking(() => List<FillTextureKind>(fake).First(a => a.Entry == "300").Load())
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        failure.Message.Should().Contain("2 x 2");
    }
}
