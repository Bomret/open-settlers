using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The status byte of a building (byte 5) and the readout of a building site (ADR 0013): each flag has its bit, and a site's
// readout carries what it still needs and the height it is levelled to.
[TestClass]
public sealed class BuildingEncoderTests
{
    static Building Hut() => new(BuildingType.Woodcutter, 3, 4, 1);

    [TestMethod]
    public void ABuildingWithNoFlagSetHasStatusZero()
    {
        BuildingEncoder.Status(Hut()).Should().Be(0);
    }

    [TestMethod]
    public void RequestFailedIsBit2()
    {
        var hut = Hut();
        hut.RequestFailed = true;

        BuildingEncoder.Status(hut).Should().Be(0x04);
    }

    [TestMethod]
    public void DemolishingIsBit5()
    {
        var hut = Hut();
        hut.IsDemolishing = true;

        BuildingEncoder.Status(hut).Should().Be(0x20);
    }

    [TestMethod]
    public void WorkerInsideIsBit6()
    {
        var hut = Hut();
        hut.WorkerInside = true;

        BuildingEncoder.Status(hut).Should().Be(0x40);
    }

    [TestMethod]
    public void WorkerOnTheWayIsBit7()
    {
        var hut = Hut();
        hut.WorkerOnTheWay = true;

        BuildingEncoder.Status(hut).Should().Be(0x80);
    }

    [TestMethod]
    public void AtWorkIsBit4()
    {
        var hut = Hut();
        hut.AtWork = true;

        BuildingEncoder.Status(hut).Should().Be(0x10);
    }

    [TestMethod]
    public void SecondOfAPairIsBit3()
    {
        var hut = Hut();
        hut.SecondOfPair = true;

        BuildingEncoder.Status(hut).Should().Be(0x08);
    }

    [TestMethod]
    public void AMinerOutOfThePitHeadIsBit3()
    {
        var mine = Hut();
        mine.MinerOut = true;

        BuildingEncoder.Status(mine).Should().Be(0x08);
    }

    [TestMethod]
    public void OccupiedIsBit4()
    {
        var hut = Hut();
        hut.Occupied = true;

        BuildingEncoder.Status(hut).Should().Be(0x10);
    }

    [TestMethod]
    public void TheCastleReadsBit4AndTheWorkerInside()
    {
        var castle = new Building(BuildingType.Castle, 3, 4, 1) { WorkerInside = true, AtWork = true };

        BuildingEncoder.Status(castle).Should().Be(0x50);
    }

    [TestMethod]
    public void TheNamedFactsAndTheEnemyDistanceAddUpInOneByte()
    {
        var hut = Hut();
        hut.RequestFailed = true;
        hut.IsDemolishing = true;
        hut.WorkerInside = true;
        hut.WorkerOnTheWay = true;
        hut.AtWork = true;
        hut.SecondOfPair = true;
        hut.EnemyDistance = 3;

        BuildingEncoder.Status(hut).Should().Be(0xFF);
    }

    [TestMethod]
    public void TheReadoutOfABuildingSiteCarriesItsPlanksStonesAndHeight()
    {
        const int Stones = 3;
        var needs = ConstructionTables.Needs();
        needs[(2 * TestCatalog.CodeOf(BuildingType.Forester)) + 1] = Stones;
        var game = ConstructionWorld.Create(ConstructionTables.Tables(needs: needs));
        ConstructionWorld.Site(game, BuildingType.Forester, 17, 5);
        var site = game.Buildings[1].Site!;

        var state = game.History.Events.Of(game.History.BuildingId(1)).Last().State;

        state.Get("planks").Should().Be(ConstructionTables.ForesterPlanks);
        state.Get("stones").Should().Be(Stones);
        state.Get("height").Should().Be(site.TargetHeight);
    }

    [TestMethod]
    public void TheReadoutOfAFinishedBuildingCarriesNoSiteFields()
    {
        var game = ConstructionWorld.Create();

        var state = game.History.Events.Of(game.History.BuildingId(0)).Last().State;

        state.Get("planks").Should().BeNull();
        state.Get("height").Should().BeNull();
    }

    [TestMethod]
    public void TheProgressWordOfAMineIsItsHistoryAndOfEveryOtherBuildingItsProgress()
    {
        var mine = new Building(BuildingType.CoalMine, 1, 1, 0) { Progress = 1 };
        mine.MineHistory = MineHistory.FromWord(1);
        mine.MineHistory.Record(dug: true);
        var castle = new Building(BuildingType.Castle, 2, 2, 0) { Progress = 0x1234 };
        var unrecorded = new Building(BuildingType.CoalMine, 3, 3, 0) { Progress = 0x0102 };
        var site = new Building(BuildingType.CoalMine, 4, 4, 0, constructing: true)
        {
            Progress = 0x0abc,
            MineHistory = MineHistory.FromWord(0x0777),
        };

        (
            BuildingEncoder.ProgressWord(mine),
            BuildingEncoder.ProgressWord(castle),
            BuildingEncoder.ProgressWord(unrecorded),
            BuildingEncoder.ProgressWord(site)
        )
            .Should()
            .Be(((ushort)3, (ushort)0x1234, (ushort)0x0102, (ushort)0x0abc));
    }

    [TestMethod]
    public void AReadOfTheHistoryOfAFinishedCastleFreezesNoProgressWord()
    {
        var castle = new Building(BuildingType.Castle, 2, 2, 0) { Progress = 0x1234 };

        _ = castle.MineHistory;
        castle.Progress = 0x1300;

        BuildingEncoder.ProgressWord(castle).Should().Be((ushort)0x1300);
    }
}
