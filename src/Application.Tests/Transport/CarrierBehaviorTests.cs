using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Transport;

// The carrier behaviour (docs/rules/carriers.md) built on a bench: a flag table and roads made by hand, a castle's roster of
// waiting settlers made by hand, and a walk step that moves nobody, so a test sees the carrier's rule alone.
[TestClass]
public sealed class CarrierBehaviorTests
{
    static readonly Good Log = Good.Log;
    const int East = 0;
    const int West = 3;

    // The basic set's road capacities by length class (content/basic/rules/world.jsonc); the basic set's test project
    // pins the same table in TheBasicSetsRoadCapacitiesAreTheTableTheBusyRoadTestRuns.
    static readonly byte[] BasicCapacities = [1, 1, 2, 2, 3, 3, 4, 4];

    [TestMethod]
    public void UnderTheBasicSetABusyRoadsCarriersStopAtItsLengthClassInTheSetsTable()
    {
        foreach (var (steps, carriers) in new[] { (2, (int)BasicCapacities[0]), (6, BasicCapacities[2] - 1) })
        {
            var rig = new CarrierRig(carrier: true, capacities: BasicCapacities, steps: steps);
            rig.Bench.Flags[0].Side(East).KeepCarriers(carriers);
            rig.Bench.Flags[1].Side(West).KeepCarriers(carriers);
            for (var place = 0; place < 3; place++)
            {
                rig.Goods.LayGood(0, place, Log, destination: 1, way: East);
            }

            var slot = rig.Bench.Settlers.Add(new Settler(new Jobless(), 0, 0, 0, 0, new WaitsInCastle()));
            rig.Roster.Waiting[new Jobless()] = slot;

            rig.Carriers.FlagPass(0);

            rig.Roster.Sent.Should()
                .Be(
                    carriers == BasicCapacities[LengthClass.OfSteps(steps).Value] ? 0 : 1,
                    because: $"a road of {steps} steps with {carriers} carriers"
                );
        }
    }

    [TestMethod]
    public void ARoadWithoutACarrierAsksTheCastleAtItsFlagsTurnAndTheSettlerWithoutAJobIsSentToIt()
    {
        var rig = new CarrierRig();
        var slot = rig.Bench.Settlers.Add(new Settler(new Jobless(), 0, 0, 0, 0, new WaitsInCastle()));
        rig.Roster.Waiting[new Jobless()] = slot;

        rig.Carriers.FlagPass(0);

        var carrier = rig.Bench.Settlers[slot];
        carrier.Job.Should().Be(new Carrier());
        ((Leaving)carrier.Activity).Errand.Should().Be(new ToRoad { At = 0, Direction = East });
        rig.Bench.Flags[0]
            .Side(East)
            .CarrierOnTheWay.Should()
            .BeTrue(because: "the road's near end counts it on its way");
        rig.Bench.Flags[1].Side(West).CarrierOnTheWay.Should().BeTrue(because: "and its far end");
        rig.Roster.Sent.Should().Be(1);
    }

    // A road from flag 0 east to flag 1 with carriers on it, and goods on flag 0 heading east: a busy road at three or more.
    static CarrierRig Busy(int carriers, int goods, byte capacity, bool water = false)
    {
        var rig = new CarrierRig(
            carrier: true,
            capacities: [.. Enumerable.Repeat(capacity, RuleTables.RoadCapacityCount)],
            water: water
        );
        rig.Bench.Flags[0].Side(East).KeepCarriers(carriers);
        rig.Bench.Flags[1].Side(West).KeepCarriers(carriers);
        for (var place = 0; place < goods; place++)
        {
            rig.Goods.LayGood(0, place, Log, destination: 1, way: East);
        }

        var slot = rig.Bench.Settlers.Add(new Settler(new Jobless(), 0, 0, 0, 0, new WaitsInCastle()));
        rig.Roster.Waiting[new Jobless()] = slot;

        return rig;
    }

    [TestMethod]
    public void ABusyRoadWithFewerCarriersThanItsLengthClassHoldsAsksForAnother()
    {
        var rig = Busy(carriers: 1, goods: 3, capacity: 2);

        rig.Carriers.FlagPass(0);

        rig.Roster.Sent.Should().Be(1, because: "the castle sends a settler to the busy road");
        rig.Bench.Flags[0].Side(East).CarrierOnTheWay.Should().BeTrue();
        rig.Bench.Flags[1].Side(West).CarrierOnTheWay.Should().BeTrue();
        rig.Bench.Flags[0].Side(East).Carriers.Should().Be(1, because: "the road counts its carrier on it as before");
        var requests = rig.Bench.History.Events.All.Where(e => e.Type == EventType.CarrierRequested).ToList();
        requests.Count.Should().Be(3, because: "the carrier and both flags record the extra request");
        requests.All(e => e.Cause == Cause.Carriers).Should().BeTrue(because: "with the carriers as the cause");
    }

