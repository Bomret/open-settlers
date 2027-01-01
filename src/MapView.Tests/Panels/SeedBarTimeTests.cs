using AwesomeAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.Panels;

[TestClass]
public sealed class SeedBarTimeTests
{
    [TestMethod]
    [DataRow(0L, "Time 0:00.00 (tick 0)")]
    [DataRow(1000L, "Time 1:20.00 (tick 1000)")]
    [DataRow(45_000L, "Time 1:00:00.00 (tick 45000)")]
    public void TheSeedBarNamesTheGameTimeAndTheTick(long tickCount, string text)
    {
        SeedBarTime
            .Of(tickCount, paused: false)
            .Should()
            .Be(text, because: "the ticks run are the game time of the game");
    }

    [TestMethod]
    public void TheSeedBarShowsThatTheGameIsPaused()
    {
        SeedBarTime.Of(1000, paused: true).Should().Be("Time 1:20.00 (tick 1000) Paused");
    }
}
