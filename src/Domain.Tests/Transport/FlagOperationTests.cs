using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Transport;

// The named operations the application changes flag, flag-side, and waiting-good state through: each one writes what the
// rules write together, and nothing else.
[TestClass]
public sealed class FlagOperationTests
{
    static readonly GoodClass Planks = new() { Class = 1, Word = RequestWord.First };

    [TestMethod]
    public void AskForGivesTheWordItsClassAtRankZero()
    {
        var flag = new Flag(4, 5);

        flag.AskFor(RequestWord.First, Planks);

        flag.RequestOf(RequestWord.First).Should().Be(new Request { Asks = Planks, Rank = 0 });
    }

    [TestMethod]
    public void RankRequestKeepsTheClass()
    {
        var flag = new Flag(4, 5);
        flag.AskFor(RequestWord.First, Planks);

        flag.RankRequest(RequestWord.First, 0x3e);

        flag.RequestOf(RequestWord.First).Should().Be(new Request { Asks = Planks, Rank = 0x3e });
    }

    [TestMethod]
    public void ClearAskKeepsTheRank()
    {
        var flag = new Flag(4, 5);
        flag.AskFor(RequestWord.First, Planks);
        flag.RankRequest(RequestWord.First, 0x3e);

        flag.ClearAsk(RequestWord.First);

        flag.RequestOf(RequestWord.First).Should().Be(new Request { Asks = null, Rank = 0x3e });
    }

    [TestMethod]
    [DataRow((byte)0x3f, (byte)0x1f)]
    [DataRow((byte)0x3e, (byte)0)]
    [DataRow((byte)0x40, (byte)0)]
    public void ServeRequestShiftsAnOddRankAndZeroesAnEvenOne(byte before, byte after)
    {
        var flag = new Flag(4, 5);
        flag.AskFor(RequestWord.Second, Planks);
        flag.RankRequest(RequestWord.Second, before);

        flag.ServeRequest(RequestWord.Second);

        flag.RequestOf(RequestWord.Second).Rank.Should().Be(after);
    }

    [TestMethod]
    public void ClearCarrierRetryClearsTheFailure()
    {
        var flag = new Flag(4, 5);
        flag.RecordCarrierRequest(failed: true);

        flag.ClearCarrierRetry();

        flag.CarrierRequestFailed.Should().BeFalse();
    }

    [TestMethod]
    public void RecordCarrierRequestSetsAndClearsTheFailure()
    {
        var flag = new Flag(4, 5);

        flag.RecordCarrierRequest(failed: true);
        var set = flag.CarrierRequestFailed;
        flag.RecordCarrierRequest(failed: false);

        set.Should().BeTrue();
        flag.CarrierRequestFailed.Should().BeFalse();
    }

    [TestMethod]
    public void TheGoodsTurnIsMarkedDueAndCleared()
    {
        var flag = new Flag(4, 5);

        flag.MarkGoodsTurnDue();
        var due = flag.NeedsGoodsTurn;
        flag.ClearGoodsTurn();

        due.Should().BeTrue();
        flag.NeedsGoodsTurn.Should().BeFalse();
    }

    [TestMethod]
    public void TakeRoadGivesTheFarDirectionAndClearsTheWaitingPlace()
    {
        var side = new FlagSide();
        side.Wait(3);

        side.TakeRoad(2);

        ((int)side.FarDirection).Should().Be(2);
        side.WaitingPlace.Should().BeNull();
    }

    [TestMethod]
    public void RerouteGivesTheFarDirectionAndDropsTheCarrierBitButKeepsTheWaitingPlace()
    {
        var side = new FlagSide();
        side.HoldCarrier();
        side.Wait(3);

        side.Reroute(4);

        ((int)side.FarDirection).Should().Be(4);
        side.HoldsCarrier.Should().BeFalse();
        side.WaitingPlace.Should().Be(3);
    }

    [TestMethod]
    public void CarrierEntersEndsTheWayAndCountsOne()
    {
        var side = new FlagSide();
        side.ExpectCarrier();

        side.CarrierEnters();

        side.CarrierOnTheWay.Should().BeFalse();
        side.Carriers.Should().Be(1);
    }

    [TestMethod]
    public void CarrierLeavesAndKeepCarriersChangeTheCount()
    {
        var side = new FlagSide();
        side.KeepCarriers(2);

        side.CarrierLeaves();

        side.Carriers.Should().Be(1);
    }

    [TestMethod]
    public void EndRoadClearsTheWayAndTheCarrierBitButNotTheCount()
    {
        var side = new FlagSide();
        side.ExpectCarrier();
        side.HoldCarrier();
        side.KeepCarriers(2);

        side.EndRoad();

        side.CarrierOnTheWay.Should().BeFalse();
        side.HoldsCarrier.Should().BeFalse();
        side.Carriers.Should().Be(2);
    }

    [TestMethod]
    public void ForgetExpectedCarrierClearsTheWayOnly()
    {
        var side = new FlagSide();
        side.ExpectCarrier();
        side.HoldCarrier();

        side.ForgetExpectedCarrier();

        side.CarrierOnTheWay.Should().BeFalse();
        side.HoldsCarrier.Should().BeTrue();
    }

    [TestMethod]
    public void LayWritesGoodDestinationAndWay()
    {
        var place = new WaitingGood();

        place.Lay(Good.Log, 3, 2);

        place.Good.Should().Be(Good.Log);
        place.Destination.Should().Be(3);
        ((int?)place.Way).Should().Be(2);
    }

    [TestMethod]
    public void ReplaceDropsTheWayAndKeepsTheGivenDestination()
    {
        var place = new WaitingGood();
        place.Lay(Good.Log, 3, 2);

        place.Replace(TestCatalog.GoodOf(9), 5);

        place.Good.Should().Be(TestCatalog.GoodOf(9));
        place.Destination.Should().Be(5);
        place.Way.Should().BeNull();
    }

    [TestMethod]
    public void ClearEmptiesThePlaceAndKeepsTheDestination()
    {
        var place = new WaitingGood();
        place.Lay(Good.Log, 3, 2);

        place.Clear();

        place.IsEmpty.Should().BeTrue();
        place.Way.Should().BeNull();
        place.Destination.Should().Be(3);
    }

    [TestMethod]
    public void SendToAndDirectSetTheDestinationAndTheWayAlone()
    {
        var place = new WaitingGood();
        place.Lay(Good.Log, 3, 2);

        place.SendTo(null);
        place.Direct(4);

        place.Destination.Should().BeNull();
        ((int?)place.Way).Should().Be(4);
        place.Good.Should().Be(Good.Log);
    }

    [TestMethod]
    public void SettingIsStorageAgainKeepsARefusingMarkAndClearingClearsBoth()
    {
        var flag = new Flag(4, 5) { IsStorage = true };
        flag.AcceptsGoods = false;

        flag.IsStorage = true;

        flag.AcceptsGoods.Should().BeFalse(because: "a second set changes nothing");
        flag.AcceptsSettlers.Should().BeTrue();

        flag.IsStorage = false;

        flag.AcceptsSettlers.Should().BeFalse();
        flag.AcceptsGoods.Should().BeFalse();
    }
}
