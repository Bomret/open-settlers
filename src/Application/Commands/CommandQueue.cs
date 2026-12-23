using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Application.Commands;

/// <summary>
/// The commands waiting for their tick. The commands due at one tick come out in a total order, so that the order of
/// <see cref="Add"/> calls does not change the game (INV-0002).
/// </summary>
public sealed class CommandQueue
{
    readonly ContentCatalog _catalog;
    readonly SortedSet<Command> _queue;

    /// <summary>
    /// Creates an empty queue whose commands that differ only in the building type they place come in the order of the types'
    /// <see cref="BuildingEntry.TieRank"/> in <paramref name="catalog"/>. Comparing such a command with a type the catalog lacks throws
    /// an <see cref="InvalidOperationException"/> that names the type.
    /// </summary>
    public CommandQueue(ContentCatalog catalog)
    {
        _catalog = catalog;
        _queue = [with(Comparer<Command>.Create(Compare))];
    }

    /// <summary>The number of commands waiting.</summary>
    public int Count => _queue.Count;

    /// <summary>
    /// Queues a command for its tick. Throws <see cref="ArgumentOutOfRangeException"/> when that tick is before
    /// <paramref name="tickCount"/>, the next tick to run. A command equal to one already queued is the same command and
    /// queues once; the queue keeps its own copy of the directions, the stock, and the settlers.
    /// </summary>
    public void Add(Command command, long tickCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(command.Tick, tickCount);
        _queue.Add(
            command with
            {
                Directions = command.Directions?.ToArray(),
                Stock = command.Stock is null ? null : new Dictionary<Good, int>(command.Stock),
                Settlers = command.Settlers?.ToArray(),
            }
        );
    }

    /// <summary>Takes the first command due at <paramref name="tick"/> out of the queue; false when none is.</summary>
    public bool TryTakeDue(long tick, out Command command)
    {
        if (_queue.Count > 0 && _queue.Min.Tick == tick)
        {
            command = _queue.Min;
            _queue.Remove(command);

            return true;
        }

        command = default;

        return false;
    }

    int Compare(Command a, Command b)
    {
        var order = (a.Tick, a.Player, a.Kind, a.X, a.Y).CompareTo((b.Tick, b.Player, b.Kind, b.X, b.Y));

        // A command with no building comes before one with a building; buildings go by their tie rank, the lower first.
        if (order == 0 && (a.Building is null) != (b.Building is null))
        {
            order = a.Building is null ? -1 : 1;
        }
        else if (order == 0 && a.Building is { } typeA && b.Building is { } typeB && typeA != typeB)
        {
            order = _catalog.Require(typeA).TieRank.CompareTo(_catalog.Require(typeB).TieRank);
        }

        // Setting commands come by the setting's name, then the value, so two of one tick apply in one order.
        if (order == 0)
        {
            order = string.CompareOrdinal(a.Setting?.Name, b.Setting?.Name);
        }

        if (order == 0)
        {
            order = string.CompareOrdinal(a.Military?.Name, b.Military?.Name);
        }

        if (order == 0)
        {
            order = Nullable.Compare(a.Value, b.Value);
        }

        if (order == 0)
        {
            order = Nullable.Compare(a.Word, b.Word);
        }

        // The directions of a road, compared one by one, the shorter first where one is the start of the other.
        var (da, db) = (a.Directions ?? [], b.Directions ?? []);
        for (var i = 0; order == 0 && i < Math.Min(da.Count, db.Count); i++)
        {
            order = da[i].CompareTo(db[i]);
        }

        return order != 0 ? order : da.Count.CompareTo(db.Count);
    }
}