    [TestMethod]
    public void ABusyRoadWhoseCarriersEqualItsLengthClassAsksForNone()
    {
        var rig = Busy(carriers: 2, goods: 3, capacity: 2);

        rig.Carriers.FlagPass(0);

        rig.Roster.Sent.Should().Be(0);
        rig.Bench.Flags[0].Side(East).CarrierOnTheWay.Should().BeFalse();
    }

    [TestMethod]
    public void ABusyRoadWithMoreCarriersThanItsLengthClassHoldsAsksAgain()
    {
        var rig = Busy(carriers: 2, goods: 3, capacity: 1);

        rig.Carriers.FlagPass(0);

        rig.Roster.Sent.Should()
            .Be(1, because: "only a count equal to the length class's stops the request (0x465189)");
    }

    [TestMethod]
    public void ABusyRoadWithACarrierOnTheWayAsksForNoOther()
    {
        var rig = Busy(carriers: 1, goods: 3, capacity: 2);
        rig.Bench.Flags[0].Side(East).ExpectCarrier();

        rig.Carriers.FlagPass(0);

        rig.Roster.Sent.Should().Be(0);
    }

    [TestMethod]
    public void ABusyRoadAsksForNoneWhileARequestOfItsFlagFoundNoCarrier()
    {
        var rig = Busy(carriers: 1, goods: 3, capacity: 2);
        rig.Bench.Flags[0].RecordCarrierRequest(true);

        rig.Carriers.FlagPass(0);

        rig.Roster.Sent.Should().Be(0, because: "the flag waits for the retry scan, as for a road's first carrier");
    }

    [TestMethod]
    public void ARoadWithTwoGoodsHeadingAlongItAsksForNoneAndShowsItsCarrier()
    {
        var rig = Busy(carriers: 1, goods: 2, capacity: 2);
        rig.Bench.Flags[0].Side(East).ClearCarrierHold();

        rig.Carriers.FlagPass(0);

        rig.Roster.Sent.Should().Be(0);
        rig.Bench.Flags[0]
            .Side(East)
            .HoldsCarrier.Should()
            .BeTrue(because: "a road that is not busy sets its bit in the status");
    }

    [TestMethod]
    public void ABusyRoadSetsNoBitInTheStatus()
    {
        var rig = Busy(carriers: 2, goods: 3, capacity: 2);
        rig.Bench.Flags[0].Side(East).ClearCarrierHold();

        rig.Carriers.FlagPass(0);

        rig.Bench.Flags[0].Side(East).HoldsCarrier.Should().BeFalse();
    }

    [TestMethod]
    public void ACrowdedFlagClearsTheBitOfItsBusyRoadAndANewGoodNoLongerRoutesAlongIt()
    {
        // Flag 1 holds seven goods for the castle's flag (0) to the west: its only road is busy, and the flag is crowded.
        var rig = new CarrierRig(
            carrier: true,
            capacities: [.. Enumerable.Repeat((byte)1, RuleTables.RoadCapacityCount)]
        );
        rig.Bench.Flags[0].Side(East).KeepCarriers(1);
        rig.Bench.Flags[1].Side(West).KeepCarriers(1);
        for (var place = 0; place < 7; place++)
        {
            rig.Goods.LayGood(1, place, Log, destination: 0, way: West);
        }

        rig.Carriers.FlagPass(0);

        rig.Bench.Flags[1]
            .Side(West)
            .HoldsCarrier.Should()
            .BeFalse(because: "seven goods clear the busy road's bit (0x46520b)");
        rig.Bench.Flags[0].Side(East).HoldsCarrier.Should().BeTrue(because: "the far end keeps its own bit");

        rig.Goods.LayGood(1, 7, Log);
        rig.Carriers.FlagPass(0);

        rig.Bench.Flags[1]
            .Places[7]
            .Destination.Should()
            .BeNull(because: "the storage search does not go along the cleared road, so the new good waits");
    }

    [TestMethod]
    public void AFlagWithSixGoodsKeepsTheBitOfItsBusyRoad()
    {
        var rig = Busy(carriers: 1, goods: 6, capacity: 1);

        rig.Carriers.FlagPass(0);

        rig.Bench.Flags[0].Side(East).HoldsCarrier.Should().BeTrue();
    }

    [TestMethod]
    public void ACrowdedFlagKeepsItsBitsOnATurnThatRoutesNothing()
    {
        var rig = Busy(carriers: 1, goods: 7, capacity: 1);
        rig.Bench.Flags[0].ClearGoodsTurn();

        rig.Carriers.FlagPass(0);

        rig.Bench.Flags[0]
            .Side(East)
            .HoldsCarrier.Should()
            .BeTrue(because: "the count of goods is taken only on a turn that routes them");
    }

