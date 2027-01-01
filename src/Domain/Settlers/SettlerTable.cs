using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Domain.Settlers;

/// <summary>
/// The settlers in the order of their slots in the original's settler table: the castle's first 20, then each created one.
/// The slot is a settler's number for its whole life.
/// </summary>
public sealed class SettlerTable : IReadOnlyList<Settler>
{
    readonly List<Settler> _settlers = [];

    /// <summary>A table with no settler.</summary>
    public SettlerTable() { }

    /// <summary>A table with a settler, or a free slot, for each entry of <paramref name="state"/> in the order of the slots.</summary>
    public SettlerTable(ImmutableArray<SettlerState> state) =>
        _settlers.AddRange(state.Select(settler => new Settler(settler)));

    /// <summary>The whole state of the table as values: every slot in order, the free ones too.</summary>
    public ImmutableArray<SettlerState> State() => [.. _settlers.Select(settler => settler.State())];

    /// <summary>The number of settlers.</summary>
    public int Count => _settlers.Count;

    /// <summary>
    /// The size of the original's settler table on the map, <see cref="SizeOf"/>; <see cref="int.MaxValue"/> for a table built
    /// without one.
    /// </summary>
    public int Capacity { get; init; } = int.MaxValue;

    /// <summary>
    /// Whether the table takes no more settlers. The original's slot 0 is a dummy that <c>MapGen_InitParams</c> (<c>0x421530</c>)
    /// takes from the table's free count, so a game holds one settler less than <see cref="Capacity"/>; this table has no dummy.
    /// </summary>
    public bool IsFull => Room <= 0;

    /// <summary>The number of settlers the table still takes: <see cref="Capacity"/> less the dummy slot and the settlers it holds.</summary>
    public int Room => Capacity - 1 - Count;

    /// <summary>The size of the settler table on a map of the size: (width / 32) * (height / 32) * 500 (<c>Map_SetGeometry</c>, <c>0x42195c</c>).</summary>
    public static int SizeOf(MapSize size) => size.Width / 32 * (size.Height / 32) * 500;

    /// <summary>The settler in the slot.</summary>
    public Settler this[int slot] => _settlers[slot];

    /// <summary>
    /// Puts a settler into the first free slot, or into the next slot where none is free, and returns the slot (the allocator of the
    /// original's tables, <c>0x45e121</c>).
    /// </summary>
    public int Add(Settler settler)
    {
        var free = _settlers.FindIndex(candidate => candidate.Activity is Freed);
        if (free >= 0)
        {
            _settlers[free] = settler;

            return free;
        }

        _settlers.Add(settler);

        return _settlers.Count - 1;
    }

    /// <summary>Whether the slot is free: its settler was freed and no settler has taken the slot since.</summary>
    public bool IsFree(int slot) => slot < _settlers.Count && _settlers[slot].Activity is Freed;

    /// <summary>
    /// Frees the slot (<c>0x45e273</c>) and lets the count fall past the free slots at the table's end, as <see cref="BuildingTable.Free"/>
    /// does for the buildings.
    /// </summary>
    public void Free(int slot)
    {
        _settlers[slot] = new Settler(new Jobless(), 0, 0, 0, 0, new Freed());
        while (_settlers.Count > 0 && _settlers[^1].Activity is Freed)
        {
            _settlers.RemoveAt(_settlers.Count - 1);
        }
    }

    /// <summary>The slot of the settler.</summary>
    public int SlotOf(Settler settler) => _settlers.IndexOf(settler);

    /// <inheritdoc />
    public IEnumerator<Settler> GetEnumerator() => _settlers.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
