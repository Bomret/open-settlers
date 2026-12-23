using AwesomeAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Jobs;

[TestClass]
public sealed class MineHistoryTests
{
    static MineHistory RecordedFrom(ushort word, int cycles, bool dug)
    {
        var history = MineHistory.FromWord(word);
        for (var i = 0; i < cycles; i++)
        {
            history.Record(dug);
        }

        return history;
    }

    [TestMethod]
    public void AMineWithFifteenCyclesAndNoGoodRanDry()
    {
        RecordedFrom(1, 15, dug: false)
            .RanDry.Should()
            .BeTrue(because: "the bit of the first good has shifted to 0x8000");
    }

    [TestMethod]
    public void AMineWithFourteenCyclesAndNoGoodHasNotRunDry()
    {
        RecordedFrom(1, 14, dug: false).RanDry.Should().BeFalse(because: "the bit is one cycle short of 0x8000");
    }

    [TestMethod]
    public void TheCycleAfterAGoodTakesTheWordPastTheRunDryWord()
    {
        var history = RecordedFrom(1, 15, dug: false);
        history.Record(dug: true);

        (history.RanDry, history.Word)
            .Should()
            .Be((false, (ushort)1), because: "the shift drops the bit and the good takes a 1");
    }

    [TestMethod]
    public void AMineStartedAtZeroNeverRunsDry()
    {
        RecordedFrom(0, 40, dug: false)
            .RanDry.Should()
            .BeFalse(because: "a mine that never brought a good holds no bit to shift");
    }

    [TestMethod]
    public void ABuildingLeftWithWordOneStartsItsHistoryThere()
    {
        var mine = new Building(BuildingType.CoalMine, 1, 1, 0) { Progress = 1 };

        (mine.HasMineHistory, mine.MineHistory.Word)
            .Should()
            .Be((false, (ushort)1), because: "a second party's mine starts from the leftover word");
    }

    [TestMethod]
    public void ARecordedCycleOnABuildingWithNoHistoryStartsItFromTheWord()
    {
        var mine = new Building(BuildingType.CoalMine, 1, 1, 0) { Progress = 1 };

        mine.RecordMineCycle(dug: false);

        (mine.HasMineHistory, mine.MineHistory.Word)
            .Should()
            .Be((true, (ushort)2), because: "the cycle shifts the leftover word and the history is kept");
    }

    [TestMethod]
    public void AReadOnASiteFreezesNoHistory()
    {
        var site = new Building(BuildingType.CoalMine, 1, 1, 0, constructing: true) { Progress = 5 };

        _ = site.MineHistory;
        site.Progress = 9;
        site.Constructing = false;

        (site.HasMineHistory, site.MineHistory.Word)
            .Should()
            .Be((false, (ushort)9), because: "the history starts where the mine starts working, from the word then");
    }
}