    [TestMethod]
    public void ABusyWaterRoadWithFewerBoatmenThanItsLengthClassHoldsAsksForAnother()
    {
        var rig = Busy(carriers: 1, goods: 3, capacity: 2, water: true);

        rig.Carriers.FlagPass(0);

        rig.Roster.Sent.Should().Be(1, because: "a water road's busy rule is the land road's");
        rig.Bench.Settlers.Select(settler => settler.Job)
            .Should()
            .Contain(new Boatman(), "a water road asks for a boatman");
    }

    [TestMethod]
    public void ARoadAskedForACarrierWhenTheCastleHoldsNoneMarksTheFlagToAskAgainAfterTheRetryScan()
    {
        var rig = new CarrierRig();

        rig.Carriers.FlagPass(0);

        rig.Bench.Flags[0].CarrierRequestFailed.Should().BeTrue();
        rig.Bench.Flags[0].Side(East).CarrierOnTheWay.Should().BeFalse();
    }

    [TestMethod]
    public void ACarrierSentToARoadThatIsGoneStaysWhereItIsAndTheRoadCountsNoCarrier()
    {
        var rig = new CarrierRig();
        var walking = new Walks
        {
            Errand = new ToRoad { At = 0, Direction = East },
            Heading = new Heading { Value = 0 },
        };
        var settler = new Settler(new Carrier(), 0, 4, 4, 0, walking);
        rig.Bench.Roads.Remove(rig.Road);

        rig.Carriers.EnterRoad(rig.Bench.Settlers.Add(settler), settler);

        settler.Activity.Should().BeSameAs(walking);
        rig.Bench.Flags[0].Side(East).Carriers.Should().Be(0);
    }

    [TestMethod]
    public void ACarrierThatWaitsNextToAFlagTakesTheGoodThatWaitsForItsRoad()
    {
        var rig = new CarrierRig(carrier: true);
        rig.Goods.LayGood(1, 2, Log, destination: 0);
        rig.Goods.Turn(1);
        var approach = Heading.Facing(West).Retried;
        var settler = new Settler(
            new Carrier(),
            0,
            5,
            4,
            0,
            new WaitsAtFlag
            {
                Flag = 1,
                Direction = West,
                Approach = approach,
            }
        );
        var slot = rig.Bench.Settlers.Add(settler);

        rig.Registry.Handle(slot, settler);

        settler
            .Activity.Should()
            .BeAssignableTo<WalksRoad>(because: "the carrier claims its node and goes on in state 3");
        rig.Bench.Movement.Occupant(rig.Bench.Map.Index(5, 4)).Should().Be(slot, because: "it holds the node");
    }

    // A carrier on flag 0, at 4,4, that came along the road from flag 1 (heading west), marked to go: by the fourth empty turn at
    // the end of a busy road (Wait) or by the removal of its road (Removal: the mark with its good dropped).
    static (CarrierRig Rig, Settler Carrier, int Slot) MarkedOnFlag(Load? load)
    {
        var rig = new CarrierRig(carrier: true);
        var map = rig.Bench.Map;
        map.At(4, 4).FlagMark = true;
        map.At(4, 4).LinkTo(0);
        var castle = new Building(BuildingType.Castle, 3, 3, 0) { FillLow = 0xff, FillHigh = 0xff };
        rig.Bench.Buildings.Add(castle);
        map.At(3, 3).LinkTo(0);
        var settler = new Settler(
            new Carrier(),
            0,
            4,
            4,
            0,
            new WalksRoad
            {
                Load = load,
                Heading = Heading.Facing(West),
                Marked = true,
            }
        );
        var slot = rig.Bench.Settlers.Add(settler);
        rig.Bench.Clock = 8;

        return (rig, settler, slot);
    }

    [TestMethod]
    public void ACarrierMarkedToGoWalksToAStorageFromTheFlagItReaches()
    {
        var (rig, settler, slot) = MarkedOnFlag(load: null);

        rig.Registry.Handle(slot, settler);

        var walks = (Walks)settler.Activity;
        walks.Errand.Should().BeAssignableTo<ToStorage>(because: "state 2 with the storage mode 0xfe (0x43aea4)");
        walks.Heading.Should().Be(Heading.Facing(West), because: "it keeps its heading");
        ((int)settler.Timer).Should().Be(0);
        rig.Bench.History.Events.All.Any(e => e.Type == EventType.CarrierGoesHome && e.Cause == Cause.Carriers)
            .Should()
            .BeTrue(because: "the history records it with the carriers as the cause");
    }

