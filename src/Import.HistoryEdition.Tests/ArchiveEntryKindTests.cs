using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class ArchiveEntryKindTests
{
    const int Rows = 3768;

    static readonly string[] Files = ["loca/SPAD.PA", "loca/SPAE.PA", "loca/SPAF.PA"];

    // A kind that claims the entries first to last. It has no parameterless constructor, so Discover skips it.
    sealed class ClaimingKind(string name, int first, int last) : ArchiveEntryKind
    {
        public override string Name => name;

        public override bool Claims(int entry) => entry >= first && entry <= last;

        protected override Preview Read(Archive archive, ArchiveEntry entry, ReadOnlyMemory<byte> data) =>
            new ClaimedPreview { Summary = $"{data.Length} bytes", Entry = entry };
    }

    sealed record ClaimedPreview : Preview
    {
        public required ArchiveEntry Entry { get; init; }
    }

    static FakeInstall InstallWith(byte[] archive)
    {
        var fake = new FakeInstall();
        foreach (var file in Files)
        {
            fake.Put(file, archive);
        }

        return fake;
    }

    static Install Open(FakeInstall fake)
    {
        Install.TryOpen(fake.Root, out var install, out _);

        return install!;
    }

    static byte[] Small() =>
        ArchiveBytes.Build(
            8,
            new Dictionary<int, byte[]>
            {
                [1] = [1],
                [2] = [2, 2],
                [3] = new byte[768],
                [5] = [5],
            }
        );

    static List<Asset> List(ArchiveEntryKind kind, FakeInstall fake, params ArchiveEntryKind[] others) =>
        [.. kind.Enumerate(Open(fake), [kind, .. others])];

    [TestMethod]
    public void AKindListsItsClaimedPresentEntriesOfEachArchiveInEntryOrder()
    {
        using var fake = InstallWith(Small());

        var assets = List(new ClaimingKind("palette", 2, 3), fake);

        assets
            .Select(a => (a.File, a.Entry!))
            .ToList()
            .Should()
            .Equal(Files.SelectMany(f => new[] { (f, "2"), (f, "3") }).ToList());
        assets.All(a => a.Kind == "palette").Should().BeTrue();
    }

    [TestMethod]
    public void AnAbsentEntryIsListedByNoKind()
    {
        using var fake = InstallWith(Small());

        var assets = List(new ClaimingKind("all", 1, 7), fake);

        assets.Select(a => a.Entry).ToList().Should().NotContain("4");
        assets.Count.Should().Be(4 * 3);
    }

    [TestMethod]
    public void ALoadedEntryHandsTheKindItsDataAndItsSlot()
    {
        using var fake = InstallWith(Small());

        var preview = (ClaimedPreview)List(new ClaimingKind("palette", 3, 3), fake)[0].Load();

        preview.Summary.Should().Be("768 bytes");
        preview.Entry.Number.Should().Be(3);
    }

    [TestMethod]
    public void AnAliasIsListedAsTheEntryItRepeatsAndCountsAsAnAlias()
    {
        using var fake = InstallWith(ArchiveBytes.Build(Rows, new Dictionary<int, byte[]> { [1352] = [4, 4] }));

        var assets = List(new ClaimingKind("sprite", 1352, 1352), fake).Where(a => a.File == Files[0]).ToList();

        assets.Count.Should().Be(7);
        assets[0].IsAlias.Should().BeFalse();
        assets.Skip(1).All(a => a.IsAlias).Should().BeTrue();
        assets.Select(a => a.Entry).ToList().Should().Equal(["1352", "1363", "1364", "1365", "1366", "1367", "1368"]);
        assets[1].Name.Should().Contain("1352");
        assets[1].Load().Summary.Should().Be("2 bytes");
    }

    [TestMethod]
    public void AnEntryPastTheEndFailsOnItsOwnWithTheEntryAndTheOtherEntriesStillLoad()
    {
        var bytes = Small();
        ArchiveBytes.Put(bytes, 2 * 8, 900);
        using var fake = InstallWith(bytes);

        var assets = List(new ClaimingKind("all", 1, 7), fake).Where(a => a.File == Files[0]).ToList();

        var failure = FluentActions
            .Invoking(() => assets.Single(a => a.Entry == "2").Load())
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        failure.Message.Should().Contain("entry 2");
        assets.Single(a => a.Entry == "1").Load().Summary.Should().Be("1 bytes");
    }

    [TestMethod]
    public void AnEntryClaimedByTwoKindsFailsInBothAndNamesBoth()
    {
        using var fake = InstallWith(Small());
        var first = new ClaimingKind("palette", 1, 3);
        var second = new ClaimingKind("sprite", 3, 4);

        var shared = List(first, fake, second).Single(a => a.File == Files[0] && a.Entry == "3");

        var failure = FluentActions.Invoking(() => shared.Load()).Should().ThrowExactly<InvalidDataException>().Which;
        failure.Message.Should().Contain("palette");
        failure.Message.Should().Contain("sprite");
        failure.Message.Should().Contain("entry 3");
    }

    [TestMethod]
    public void AnEntryNoKindClaimsIsListedByTheUnrecoveredKindWithItsLocationAndFailsWithTheReason()
    {
        using var fake = InstallWith(Small());
        var palette = new ClaimingKind("palette", 3, 3);
        var unrecovered = new UnrecoveredEntryKind();

        var assets = List(unrecovered, fake, palette).Where(a => a.File == Files[1]).ToList();

        assets.Select(a => a.Entry).ToList().Should().Equal(["1", "2", "5"]);
        assets[1].Name.Should().Contain("size 2");
        assets[1].Name.Should().Contain("offset 65");
        var failure = FluentActions
            .Invoking(() => assets[1].Load())
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        failure.Message.Should().Contain("entry 2");
        failure.Message.Should().Contain("no kind");
    }

    [TestMethod]
    public void AnAliasOfAClaimedEntryIsClaimedWithItAndNotUnrecovered()
    {
        using var fake = InstallWith(ArchiveBytes.Build(Rows, new Dictionary<int, byte[]> { [1352] = [4] }));

        var assets = List(new UnrecoveredEntryKind(), fake, new ClaimingKind("sprite", 1352, 1352));

        assets.Count.Should().Be(0);
    }

    [TestMethod]
    public void ACorruptTableIsOneFailingAssetOfTheFileInEveryKind()
    {
        using var fake = InstallWith(Small());
        fake.Put(Files[1], Small()[..20]);
        var palette = new ClaimingKind("palette", 1, 7);
        var unrecovered = new UnrecoveredEntryKind();

        foreach (var kind in new ArchiveEntryKind[] { palette, unrecovered })
        {
            var failing = List(kind, fake, palette, unrecovered).Single(a => a.File == Files[1]);
            failing.Entry.Should().BeNull();
            FluentActions
                .Invoking(() => failing.Load())
                .Should()
                .ThrowExactly<InvalidDataException>()
                .Which.Message.Should()
                .Contain("table");
        }
    }

    [TestMethod]
    public void AMissingArchiveIsOneFailingAssetOfTheFileFromTheUnrecoveredKind()
    {
        using var fake = new FakeInstall().Put(Files[0], Small()).Put(Files[1], Small());

        var failing = List(new UnrecoveredEntryKind(), fake).Single(a => a.File == Files[2]);

        var failure = FluentActions.Invoking(() => failing.Load()).Should().ThrowExactly<FileNotFoundException>().Which;
        failure.Message.Should().Contain(Files[2]);
    }

    [TestMethod]
    public void NoEntryOfTheArchiveIsClaimedByMoreThanOneDiscoveredKind()
    {
        var all = AssetKind.Discover().OfType<ArchiveEntryKind>().ToList();

        var doubled = Enumerable
            .Range(1, ushort.MaxValue)
            .Where(entry => ArchiveEntryKind.ClaimedBy(entry, all).Count > 1)
            .Select(entry => $"{entry}: {string.Join(", ", ArchiveEntryKind.ClaimedBy(entry, all))}")
            .ToList();

        doubled.Should().BeEmpty(because: string.Join("; ", doubled));
    }

    [TestMethod]
    public void NoDiscoveredKindClaimsAnAliasDestination()
    {
        var all = AssetKind.Discover().OfType<ArchiveEntryKind>().ToList();
        var sources = Enumerable.Range(1, Rows - 1).ToDictionary(n => n, _ => new byte[] { 1 });
        var aliases = ArchiveFile.Read(ArchiveBytes.Build(Rows, sources)).Entries.Where(e => e.AliasOf != null);

        var claimed = aliases.Where(a => all.Any(k => k.Claims(a.Number))).Select(a => a.Number).ToList();

        claimed.Should().BeEmpty(because: string.Join(", ", claimed));
    }

    [TestMethod]
    public void AKindThatClaimsACopyDestinationFailsTheAliasAndNamesBothEntries()
    {
        using var fake = InstallWith(ArchiveBytes.Build(Rows, new Dictionary<int, byte[]> { [1352] = [4] }));
        var sprite = new ClaimingKind("sprite", 1352, 1352);
        var stray = new ClaimingKind("stray", 1363, 1363);

        var alias = List(sprite, fake, stray).Single(a => a.File == Files[0] && a.Entry == "1363");

        var failure = FluentActions.Invoking(() => alias.Load()).Should().ThrowExactly<InvalidDataException>().Which;
        failure.Message.Should().Contain("1363");
        failure.Message.Should().Contain("1352");
        failure.Message.Should().Contain("stray");
    }

    static bool CanStillRead(string path)
    {
        try
        {
            File.ReadAllBytes(path);

            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    [TestMethod]
    [UnsupportedOSPlatform("windows")]
    public void AnArchiveTheProcessMayNotReadIsOneFailingAssetOfTheFileAndNoException()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("File modes need Unix.");
        }

        using var fake = InstallWith(Small());
        var path = Path.Combine(fake.Root, Files[1]);
        File.SetUnixFileMode(path, UnixFileMode.None);
        if (CanStillRead(path))
        {
            Assert.Inconclusive("The process reads files whatever their mode (root).");
        }

        var failing = List(new UnrecoveredEntryKind(), fake).Single(a => a.File == Files[1]);

        failing.Entry.Should().BeNull();
        FluentActions.Invoking(() => failing.Load()).Should().ThrowExactly<UnauthorizedAccessException>();
    }

    [TestMethod]
    public void TheUnrecoveredKindRegistersItselfThroughDiscover()
    {
        AssetKind.Discover().Any(k => k is UnrecoveredEntryKind).Should().BeTrue();
    }
}
