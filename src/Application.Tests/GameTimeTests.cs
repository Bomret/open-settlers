using System;
using System.Globalization;
using AwesomeAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class GameTimeTests
{
    [TestMethod]
    [DataRow(0L, "0:00.00")]
    [DataRow(1L, "0:00.08")]
    [DataRow(44_999L, "59:59.92")]
    [DataRow(45_000L, "1:00:00.00")]
    public void AGameTimeIsWrittenInMinutesBelowAnHourAndInHoursFromOne(long ticks, string written)
    {
        GameTime.Of(ticks).ToString().Should().Be(written, because: "a tick is 80 milliseconds");
    }

    [TestMethod]
    public void AGameTimeIsWrittenTheSameUnderACommaLocale()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            GameTime.Of(45_001).ToString().Should().Be("1:00:00.08", because: "the text is invariant");
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod]
    [DataRow(-1L)]
    [DataRow(long.MaxValue / 8 + 1)]
    public void ATickCountOutsideTheSpanAGameCanCountIsRefused(long ticks)
    {
        var build = () => GameTime.Of(ticks);

        build.Should().Throw<ArgumentOutOfRangeException>(because: "its centiseconds must fit in a long");
    }

    [TestMethod]
    public void TheLargestTickCountIsWritten()
    {
        GameTime
            .Of(long.MaxValue / 8)
            .ToString()
            .Should()
            .Be("25620477880152:09:18.00", because: "its centiseconds still fit in a long");
    }

    [TestMethod]
    public void ATickLastsAsLongAsTheGameTicksAtNormalSpeed()
    {
        (100.0 / GameTime.CentisecondsPerTick)
            .Should()
            .Be(Game.TicksPerSecond, because: "the game time and the game's pace count the same ticks");
    }
}
