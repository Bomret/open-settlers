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
    public void TheFourBitsAndTheOtherStatusBitsAddUpInOneByte()
    {
        var hut = Hut();
        hut.RequestFailed = true;
        hut.IsDemolishing = true;
        hut.WorkerInside = true;
        hut.WorkerOnTheWay = true;
        hut.OtherStatus = 0x13;

        BuildingEncoder.Status(hut).Should().Be(0xF7);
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
}
