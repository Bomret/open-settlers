using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Domain.Transport;

/// <summary>
/// The flags of every player in the order of their slots in the original's flag table: one table for all players, each flag
/// with its player, in the order they were placed. A taken-down flag leaves a free slot that the next flag takes; the count falls past the free slots at the
/// table's end (the allocator <c>0x45d7ad</c> and the free <c>0x45d974</c>).
/// </summary>
public sealed class FlagTable : IReadOnlyList<Flag>
{
    /// <summary>
    /// The number of flags the table holds, the same for every map size. The original's table has 16391 slots (the word <c>+0x258</c>,
    /// which <c>0x41dbea</c> sets at the program's start) and gives its first slot to a dummy, which this table lacks: the slot n here is the
    /// slot n + 1 there (<c>docs/rules/item-tables.md</c>).
    /// </summary>
    public const int Capacity = 16390;

    readonly List<Flag> _flags = [];

    /// <summary>A table with no flag.</summary>
    public FlagTable() { }

    /// <summary>A table with a flag, or a free slot, for each entry of <paramref name="state"/> in the order of the slots.</summary>
    public FlagTable(ImmutableArray<FlagState> state) => _flags.AddRange(state.Select(flag => new Flag(flag)));

    /// <summary>The whole state of the table as values: every slot in order, the free ones with the item their last flag left.</summary>
    public ImmutableArray<FlagState> State() => [.. _flags.Select(flag => flag.State())];

    /// <summary>The number of slots, free ones before the last flag included.</summary>
    public int Count => _flags.Count;

    /// <summary>Whether no further flag fits: the next slot is past <see cref="Capacity"/>.</summary>
    public bool IsFull => NextSlot >= Capacity;

    /// <summary>The slot the next flag takes: the first free one, else the end of the table.</summary>
    public int NextSlot
    {
        get
        {
            var free = _flags.FindIndex(flag => flag.IsFree);

            return free >= 0 ? free : _flags.Count;
        }
    }

    /// <summary>The flag in the slot.</summary>
    public Flag this[int slot] => _flags[slot];

    /// <summary>The slot of the flag on the node at (<paramref name="x"/>, <paramref name="y"/>), or -1 where none stands there.</summary>
    public int SlotAt(int x, int y) => _flags.FindIndex(flag => flag.X == x && flag.Y == y);

    /// <summary>Puts a new flag of the player on the node into the next slot and returns the slot.</summary>
    public int Add(int x, int y, int player = 0)
    {
        var slot = NextSlot;
        var flag = new Flag(x, y, player);
        if (slot == _flags.Count)
        {
            _flags.Add(flag);
        }
        else
        {
            _flags[slot] = flag;
        }

        return slot;
    }

    /// <summary>Frees the slot, and drops the free slots at the end of the table.</summary>
    public void Free(int slot)
    {
        _flags[slot].Release();
        while (_flags.Count > 0 && _flags[^1].IsFree)
        {
            _flags.RemoveAt(_flags.Count - 1);
        }
    }

    /// <inheritdoc />
    public IEnumerator<Flag> GetEnumerator() => _flags.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
