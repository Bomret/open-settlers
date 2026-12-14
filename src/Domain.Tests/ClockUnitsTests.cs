using AwesomeAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class ClockUnitsTests
{
    [TestMethod]
    public void TheTimeSinceAStampCountsAcrossTheClocksWrap()
    {
        ClockUnits
            .Since(0x0008, 0xFFF8)
            .Should()
            .Be(16, because: "the clock wrapped from 0xFFF8 to 0x0008 in two passes");
    }

    [TestMethod]
    public void NoTimeHasPassedSinceAStampOfTheClockNow()
    {
        ClockUnits.Since(0x1234, 0x1234).Should().Be(0, because: "the stamp is the clock now");
    }

    [TestMethod]
    public void AStampAheadOfTheClockReadsAsAlmostAWholeWrap()
    {
        ClockUnits.Since(0, 8).Should().Be(0xFFF8, because: "the difference stays unsigned, as the original takes it");
    }
}
