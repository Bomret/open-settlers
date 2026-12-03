using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class SoundFileTests
{
    [TestMethod]
    public void TheSamplesAreTheBytesOfTheFile()
    {
        var sound = SoundFile.Read([0x80, 0xFF, 0x00, 0x7F]);

        sound.Samples.ToArray().Should().Equal([0x80, 0xFF, 0x00, 0x7F]);
    }

    [TestMethod]
    public void TheSampleRateIsTheOneTheProgramGivesDirectSound()
    {
        var sound = SoundFile.Read([0x80]);

        sound.SampleRate.Should().Be(8403);
    }

    [TestMethod]
    public void AnEmptyFileIsUnreadable()
    {
        var failure = FluentActions
            .Invoking(() => SoundFile.Read([]))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("empty");
    }

    [TestMethod]
    public void TheSignedSamplesFlipTheSignBitOfEachUnsignedSample()
    {
        var sound = SoundFile.Read([0x80, 0xFF, 0x00, 0x7F]);

        sound.SignedSamples().Should().Equal([0x00, 0x7F, 0x80, 0xFF]);
    }
}
