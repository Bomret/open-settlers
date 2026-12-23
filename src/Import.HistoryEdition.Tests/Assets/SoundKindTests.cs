using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Assets;

[TestClass]
public sealed class SoundKindTests
{
    static Install Open(FakeInstall fake)
    {
        Install.TryOpen(fake.Root, out var install, out _);

        return install!;
    }

    [TestMethod]
    public void TheSoundFilesListInNumberOrderAndAGapIsNoAsset()
    {
        using var fake = new FakeInstall().Put("snd/10.SND", [1]).Put("snd/02.SND", [1]).Put("snd/99.SND", [1]);

        var assets = new SoundKind().Enumerate(Open(fake)).ToList();

        assets.Select(a => a.File).ToList().Should().Equal(["snd/02.SND", "snd/10.SND", "snd/99.SND"]);
    }

    [TestMethod]
    public void AFileOutsideTheNumbersTheProgramTriesIsNotListed()
    {
        using var fake = new FakeInstall().Put("snd/01.SND", [1]).Put("snd/00.SND", [1]).Put("snd/100.SND", [1]);

        var assets = new SoundKind().Enumerate(Open(fake)).ToList();

        assets.Select(a => a.File).ToList().Should().Equal(["snd/01.SND"]);
    }

    [TestMethod]
    public void ASoundFilePreviewsAsItsSoundAtTheProgramsRate()
    {
        using var fake = new FakeInstall().Put("snd/05.SND", [0x80, 0x90]);

        var preview = (SoundPreview)new SoundKind().Enumerate(Open(fake)).Single().Load();

        preview.SampleRate.Should().Be(8403);
        preview.SignedSamples.Should().Equal([0x00, 0x10]);
    }

    [TestMethod]
    public void AFolderWithNoSoundFileIsOneFailureThatNamesTheFolderAndTheReason()
    {
        using var fake = new FakeInstall();
        Directory.CreateDirectory(Path.Combine(fake.Root, "snd"));

        var asset = new SoundKind().Enumerate(Open(fake)).Single();

        asset.File.Should().Be("snd");
        var failure = FluentActions.Invoking(() => asset.Load()).Should().ThrowExactly<FileNotFoundException>().Which;
        failure.Message.Should().Contain("no sound file");
    }

    [TestMethod]
    public void AnEmptySoundFileFailsOnLoadAndItsNeighboursStillLoad()
    {
        using var fake = new FakeInstall().Put("snd/01.SND", []).Put("snd/02.SND", [0x80]);

        var assets = new SoundKind().Enumerate(Open(fake)).ToList();

        FluentActions.Invoking(() => assets[0].Load()).Should().ThrowExactly<InvalidDataException>();
        assets[1].Load().Should().BeAssignableTo<SoundPreview>();
    }

    [TestMethod]
    public void TheSoundKindRegistersItselfThroughDiscover()
    {
        AssetKind.Discover().Any(k => k is SoundKind).Should().BeTrue();
    }
}