    [TestMethod]
    public void ACarrierMarkedToGoTakesNoGoodThatWaitsAtTheFlag()
    {
        var (rig, settler, slot) = MarkedOnFlag(load: null);
        rig.Goods.LayGood(0, 2, Log, destination: 1, way: East);
        rig.Goods.WaitForRoad(0, East, 2);

        rig.Registry.Handle(slot, settler);

        settler.Activity.Should().BeAssignableTo<Walks>();
        rig.Bench.Flags[0].Places[2].Good.Should().Be(Log, because: "the good stays on its place");
        rig.Bench.Flags[0].Side(East).WaitingPlace.Should().Be(2, because: "and still waits for the road");
    }

    [TestMethod]
    public void ACarrierMarkedToGoWithAGoodForThisFlagsBuildingDeliversNothing()
    {
        var (rig, settler, slot) = MarkedOnFlag(new Load { Good = Log, Destination = 0 });

        rig.Registry.Handle(slot, settler);

        settler
            .Activity.Should()
            .BeAssignableTo<Walks>(because: "the mark is read before the delivery: no handover begins");
        rig.Stocked.Count.Should().Be(0);
    }

    // The removal marks a carrier that hands a good over (state 0xe) and drops its good. The handover's second half (0x43c4ea)
    // reads the mark as its own, clears it, and the carrier goes on along its road in state 3.
    [TestMethod]
    public void ACarrierMarkedWhileItHandsAGoodOverGoesOnAlongItsRoadAndNotToAStorage()
    {
        var (rig, settler, slot) = MarkedOnFlag(load: null);
        settler.Activity = new HandsOver
        {
            Load = null,
            Heading = Heading.Facing(East),
            Marked = true,
        };

        rig.Registry.Handle(slot, settler);

        var walks = (WalksRoad)settler.Activity;
        walks.Marked.Should().BeFalse(because: "the second half clears the mark");
        rig.Bench.History.Events.All.Any(e => e.Type == EventType.CarrierGoesHome)
            .Should()
            .BeFalse(because: "it walks to no storage");
    }

    [TestMethod]
    public void ABusyRoadAsksForAnotherCarrierWhileItsMarkedCarrierIsStillOnTheRoad()
    {
        var rig = Busy(carriers: 2, goods: 3, capacity: 2);
        var map = rig.Bench.Map;
        map.At(5, 4).Roads = new RoadSet { Bits = 1 << East | 1 << West };
        map.At(6, 4).FlagMark = true;
        map.At(6, 4).LinkTo(1);
        // The road's second carrier, next to flag 1 at its fourth empty turn.
        var settler = new Settler(
            new Carrier(),
            0,
            5,
            4,
            0,
            new WalksRoad
            {
                Load = null,
                Heading = Heading.Facing(West),
                Waits = 3,
            }
        );
        var slot = rig.Bench.Settlers.Add(settler);
        rig.Bench.Clock = 8;
        rig.Registry.Handle(slot, settler);
        ((WalksRoad)settler.Activity)
            .Marked.Should()
            .BeTrue(because: "the fourth empty turn marks the carrier and lowers the count");

        rig.Carriers.FlagPass(0);

        rig.Roster.Sent.Should().Be(1, because: "the road counts one carrier, fewer than its length class holds");
    }

    [TestMethod]
    public void ACarrierOnTheFlagItCarriesAGoodToHandsItOverAndTheCastleCountsIt() =>
        HandsOverIntoAStorage(BuildingType.Castle);

    [TestMethod]
    public void ACarrierOnTheFlagItCarriesAGoodToHandsItOverAndAStorehouseCountsIt() =>
        HandsOverIntoAStorage(BuildingType.Storehouse);

    static void HandsOverIntoAStorage(BuildingType type)
    {
        var rig = new CarrierRig(carrier: true);
        var map = rig.Bench.Map;
        map.At(4, 4).FlagMark = true;
        map.At(4, 4).LinkTo(0);
        var castle = new Building(type, 3, 3, 0) { FillLow = 0xff, FillHigh = 0xff };
        rig.Bench.Buildings.Add(castle);
        map.At(3, 3).LinkTo(0);
        var load = new Load { Good = Log, Destination = 0 };
        var settler = new Settler(
            new Carrier(),
            0,
            4,
            4,
            0,
            new WalksRoad { Load = load, Heading = Heading.Facing(West) }
        );
        var slot = rig.Bench.Settlers.Add(settler);
        rig.Bench.Clock = 8;

        rig.Registry.Handle(slot, settler);

        settler
            .Activity.Should()
            .BeAssignableTo<HandsOver>(because: "the carrier turns to the building and waits out the step");
        rig.Stocked.Count.Should().Be(0, because: "nothing is handed over before the step's time has run out");

        rig.Bench.Clock += 200;
        rig.Registry.Handle(slot, settler);

        rig.Stocked.Should().Equal(new[] { Log }, because: "the storage counts the log once");
        rig.StockedAt.Should().Equal(new[] { 0 }, because: "in the storage of the building it was handed into");
    }
}
