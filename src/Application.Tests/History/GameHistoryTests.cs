using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.History;

// The game history as its own part (ADR 0011, ADR 0013, INV-0007).
[TestClass]
public sealed class GameHistoryTests
{
    // A stand-in for the exporter: every thing's state is its slot.
    sealed class SlotSnapshots : IThingSnapshots
    {
        public ThingState Building(int slot) => new() { Fields = [("slot", slot)] };

        public ThingState Flag(int slot) => new() { Fields = [("slot", slot)] };

        public ThingState Settler(int slot) => new() { Fields = [("slot", slot), ("state", State)] };

        public string GoodText(Good good) => good.Name;

        public int State { get; set; }
    }

    [TestMethod]
    public void TheHistoryNeedsNoGameToRecordAndAnswerAnEvent()
    {
        var tick = 4L;
        var history = new GameHistory(new SlotSnapshots(), () => tick);
        history.FillBuilding(2);

        history.RecordBuilding(2, EventType.PlaceCastle, Cause.Settlers);

        var thing = history.BuildingId(2);
        thing.ToString().Should().Be("building#2.1");
        history.EventsOf(thing).Single().Tick.Should().Be(4);
    }

    [TestMethod]
    public void AStateBeforeAThingsFirstEventIsRefusedWithTheTickOfItsFirstEvent()
    {
        var tick = 3L;
        var history = new GameHistory(new SlotSnapshots(), () => tick);
        history.RecordBuilding(0, EventType.PlaceCastle, Cause.Settlers);
        tick = 5;

        var (state, refusal) = history.StateAt(history.BuildingId(0), 1);

        state.Should().BeNull();
        refusal.Should().Be("building#0.0 first appears at 0:00.24 (tick 3), after 0:00.08 (tick 1)");
    }

    [TestMethod]
    public void AStateFromBeforeTheKeptHistoryIsRefusedWithTheTickTheHistoryStartsAt()
    {
        var tick = 0L;
        var history = new GameHistory(new SlotSnapshots(), () => tick);
        history.RecordFlag(1, EventType.PlaceFlag, Cause.Settlers);
        for (; tick <= EventStore.Limit + 1; tick++)
        {
            history.RecordBuilding(0, EventType.PlaceCastle, Cause.Settlers);
        }

        // The store let go the flag's event and the building's first two, so the history starts at the tick of the second.
        history.StateAt(history.FlagId(1), 1).State!.Get("slot").Should().Be(1);
        var (state, refusal) = history.StateAt(history.FlagId(1), 0);

        state.Should().BeNull();
        refusal.Should().Be("0:00.00 (tick 0) is from before the kept history, which starts at 0:00.08 (tick 1)");
    }

    [TestMethod]
    public void AStatePastTheLastTickRunIsRefusedWithTheGameTimesOfBoth()
    {
        var history = new GameHistory(new SlotSnapshots(), () => 5);
        history.RecordBuilding(0, EventType.PlaceCastle, Cause.Settlers);

        var (state, refusal) = history.StateAt(history.BuildingId(0), 1000);

        state.Should().BeNull();
        refusal.Should().Be("1:20.00 (tick 1000) has not run: the game ran up to 0:00.40 (tick 5)");
    }

    [TestMethod]
    public void AStateBeforeAnyTickRanIsRefusedAsNotRun()
    {
        var history = new GameHistory(new SlotSnapshots(), () => 0);

        var (state, refusal) = history.StateAt(history.BuildingId(0), 0);

        state.Should().BeNull();
        refusal.Should().Be("0:00.00 (tick 0) has not run: no tick has run");
    }

    [TestMethod]
    public void ACarriedCauseEndsWithTheEventThatLeavesTheSettlerIdle()
    {
        var snapshots = new SlotSnapshots { State = 2 };
        var history = new GameHistory(snapshots, () => 0);
        var command = Cause.Placed(history.BuildingId(0));
        history.CarryCause(0, command);
        history.RecordSettler(0, EventType.PlaceCastle, Cause.Settlers);
        snapshots.State = 1;
        history.RecordSettler(0, EventType.PlaceCastle, Cause.Settlers);
        history.RecordSettler(0, EventType.PlaceCastle, Cause.Settlers);

        var causes = history.EventsOf(history.SettlerId(0)).Select(e => e.Cause).ToArray();

        causes.Should().Equal([command, command, Cause.Settlers]);
    }

    [TestMethod]
    public void TheGameHoldsNoHistoryMemberBesidesTheHistoryProperty()
    {
        var historyNames = new[]
        {
            "Events",
            "EventsOf",
            "SettlerId",
            "BuildingId",
            "FlagId",
            "StateAt",
            "CarryCause",
            "EndCarry",
            "RecordBuilding",
            "RecordFlag",
            "RecordSettler",
            "Record",
        };
        const BindingFlags All =
            BindingFlags.Instance
            | BindingFlags.Static
            | BindingFlags.Public
            | BindingFlags.NonPublic
            | BindingFlags.DeclaredOnly;

        var left = typeof(Game).GetMembers(All).Select(m => m.Name).Where(historyNames.Contains).ToArray();

        left.Should().BeEmpty();
        typeof(Game).GetProperty(nameof(Game.History)).Should().NotBeNull();
    }
}
