using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The names the rules read in place of the numbers of the original: a heading gives its idle frame, a job says how its settler
// arrives home (docs/rules/settlers.md).
[TestClass]
public sealed class SettlerShapesTests
{
    [TestMethod]
    public void AHeadingGivesTheIdleFrameOfACarrierThatStopsFacingIt()
    {
        new Heading { Value = 2 }
            .IdleFrame.Should()
            .Be(0x70);
    }

    [TestMethod]
    public void AHeadingAStepTriedAgainMarkedKeepsTheIdleFrameOfTheOriginalsByteArithmetic()
    {
        new Heading { Value = -6 }
            .IdleFrame.Should()
            .Be(0x68);
    }

    [TestMethod]
    public void TheJobsWithAWalkHomeArrivalOfTheirOwnDoNotArriveGenerically()
    {
        foreach (var code in new[] { 5, 7, 8, 11, 14, 22, 26 })
        {
            Job.Of(code).ArrivesHomeGenerically.Should().BeFalse(because: $"job {code}");
        }

        new Geologist().ArrivesHomeGenerically.Should().BeFalse();
    }

    [TestMethod]
    public void TheCarrierAndTheOtherJobsArriveHomeGenerically()
    {
        foreach (var code in new[] { 0, 4, 21 })
        {
            Job.Of(code).ArrivesHomeGenerically.Should().BeTrue(because: $"job {code}");
        }
    }
}
