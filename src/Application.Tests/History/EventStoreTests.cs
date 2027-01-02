using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.History;

// The store lets its oldest events go once it holds its limit (ADR 0011). What it still answers must be what a store of every event answers.
[TestClass]
public sealed class EventStoreTests
{
    static ThingEvent Event(long tick, int slot, int value) =>
        new()
        {
            Tick = tick,
            Type = EventType.Stepped,
            Thing = new ThingId
            {
                Kind = ThingId.SettlerKind,
                Slot = slot,
                Fill = 1,
            },
            State = new ThingState { Fields = [("value", value)] },
            Cause = Cause.Settlers,
            Other = null,
        };

    // 2000 events of ten things, some of which change rarely, three events a tick.
    static List<ThingEvent> Events()
    {
        var random = new Random(7);

        return [.. Enumerable.Range(0, 2000).Select(i => Event(i / 3, (int)Math.Sqrt(random.Next(100)), i))];
    }

    static ThingEvent? LastUpTo(IEnumerable<ThingEvent> events, ThingId thing, long tick) =>
        events.LastOrDefault(e => e.Thing == thing && e.Tick <= tick);

    [TestMethod]
    public void AStoreAtItsLimitKeepsTheNewestEventsAndCountsEveryOne()
    {
        var store = new EventStore(100);
        var events = Events();

        events.ForEach(store.Add);

        store.All.Should().Equal(events.TakeLast(100));
        store.Count.Should().Be(2000);
        store.LastTick.Should().Be(events[^1].Tick);
        store.ReachesBackTo.Should().Be(events[^101].Tick);
    }

    [TestMethod]
    public void AStoreBelowItsLimitReachesBackToTheStart()
    {
        var store = new EventStore(100);

        Events().Take(100).ToList().ForEach(store.Add);

        store.All.Should().HaveCount(100);
        store.ReachesBackTo.Should().Be(-1);
    }

    [TestMethod]
    public void EveryTickTheStoreReachesBackToGivesEachThingTheStateAStoreOfEveryEventGives()
    {
        var store = new EventStore(100);
        var events = Events();
        events.ForEach(store.Add);

        foreach (var thing in events.Select(e => e.Thing).Distinct())
        {
            for (var tick = store.ReachesBackTo; tick <= store.LastTick; tick++)
            {
                LastUpTo(store.Of(thing), thing, tick).Should().BeSameAs(LastUpTo(events, thing, tick));
            }

            store.Of(thing).Count(e => !store.All.Contains(e)).Should().BeLessThanOrEqualTo(1);
        }
    }

    [TestMethod]
    public void TheLastEventOfAThingBeforeACountIsTheOneAStoreOfEveryEventGives()
    {
        var store = new EventStore(100);
        var events = Events();
        events.ForEach(store.Add);

        foreach (var thing in events.Select(e => e.Thing).Distinct())
        {
            for (var count = 1900; count <= 2000; count++)
            {
                store
                    .LastBefore(thing, count)
                    .Should()
                    .BeSameAs(events.Take(count).LastOrDefault(e => e.Thing == thing));
            }
        }
    }
}
