using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Assets;

[TestClass]
public sealed class MusicKindTests
{
    static Install Open(FakeInstall fake)
    {
        Install.TryOpen(fake.Root, out var install, out _);

        return install!;
    }

    static readonly byte[] Valid =
    [
        .. "MThd"u8.ToArray(),
        0,
        0,
        0,
        6,
        0,
        0,
        0,
        1,
        0,
        96,
        .. "MTrk"u8.ToArray(),
        0,
        0,
        0,
        8,
        96,
        0x90,
        60,
        100,
        0,
        0xFF,
        0x2F,
        0,
    ];

    [TestMethod]
    public void OnlyTheMusicFileTheProgramLoadsIsListed()
    {
        using var fake = new FakeInstall().Put("snd/music_1.midi", Valid).Put("snd/other.midi", Valid);

        var assets = new MusicKind().Enumerate(Open(fake)).ToList();

        assets.Select(a => a.File).ToList().Should().Equal(["snd/music_1.midi"]);
    }

    [TestMethod]
    public void TheMusicFilePreviewsAsItsTracksAndLength()
    {
        using var fake = new FakeInstall().Put("snd/music_1.midi", Valid);

        var preview = (MusicPreview)new MusicKind().Enumerate(Open(fake)).Single().Load();

        preview.TrackEventCounts.ToList().Should().Equal([2]);
        preview.LengthSeconds.Should().BeApproximately(0.5, 1e-9);
        preview.Summary.Should().Contain("1 track");
        preview.Summary.Should().Contain("0.5 s");
    }

    [TestMethod]
    public void ACorruptMusicFileFailsWithItsReasonAndNoPreview()
    {
        using var fake = new FakeInstall().Put("snd/music_1.midi", [.. Valid[..14], (byte)'X', .. Valid[15..]]);

        var asset = new MusicKind().Enumerate(Open(fake)).Single();

        var error = FluentActions.Invoking(() => asset.Load()).Should().ThrowExactly<InvalidDataException>().Which;

        error.Message.Should().Contain("bad track chunk tag");
    }

    [TestMethod]
    public void AMissingMusicFileFailsWithItsFile()
    {
        using var fake = new FakeInstall();

        var asset = new MusicKind().Enumerate(Open(fake)).Single();

        asset.File.Should().Be("snd/music_1.midi");
        FluentActions.Invoking(() => asset.Load()).Should().ThrowExactly<FileNotFoundException>();
    }
}
