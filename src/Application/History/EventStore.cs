using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Application.History;

/// <summary>
/// The newest events of one game in the order recorded (ADR 0011). Always on. The <see cref="GameHistory"/> fills it; it is outside the state
/// hash and no rule reads it (INV-0007). A store at its limit lets its oldest event go for a new one. It keeps the last event it let go of
/// each thing, so the state of a thing at any tick from <see cref="ReachesBackTo"/> on is the state in its last event up to that tick.
/// </summary>
/// <param name="limit">The most events the store holds, besides the one it keeps of each thing.</param>
public sealed class EventStore(int limit = EventStore.Limit)
{
    /// <summary>
    /// The events a game's store holds: some 200 MB. They reach back about a minute in a late game on the largest map, which records some 660
    /// events a tick, and further in a smaller game.
    /// </summary>
    public const int Limit = 500_000;

    readonly Queue<ThingEvent> _events = [];
    readonly Dictionary<ThingId, Queue<ThingEvent>> _byThing = [];

    /// <summary>The events the store holds, in the order they were recorded.</summary>
    public IReadOnlyCollection<ThingEvent> All => _events;

    /// <summary>The number of events recorded, the ones let go included.</summary>
    public int Count { get; private set; }

    /// <summary>The tick of the last event, or -1 for none.</summary>
    public long LastTick { get; private set; } = -1;

    /// <summary>The first tick whose states the store still answers: the tick of the last event it let go, or -1 while it holds every event.</summary>
    public long ReachesBackTo { get; private set; } = -1;

    /// <summary>
    /// The events of the thing in the order recorded, with the last one the store let go of it in front; empty for a thing that has none.
    /// </summary>
    public IReadOnlyList<ThingEvent> Of(ThingId thing) =>
        _byThing.TryGetValue(thing, out var events) ? [.. events] : [];

    /// <summary>
    /// The last event of the thing among the first <paramref name="count"/> recorded, or null. The store must still reach back to that
    /// count's tick.
    /// </summary>
    public ThingEvent? LastBefore(ThingId thing, int count)
    {
        var after = _events.Skip(count - (Count - _events.Count)).Count(e => e.Thing == thing);

        return _byThing.TryGetValue(thing, out var events) ? events.SkipLast(after).LastOrDefault() : null;
    }

    internal void Add(ThingEvent thingEvent)
    {
        if (_events.Count == limit)
        {
            LetOldestGo();
        }

        _events.Enqueue(thingEvent);
        Count++;
        LastTick = thingEvent.Tick;
        if (!_byThing.TryGetValue(thingEvent.Thing, out var events))
        {
            _byThing[thingEvent.Thing] = events = [];
        }

        events.Enqueue(thingEvent);
    }

    // The thing's queue keeps the event in front, in place of the one kept before.
    void LetOldestGo()
    {
        var oldest = _events.Dequeue();
        ReachesBackTo = oldest.Tick;
        var events = _byThing[oldest.Thing];
        if (!ReferenceEquals(events.Peek(), oldest))
        {
            events.Dequeue();
        }
    }
}
