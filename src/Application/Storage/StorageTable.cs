using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Application.Storage;

/// <summary>
/// The storage items of the game in the order of their slots, those of every player in the one table (<c>CONTEXT.md</c>, ADR 0027,
/// the original's <c>Table120</c>, <c>docs/rules/item-tables.md</c>). A new item takes the first free slot (<c>0x45dd1c</c>), and a
/// freed slot is used again; the count falls past the free slots at the table's end (<c>0x45e012</c>). The table holds no slot limit
/// (<c>+0x264</c>, which <c>0x41dbea</c> sets from the memory class alone).
/// </summary>
/// <param name="catalog">The content catalog of the game: each item holds a place for each of its goods.</param>
public sealed class StorageTable(ContentCatalog catalog)
{
    // A free slot is null.
    readonly List<StorageItem?> _items = [];

    // The item a player with none reads: no stock and no waiting settlers, outside the table.
    readonly StorageItem[] _none =
    [
        .. Enumerable.Range(0, Territory.Players).Select(player => new StorageItem(catalog, player)),
    ];

    /// <summary>The whole state of the table as values: every slot in order, the free ones too.</summary>
    internal StorageTableState State() =>
        new()
        {
            Items = [.. _items.Select(item => item?.State())],
            Outside = [.. _none.Select(item => item.State())],
            Limit = Limit,
        };

    /// <summary>
    /// Takes back the state <see cref="State"/> gave. Throws <see cref="ArgumentException"/> where an item holds a good the catalog lacks, or a player
    /// has no item outside the table.
    /// </summary>
    internal void Restore(StorageTableState state)
    {
        StateList.Check(state.Outside, _none.Length, nameof(state.Outside));
        _items.AddRange(state.Items.Select(item => item is null ? null : new StorageItem(catalog, item)));
        for (var player = 0; player < _none.Length; player++)
        {
            _none[player] = new StorageItem(catalog, state.Outside[player]);
        }

        Limit = state.Limit;
    }

    /// <summary>
    /// The slot limit (the word <c>+0x264</c>, <c>docs/rules/item-tables.md</c>, "The slot limits"): an item takes no slot at or past it. The
    /// program sets it from the memory class. The engine sets none, so a game holds as many items as its storages need.
    /// </summary>
    public int Limit { get; set; } = int.MaxValue;

    /// <summary>Whether the next item would take a slot at or past <see cref="Limit"/>: the allocator then changes nothing (<c>0x45dd1c</c>).</summary>
    public bool IsFull => NextSlot >= Limit;

    /// <summary>The item whose building stands in the slot of the building table, or null for none.</summary>
    public StorageItem? OfBuilding(int buildingSlot) => All.FirstOrDefault(item => item.BuildingSlot == buildingSlot);

    /// <summary>The item whose flag stands in the slot of the flag table, or null for none.</summary>
    public StorageItem? OfFlag(int flagSlot) => All.FirstOrDefault(item => item.FlagSlot == flagSlot);

    /// <summary>The number of slots, free ones before the last item included (<c>+0x266</c>).</summary>
    public int Count => _items.Count;

    /// <summary>The slot the next item takes: the first free one, else the end of the table.</summary>
    public int NextSlot
    {
        get
        {
            var free = _items.FindIndex(item => item is null);

            return free >= 0 ? free : _items.Count;
        }
    }

    /// <summary>The item in the slot. Throws <see cref="ArgumentOutOfRangeException"/> for a free slot or one past the table, naming it.</summary>
    public StorageItem this[int slot] =>
        (uint)slot < _items.Count && _items[slot] is { } item
            ? item
            : throw new ArgumentOutOfRangeException(nameof(slot), slot, "No storage item stands in the slot.");

    /// <summary>Whether an item stands in the slot.</summary>
    public bool IsUsed(int slot) => (uint)slot < _items.Count && _items[slot] is not null;

    /// <summary>
    /// Takes the first free slot for a new item of the player that holds no good and returns the item (the allocator clears the item, <c>0x45dd1c</c>). Throws <see cref="ArgumentOutOfRangeException"/>
    /// for a player outside 0 to 3, naming it.
    /// </summary>
    public StorageItem Allocate(int player)
    {
        var slot = NextSlot;
        var item = new StorageItem(catalog, Territory.CheckPlayer(player), slot);
        item.Place(new Dictionary<Good, int>());
        if (slot == _items.Count)
        {
            _items.Add(item);
        }
        else
        {
            _items[slot] = item;
        }

        return item;
    }

    /// <summary>Frees the slot (<c>0x45e012</c>) and lets the count fall past the free slots at the table's end.</summary>
    public void Free(int slot)
    {
        _ = this[slot];
        _items[slot] = null;
        while (_items.Count > 0 && _items[^1] is null)
        {
            _items.RemoveAt(_items.Count - 1);
        }
    }

    /// <summary>The items in the order of their slots.</summary>
    public IEnumerable<StorageItem> All => _items.OfType<StorageItem>();

    /// <summary>The items of the player in the order of their slots. Throws <see cref="ArgumentOutOfRangeException"/> for a player outside 0 to 3, naming it.</summary>
    public IEnumerable<StorageItem> OfPlayer(int player)
    {
        Territory.CheckPlayer(player);

        return All.Where(item => item.Player == player);
    }

    /// <summary>
    /// The first item of the player, which is its castle's while the player holds no other; for a player with no item, an empty one
    /// outside the table. Throws <see cref="ArgumentOutOfRangeException"/> for a player outside 0 to 3, naming it.
    /// </summary>
    public StorageItem Of(int player) => OfPlayer(player).FirstOrDefault() ?? _none[player];
}
