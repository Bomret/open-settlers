using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// A player's storage (<c>CONTEXT.md</c>): its castle, the goods in it, the settlers who wait in it, and the slots of its building and
/// of its flag in their tables.
/// </summary>
/// <param name="catalog">The content catalog of the game: the stock holds a place for each of its goods.</param>
/// <param name="player">The player the storage belongs to (0 to 3).</param>
public sealed class CastleStock(ContentCatalog catalog, int player = 0)
{
    /// <summary>The cap of a good's count in the castle.</summary>
    const int Cap = 50000;

    /// <summary>The player the storage belongs to.</summary>
    public int Player { get; } = player;

    /// <summary>The castle of the player, or null before it is placed.</summary>
    public Castle? Castle { get; private set; }

    /// <summary>The slot of the storage's building in the building table, or -1 before the castle is placed.</summary>
    public int BuildingSlot { get; private set; } = -1;

    /// <summary>The slot of the storage's flag in the flag table, or -1 before the castle is placed.</summary>
    public int FlagSlot { get; private set; } = -1;

    /// <summary>The settlers a request has sent out of the storage that have not left it yet (word at 0x4a of the storage item).</summary>
    public int LeavingCount { get; internal set; }

    /// <summary>The slot of the settler that waits in the storage's list for a job (word at 0x42 + 2 times the job), 0 for none.</summary>
    public int Waiting(Job job) => _waiting.GetValueOrDefault(job);

    // The entry of a job in the storage's list of waiting settlers.
    internal ref ushort Entry(Job job) => ref CollectionsMarshal.GetValueRefOrAddDefault(_waiting, job, out _);

    readonly Dictionary<Job, ushort> _waiting = [];

    /// <summary>The storage's building and flag stand in the slots of their tables.</summary>
    public void Anchor(int buildingSlot, int flagSlot)
    {
        BuildingSlot = buildingSlot;
        FlagSlot = flagSlot;
    }

    /// <summary>The content catalog the stock is keyed by.</summary>
    public ContentCatalog Catalog { get; } = catalog;

    /// <summary>
    /// The goods in the castle: the count of each entry of the catalog, in the order of <see cref="ContentCatalog.Goods"/> (entry
    /// <c>i</c> of the catalog has the count <c>i</c>). Empty before the castle is placed.
    /// </summary>
    public IReadOnlyList<int> Stock { get; private set; } = [];

    /// <summary>The logs the castle holds.</summary>
    public int Logs => Count(Good.Log);

    /// <summary>The planks the castle holds.</summary>
    public int Planks => Count(Good.Plank);

    /// <summary>The stones the castle holds.</summary>
    public int Stones => Count(Good.Stone);

    /// <summary>The counts of the six food goods (<see cref="Good.Foods"/>) in the castle, in the order of the food readout.</summary>
    public IReadOnlyList<int> FoodCounts => [.. Good.Foods.Select(Count)];

    /// <summary>
    /// The count of a good in the castle; 0 for no good and before the castle is placed. Throws for a good the catalog lacks, naming it.
    /// </summary>
    public int Count(Good good) => PlaceOf(good) is { } place && place < Stock.Count ? Stock[place] : 0;

    /// <summary>
    /// The castle stands, holding <paramref name="stock"/>: a count for each good it names and 0 for every other good of the catalog.
    /// Throws for a good the catalog lacks, naming it.
    /// </summary>
    public void Place(Castle castle, IReadOnlyDictionary<Good, int> stock)
    {
        var counts = new int[Catalog.Goods.Length];
        foreach (var (good, count) in stock)
        {
            counts[PlaceOf(good) ?? throw new ArgumentException("the start stock names no good")] = count;
        }

        Castle = castle;
        Stock = counts;
    }

    /// <summary>The castle takes one good in, up to the 50000 its count holds.</summary>
    public void Add(Good good) => Change(good, 1);

    /// <summary>The castle takes <paramref name="count"/> goods of a kind in, up to the 50000 its count holds.</summary>
    public void Add(Good good, int count) => Change(good, count);

    /// <summary>The castle gives one good out of its stock; it tells whether the count held one.</summary>
    public bool Take(Good good)
    {
        if (Count(good) == 0)
        {
            return false;
        }

        Change(good, -1);

        return true;
    }

    // The place of the good's entry in the catalog's order; null for no good. A good the catalog lacks is an error.
    int? PlaceOf(Good good) => good.IsNone ? null : _places[Catalog.Require(good).Name];

    readonly Dictionary<string, int> _places = catalog
        .Goods.Select((entry, place) => (entry.Name, place))
        .ToDictionary(entry => entry.Name, entry => entry.place);

    void Change(Good good, int by)
    {
        if (PlaceOf(good) is not { } place || place >= Stock.Count)
        {
            return;
        }

        int[] stock = [.. Stock];
        stock[place] = Math.Min(stock[place] + by, Cap);
        Stock = stock;
    }
}
