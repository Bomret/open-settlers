using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class MidiFileTests
{
    static byte[] Header(int format, int tracks, int division) =>
        [
            .. "MThd"u8.ToArray(),
            0,
            0,
            0,
            6,
            (byte)(format >> 8),
            (byte)format,
            (byte)(tracks >> 8),
            (byte)tracks,
            (byte)(division >> 8),
            (byte)division,
        ];

    static byte[] Ev(params byte[] bytes) => bytes;

    static byte[] Track(params byte[][] parts)
    {
        var events = parts.SelectMany(p => p).ToArray();

        return
        [
            .. "MTrk"u8.ToArray(),
            (byte)(events.Length >> 24),
            (byte)(events.Length >> 16),
            (byte)(events.Length >> 8),
            (byte)events.Length,
            .. events,
        ];
    }

    static byte[] Tempo(int delta, int microsecondsPerQuarter) =>
        [
            (byte)delta,
            0xFF,
            0x51,
            3,
            (byte)(microsecondsPerQuarter >> 16),
            (byte)(microsecondsPerQuarter >> 8),
            (byte)microsecondsPerQuarter,
        ];

    static readonly byte[] EndOfTrack = [0, 0xFF, 0x2F, 0];

    static byte[] File(byte[] header, params byte[][] tracks) => [.. header, .. tracks.SelectMany(t => t)];

    [TestMethod]
    public void TheHeaderGivesFormatTrackCountAndDivision()
    {
        var music = MidiFile.Read(File(Header(1, 2, 96), Track(EndOfTrack), Track(EndOfTrack)));

        music.Format.Should().Be(1);
        music.Division.Should().Be(96);
        music.Tracks.Count.Should().Be(2);
    }

    [TestMethod]
    public void ATrackCountsEveryEventIncludingMetaEventsAndSystemExclusive()
    {
        var track = Track(
            Ev(0, 0x90, 60, 100),
            Ev(0, 0xF0, 2, 1, 0xF7),
            Ev(4, 0x80, 60, 0),
            Ev(0, 0xFF, 0x01, 1, (byte)'x'),
            EndOfTrack
        );

        var music = MidiFile.Read(File(Header(0, 1, 96), track));

        music.Tracks.Single().EventCount.Should().Be(5);
    }

    [TestMethod]
    public void RunningStatusReusesTheLastStatusByte()
    {
        var track = Track(Ev(0, 0x90, 60, 100), Ev(1, 61, 100), Ev(1, 62, 100), EndOfTrack);

        var music = MidiFile.Read(File(Header(0, 1, 96), track));

        music.Tracks.Single().EventCount.Should().Be(4);
    }

    [TestMethod]
    public void RunningStatusWorksForOneDataByteEvents()
    {
        var track = Track(Ev(0, 0xC0, 5), Ev(0, 6), EndOfTrack);

        var music = MidiFile.Read(File(Header(0, 1, 96), track));

        music.Tracks.Single().EventCount.Should().Be(3);
    }

    [TestMethod]
    public void ADeltaTimeMayTakeSeveralBytes()
    {
        // 0x81 0x00 is 128 ticks; at 96 ticks per quarter and 500000 us per quarter that is 128/96*0.5 s.
        var track = Track(Ev(0x81, 0x00, 0x90, 60, 100));

        var music = MidiFile.Read(File(Header(0, 1, 96), track));

        music.LengthSeconds.Should().BeApproximately(128 / 96.0 * 0.5, 1e-9);
    }

    [TestMethod]
    public void WithoutATempoEventTheLengthUsesHalfASecondPerQuarter()
    {
        var track = Track(Ev(96, 0x90, 60, 100), Ev(96, 0x80, 60, 0), EndOfTrack);

        var music = MidiFile.Read(File(Header(0, 1, 96), track));

        music.LengthSeconds.Should().BeApproximately(1.0, 1e-9);
    }

    [TestMethod]
    public void ATempoChangeAppliesFromItsTickOn()
    {
        // 96 ticks at 500000, then 96 ticks at 1000000: 0.5 s + 1 s.
        var track = Track(Tempo(0, 500000), Ev(96, 0x90, 60, 100), Tempo(0, 1000000), Ev(96, 0x80, 60, 0), EndOfTrack);

        var music = MidiFile.Read(File(Header(0, 1, 96), track));

        music.LengthSeconds.Should().BeApproximately(1.5, 1e-9);
    }

    [TestMethod]
    public void ATempoEventOfAnotherTrackAppliesToTheLongerTrack()
    {
        var conductor = Track(Tempo(0, 1000000), EndOfTrack);
        var notes = Track(Ev(96, 0x90, 60, 100), EndOfTrack);

        var music = MidiFile.Read(File(Header(1, 2, 96), conductor, notes));

        music.LengthSeconds.Should().BeApproximately(1.0, 1e-9);
    }

    [TestMethod]
    public void TheLengthIsThatOfTheLongestTrack()
    {
        var shortTrack = Track(Ev(48, 0x90, 60, 100));
        var longTrack = Track(Ev(0x81, 0x00, 0x90, 60, 100));

        var music = MidiFile.Read(File(Header(1, 2, 96), shortTrack, longTrack));

        music.LengthSeconds.Should().BeApproximately(128 / 96.0 * 0.5, 1e-9);
    }

    [TestMethod]
    public void AFrameBasedDivisionCountsTicksPerSecondFromFramesAndTicksPerFrame()
    {
        // -25 frames per second, 40 ticks per frame: 1000 ticks per second.
        var track = Track(Ev(0x87, 0x68, 0x90, 60, 100));

        var music = MidiFile.Read(File(Header(0, 1, 0xE728), track));

        music.LengthSeconds.Should().BeApproximately(1.0, 1e-9);
    }

    [TestMethod]
    public void ABadHeaderTagIsUnreadable()
    {
        var bytes = File(Header(0, 1, 96), Track(EndOfTrack));
        bytes[0] = (byte)'X';

        var error = FluentActions
            .Invoking(() => MidiFile.Read(bytes))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        error.Message.Should().Contain("header");
    }

    [TestMethod]
    public void AHeaderLengthAboveSixIsUnreadable()
    {
        byte[] header = [.. Header(0, 1, 96), 0];
        header[7] = 7;

        var error = FluentActions
            .Invoking(() => MidiFile.Read(File(header, Track(EndOfTrack))))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        error.Message.Should().Contain("the header length is not 6");
    }

    [TestMethod]
    public void AFileShorterThanTheHeaderIsUnreadable()
    {
        var error = FluentActions
            .Invoking(() => MidiFile.Read(Header(0, 1, 96)[..10]))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        error.Message.Should().Contain("the header chunk is cut short");
    }

    [TestMethod]
    public void AFrameBasedDivisionOfZeroTicksPerFrameGivesLengthZero()
    {
        var track = Track(Ev(0x87, 0x68, 0x90, 60, 100));

        var music = MidiFile.Read(File(Header(0, 1, 0xE700), track));

        music.LengthSeconds.Should().Be(0.0);
    }

    [TestMethod]
    public void ABadTrackTagIsUnreadable()
    {
        var bytes = File(Header(0, 1, 96), Track(EndOfTrack));
        bytes[14] = (byte)'X';

        var error = FluentActions
            .Invoking(() => MidiFile.Read(bytes))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        error.Message.Should().Contain("bad track chunk tag");
    }

    [TestMethod]
    public void ATrackChunkPastTheEndOfTheFileIsUnreadable()
    {
        var bytes = File(Header(0, 1, 96), Track(Ev(0, 0x90, 60, 100)));

        var error = FluentActions
            .Invoking(() => MidiFile.Read(bytes[..^2]))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        error.Message.Should().Contain("past the end");
    }

    [TestMethod]
    public void ATrackMissingFromTheFileIsUnreadable()
    {
        var error = FluentActions
            .Invoking(() => MidiFile.Read(File(Header(0, 2, 96), Track(EndOfTrack))))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        error.Message.Should().Contain("is missing");
    }

    [TestMethod]
    public void AnEventCutShortByTheEndOfItsChunkIsUnreadable()
    {
        var error = FluentActions
            .Invoking(() => MidiFile.Read(File(Header(0, 1, 96), Track(Ev(0, 0x90, 60)))))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        error.Message.Should().Contain("cut short");
    }

    [TestMethod]
    public void AMetaEventWhoseDataRunsPastItsChunkIsUnreadable()
    {
        var error = FluentActions
            .Invoking(() => MidiFile.Read(File(Header(0, 1, 96), Track(Ev(0, 0xFF, 0x01, 5, (byte)'a')))))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        error.Message.Should().Contain("cut short");
    }

    [TestMethod]
    public void ADeltaTimeCutShortIsUnreadable()
    {
        var error = FluentActions
            .Invoking(() => MidiFile.Read(File(Header(0, 1, 96), Track(Ev(0x81)))))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        error.Message.Should().Contain("cut short");
    }

    // Source: docs/rules/music-file.md, "The file format": the events are channel, meta (0xFF), and
    // system-exclusive (0xF0, 0xF7) events; the bad-data path is InvalidDataException with the reason named.
    [TestMethod]
    [DataRow((byte)0xF1)]
    [DataRow((byte)0xF8)]
    [DataRow((byte)0xFE)]
    public void AStatusByteBetweenF1AndFEInsideATrackIsUnreadable(byte status)
    {
        var error = FluentActions
            .Invoking(() => MidiFile.Read(File(Header(0, 1, 96), Track(Ev(0, status, 0)))))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        error.Message.Should().Contain($"0x{status:X2}");
    }

    // Source: music-file.md, "The file format": a delta time is a variable-length number of up to four bytes.
    [TestMethod]
    public void AVariableLengthNumberOfFiveBytesIsUnreadable()
    {
        var error = FluentActions
            .Invoking(() =>
                MidiFile.Read(File(Header(0, 1, 96), Track(Ev(0x81, 0x80, 0x80, 0x80, 0x00, 0x90, 60, 100))))
            )
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        error.Message.Should().Contain("longer than four bytes");
    }

    // Source: music-file.md, "In the engine": a tempo event holds 3 bytes, and another length is unreadable (the engine's choice).
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(4)]
    [DataRow(5)]
    public void ATempoEventOfALengthOtherThanThreeIsUnreadable(int length)
    {
        byte[] tempo = [0, 0xFF, 0x51, (byte)length, .. new byte[length]];

        var error = FluentActions
            .Invoking(() => MidiFile.Read(File(Header(1, 2, 96), Track(EndOfTrack), Track(tempo, EndOfTrack))))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        error.Message.Should().Contain("track 1");
        error.Message.Should().Contain($"length {length}");
    }

    // The chunk check comes first: a tempo event whose length runs past its chunk is cut short, whatever its length.
    [TestMethod]
    public void ATempoEventWhoseDataRunsPastItsChunkIsCutShort()
    {
        var error = FluentActions
            .Invoking(() => MidiFile.Read(File(Header(0, 1, 96), Track(Ev(0, 0xFF, 0x51, 4, 1, 2)))))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        error.Message.Should().Contain("cut short");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(4)]
    public void AMetaEventOfAnotherTypeReadsAtAnyLength(int length)
    {
        byte[] meta = [0, 0xFF, 0x58, (byte)length, .. new byte[length]];

        var music = MidiFile.Read(File(Header(0, 1, 96), Track(meta, EndOfTrack)));

        music.Tracks[0].EventCount.Should().Be(2);
    }

    // Source: music-file.md, "The file format": four bytes are the most a delta time takes.
    [TestMethod]
    public void AVariableLengthNumberOfFourBytesIsReadable()
    {
        var music = MidiFile.Read(File(Header(0, 1, 96), Track(Ev(0x80, 0x80, 0x80, 0x00, 0x90, 60, 100))));

        music.Tracks[0].EventCount.Should().Be(1);
    }

    // Source: music-file.md, "In the engine": a division of 0 gives a length of 0.
    [TestMethod]
    public void APlainDivisionOfZeroGivesLengthZero()
    {
        var music = MidiFile.Read(File(Header(0, 1, 0), Track(Ev(0x60, 0x90, 60, 100))));

        music.LengthSeconds.Should().Be(0.0);
    }

    // Source: music-file.md, "The file format": the program refuses a file only when an announced track
    // lacks its tag, so a header that announces no track has none to lack.
    [TestMethod]
    public void AHeaderOfZeroTracksReadsWithNoTracksAndLengthZero()
    {
        var music = MidiFile.Read(Header(0, 0, 96));

        music.Tracks.Count.Should().Be(0);
        music.LengthSeconds.Should().Be(0.0);
    }

    [TestMethod]
    public void ADataByteWithoutARunningStatusIsUnreadable()
    {
        var error = FluentActions
            .Invoking(() => MidiFile.Read(File(Header(0, 1, 96), Track(Ev(0, 60, 100)))))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        error.Message.Should().Contain("running status");
    }
}
