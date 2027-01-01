using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Application.Commands;

/// <summary>
/// The commands waiting for their tick, ordered by tick, then player, then arrival. One player's commands of one tick come out in the
/// order they were added, and every one is kept, also one equal to another. The order in which the commands of different players arrive
/// does not change the game (INV-0002).
/// </summary>
public sealed class CommandQueue
{
    readonly List<Command> _queue = [];

    /// <summary>The number of commands waiting.</summary>
    public int Count => _queue.Count;

    /// <summary>
    /// Queues a command for its tick, after the commands its player has waiting for that tick. Throws
    /// <see cref="ArgumentOutOfRangeException"/> when that tick is before <paramref name="tickCount"/>, the next tick to run. The queue
    /// keeps its own copy of the directions, the stock, and the settlers.
    /// </summary>
    public void Add(Command command, long tickCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(command.Tick, tickCount);
        var last = _queue.FindLastIndex(waiting =>
            (waiting.Tick, waiting.Player).CompareTo((command.Tick, command.Player)) <= 0
        );
        _queue.Insert(last + 1, command.Copied());
    }

    /// <summary>The waiting commands in the order they come out. Added to an empty queue in this order, they wait as they did here.</summary>
    internal ImmutableArray<Command> State() => [.. _queue.Select(command => command.Copied())];

    /// <summary>Takes the first command due at <paramref name="tick"/> out of the queue; false when none is.</summary>
    public bool TryTakeDue(long tick, out Command command)
    {
        if (_queue.Count > 0 && _queue[0].Tick == tick)
        {
            command = _queue[0];
            _queue.RemoveAt(0);

            return true;
        }

        command = default;

        return false;
    }
}
