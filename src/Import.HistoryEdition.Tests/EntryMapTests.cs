using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;

namespace OpenSettlers.Tests;

/// <summary>The entries the other kinds leave: rule data, the sprites drawn over color 8, and the entries no routine reads.</summary>
[TestClass]
public sealed class EntryMapTests
{
    const int Rows = 4000;

    static readonly string[] Files = ["loca/SPAD.PA", "loca/SPAE.PA", "loca/SPAF.PA"];

    static FakeInstall InstallWith(Dictionary<int, byte[]> payloads)
    {
        var archive = ArchiveBytes.Build(Rows, payloads);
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

    static IEnumerable<int> Claimed<T>()
        where T : ArchiveEntryKind, new()
    {
        var kind = new T();

        return Enumerable.Range(1, ushort.MaxValue).Where(kind.Claims);
    }

    [TestMethod]
    public void TheRuleDataKindClaimsEntryTwoOnly()
    {
        Claimed<RuleDataKind>().ToList().Should().Equal([2]);
    }

    [TestMethod]
    public void RuleDataIsListedWithItsLocationAndMeaningPendingAndHasNoBytePreview()
    {
        using var fake = InstallWith(new Dictionary<int, byte[]> { [2] = new byte[12] });

        var asset = List<RuleDataKind>(fake).First(a => a.File == Files[1]);

        asset.Kind.Should().Be("rule data");
        asset.Name.Should().Contain("entry 2");
        asset.Name.Should().Contain("size 12");
        asset.Name.Should().Contain("offset 32000");
        asset.Name.Should().Contain("meaning pending");
        var preview = asset.Load();
        var located = preview.Should().BeAssignableTo<LocatedEntryPreview>().Which;
        located.Number.Should().Be(2);
        located.Offset.Should().Be(32000u);
        located.Size.Should().Be(12u);
        preview.Summary.Should().Contain("meaning pending");
        preview.Summary.Should().Contain("size 12");
    }

    [TestMethod]
    public void TheUnreadKindClaimsTheEntriesNoRoutineReads()
    {
        Claimed<UnreadEntryKind>()
            .ToList()
            .Should()
            .Equal(new[] { 494 }.Concat(Enumerable.Range(3900, 95)).Concat([3999]).ToList());
    }

    [TestMethod]
    public void AnUnreadEntryIsListedWithItsLocationAndNotReadByTheProgramAndHasNoBytePreview()
    {
        using var fake = InstallWith(new Dictionary<int, byte[]> { [3990] = new byte[5], [3999] = [1, 2] });

        var assets = List<UnreadEntryKind>(fake).Where(a => a.File == Files[2]).ToList();

        assets.Select(a => a.Entry).ToList().Should().Equal(["3990", "3999"]);
        assets[0].Name.Should().Contain("offset 32000");
        assets[0].Name.Should().Contain("size 5");
        assets[0].Name.Should().Contain("not read by the program");
        var preview = assets[1].Load();
        preview.Should().BeAssignableTo<LocatedEntryPreview>();
        preview.Summary.Should().Contain("not read by the program");
        preview.Summary.Should().Contain("size 2");
    }

    [TestMethod]
    public void TheOverColor8SpriteKindClaimsTheSixteenEntriesFrom630()
    {
        Claimed<SpriteOverColor8Kind>().ToList().Should().Equal(Enumerable.Range(630, 16).ToList());
    }

    [TestMethod]
    public void ASpriteOverColor8IsDecodedAsASpriteInTheGamePalette()
    {
        var palette = new byte[768];
        palette[2 * 3] = 0xFC;
        // Row 1: skip 1, one pixel of color 2; row 2: nothing drawn.
        var sprite = GraphicEntries.Entry(1, 0, 2, 2, 0, 0, [1, 1, 2, 0, 0, 0, 0, 0]);
        using var fake = InstallWith(new Dictionary<int, byte[]> { [3] = palette, [630] = sprite });

        var preview = (SpritePreview)List<SpriteOverColor8Kind>(fake).First(a => a.File == Files[0]).Load();

        preview.Width.Should().Be(2);
        preview.Rgba.Skip(4).Take(4).ToArray().Should().Equal([0xFC, 0, 0, 255]);
        ((int)preview.Rgba[3]).Should().Be(0);
        preview.Summary.Should().Contain("color 8");
    }

    [TestMethod]
    public void ACorruptSpriteOverColor8FailsWithItsReason()
    {
        using var fake = InstallWith(new Dictionary<int, byte[]> { [3] = new byte[768], [630] = [1, 2, 3] });

        var asset = List<SpriteOverColor8Kind>(fake).First(a => a.File == Files[0]);

        FluentActions.Invoking(() => asset.Load()).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    [DataRow(2, "rule data")]
    [DataRow(448, "sprite")]
    [DataRow(472, "sprite")]
    [DataRow(482, "sprite")]
    [DataRow(490, "sprite")]
    [DataRow(493, "sprite")]
    [DataRow(494, "unread")]
    [DataRow(495, "sprite")]
    [DataRow(502, "sprite")]
    [DataRow(517, "sprite")]
    [DataRow(521, "sprite")]
    [DataRow(630, "sprite over color 8")]
    [DataRow(645, "sprite over color 8")]
    [DataRow(3901, "unread")]
    [DataRow(3994, "unread")]
    [DataRow(3999, "unread")]
    public void EachRemainingEntryHasExactlyOneKind(int entry, string kind)
    {
        var all = AssetKind.Discover().OfType<ArchiveEntryKind>().ToList();

        ArchiveEntryKind.ClaimedBy(entry, all).ToArray().Should().Equal([kind]);
    }
}
