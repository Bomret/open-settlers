using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.InteropServices;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Storage;

/// <summary>
/// A storage item (<c>CONTEXT.md</c>, ADR 0027): the item of the storage table (<see cref="StorageTable"/>) a storage holds, with its
/// player, its goods, its two outstanding slots, the settlers who wait in it, its counts of settlers leaving and of settlers without a job,
/// and the slots of its building and of its flag in their tables.
/// </summary>
/// <param name="catalog">The content catalog of the game: the stock holds a place for each of its goods.</param>
/// <param name="player">The player the storage belongs to (0 to 3).</param>
/// <param name="slot">The slot of the item in the storage table, or -1 for an item outside it.</param>
public sealed class StorageItem(ContentCatalog catalog, int player = 0, int slot = -1)
{
    /// <summary>The cap of a good's count in the storage.</summary>
    const int Cap = 50000;

    /// <summary>The player the storage belongs to.</summary>
    public int Player { get; } = player;

    /// <summary>The slot of the item in the storage table (byte 14 of a settler that waits in it), or -1 for an item outside the table.</summary>
    public int Slot { get; } = slot;

    /// <summary>
    /// An item in the state <paramref name="state"/> holds. Throws <see cref="ArgumentException"/> where it holds a good the catalog lacks, naming it.
    /// </summary>
    internal StorageItem(ContentCatalog catalog, StorageItemState state)
        : this(catalog, state.Player, state.Slot)
    {
        Anchor(state.BuildingSlot, state.FlagSlot);
        JoblessCount = state.JoblessCount;
        GoodsSwitch = state.GoodsSwitch;
        SettlersSwitch = state.SettlersSwitch;
        LeavingCount = state.LeavingCount;
        FirstOutstanding = state.FirstOutstanding;
        SecondOutstanding = state.SecondOutstanding;
        foreach (var (job, slot) in state.Waiting)
        {
            _waiting[job] = slot;
        }

        if (!state.Stock.IsEmpty)
        {
            Place(state.Stock);
        }
    }

    /// <summary>The whole state of the item as values.</summary>
    internal StorageItemState State() =>
        new()
        {
            Player = Player,
            Slot = Slot,
            BuildingSlot = BuildingSlot,
            FlagSlot = FlagSlot,
            JoblessCount = JoblessCount,
            GoodsSwitch = GoodsSwitch,
            SettlersSwitch = SettlersSwitch,
            LeavingCount = LeavingCount,
            FirstOutstanding = FirstOutstanding,
            SecondOutstanding = SecondOutstanding,
            Waiting = _waiting
                .Where(entry => entry.Value is not null)
                .ToImmutableDictionary(entry => entry.Key, entry => entry.Value!.Value),
            Stock = Stock
                .Select((count, place) => (Good: new Good { Name = Catalog.Goods[place].Name }, count))
                .ToImmutableDictionary(entry => entry.Good, entry => entry.count),
        };

    /// <summary>The slot of the storage's building in the building table, or -1 before it is placed.</summary>
    public int BuildingSlot { get; private set; } = -1;

    /// <summary>The slot of the storage's flag in the flag table, or -1 before it is placed.</summary>
    public int FlagSlot { get; private set; } = -1;

    /// <summary>
    /// The settlers of the storage without a job (word at 0x40 of the storage item), a 16-bit word that wraps as the original's does. The setter is public
    /// because the tests of other projects and the request side set the word from outside the Application assembly, and INV-0012 lets no other test
    /// project see its internals.
    /// </summary>
    public ushort JoblessCount { get; set; }

    /// <summary>
    /// The storage's switch for goods (bits 0 and 1 of byte 1 of the storage item, with bit 7 of the flag's byte <c>+0x44</c>, which the
    /// flag carries as <see cref="Flag.AcceptsGoods"/>): accepting (no bit), refusing (bit 0), or emptying out (bits 0 and 1). The setter is
    /// public because tests of other projects set the byte from outside the Application assembly (INV-0012). The command
    /// (<see cref="CommandKind.SetSwitch"/>) sets it together with the flag's mark.
    /// </summary>
    public SwitchMode GoodsSwitch { get; set; }

    /// <summary>
    /// The storage's switch for settlers (bits 2 and 3 of byte 1 of the storage item, with bit 7 of the flag's byte <c>+0x42</c>, which the
    /// flag carries as <see cref="Flag.AcceptsSettlers"/>): accepting (no bit), refusing (bit 2), or emptying out (bits 2 and 3). The setter is
    /// public as that of <see cref="GoodsSwitch"/> is.
    /// </summary>
    public SwitchMode SettlersSwitch { get; set; }

    /// <summary>
    /// The storage takes no new settlers (bit 2 of byte 1 of the storage item): the pick that splits new settlers over the storages passes it by
    /// (<c>Settler_CreateInStorage</c>, <c>0x44333d</c>, <c>docs/rules/new-settlers.md</c>). The settlers a storage already holds stay. It holds
    /// for a refusing and for an emptying settlers switch (<see cref="SettlersSwitch"/>), as the panel's two writes set bit 2 both times.
    /// </summary>
    public bool BarsNewSettlers => SettlersSwitch != SwitchMode.Accept;

    /// <summary>
    /// Sets the goods switch and the flag's mark together, the one writer of the pair (the panel's command and the computer player's review both call it): the
    /// flag accepts goods only where the switch is <see cref="SwitchMode.Accept"/>.
    /// </summary>
    public void SetGoodsSwitch(SwitchMode mode, Flag flag)
    {
        GoodsSwitch = mode;
        flag.AcceptsGoods = mode == SwitchMode.Accept;
    }

    /// <summary>The settlers' counterpart of <see cref="SetGoodsSwitch"/>: the settlers switch and the flag's settlers mark.</summary>
    public void SetSettlersSwitch(SwitchMode mode, Flag flag)
    {
        SettlersSwitch = mode;
        flag.AcceptsSettlers = mode == SwitchMode.Accept;
    }

    /// <summary>The settlers a request has sent out of the storage that have not left it yet (word at 0x4a of the storage item).</summary>
    public int LeavingCount { get; internal set; }

    /// <summary>
    /// The first outstanding slot (<c>+0x3a</c>, <c>+0x3c</c>), whose good the storage's keeper carries out next. The setters of both slots are public as
    /// that of <see cref="GoodsSwitch"/> is.
    /// </summary>
    public OutstandingSlot FirstOutstanding { get; set; }

    /// <summary>The second outstanding slot (<c>+0x3b</c>, <c>+0x3e</c>). The storage hands out a good only while it is free.</summary>
    public OutstandingSlot SecondOutstanding { get; set; }

    /// <summary>
    /// Puts a good that was handed out in the first free outstanding slot (<c>0x42a217</c> to <c>0x42a24a</c>, and <c>0x4298a1</c> to <c>0x4298fb</c>
    /// for an emptied-out good, which has no destination). The caller hands out only while the
    /// second slot is free.
    /// </summary>
    internal void PutOutstanding(Good good, int? destination)
    {
        var slot = new OutstandingSlot { Good = good, Destination = destination };
        if (FirstOutstanding.IsFree)
        {
            FirstOutstanding = slot;
        }
        else
        {
            SecondOutstanding = slot;
        }
    }

    /// <summary>
    /// Takes the good of the first outstanding slot out and moves the second slot up (<c>0x438ea3</c> to <c>0x438ed7</c>): the second slot is free and
    /// keeps its destination.
    /// </summary>
    internal OutstandingSlot TakeOutstanding()
    {
        var taken = FirstOutstanding;
        FirstOutstanding = SecondOutstanding;
        SecondOutstanding = SecondOutstanding with { Good = Good.None };

        return taken;
    }

    /// <summary>
    /// The slot of the settler that waits in the storage's list for a job (word at 0x42 + 2 times the job), or null for none. The original's word
    /// names none with 0 (<see cref="Settlers.SettlerMovement.Occupant"/>).
    /// </summary>
    public int? Waiting(Job job) => _waiting.GetValueOrDefault(job);

    /// <summary>The storage's list of waiting settlers for a job is empty: it holds none of them (the word at 0x42 + 2 times the job names none).</summary>
    public void ClearWaiting(Job job) => Entry(job) = null;

    // The entry of a job in the storage's list of waiting settlers.
    internal ref int? Entry(Job job) => ref CollectionsMarshal.GetValueRefOrAddDefault(_waiting, job, out _);

    readonly Dictionary<Job, int?> _waiting = [];

    /// <summary>The storage's building and flag stand in the slots of their tables.</summary>
    public void Anchor(int buildingSlot, int flagSlot)
    {
        BuildingSlot = buildingSlot;
        FlagSlot = flagSlot;
    }

    /// <summary>The content catalog the stock is keyed by.</summary>
    public ContentCatalog Catalog { get; } = catalog;

    /// <summary>
    /// The goods in the storage: the count of each entry of the catalog, in the order of <see cref="ContentCatalog.Goods"/> (entry
    /// <c>i</c> of the catalog has the count <c>i</c>). Empty before the storage holds a stock.
    /// </summary>
    public IReadOnlyList<int> Stock { get; private set; } = [];

    /// <summary>The logs the storage holds.</summary>
    public int Logs => Count(Good.Log);

    /// <summary>The planks the storage holds.</summary>
    public int Planks => Count(Good.Plank);

    /// <summary>The stones the storage holds.</summary>
    public int Stones => Count(Good.Stone);

    /// <summary>The counts of the six food goods (<see cref="Good.Foods"/>) in the storage, in the order of the food readout.</summary>
    public IReadOnlyList<int> FoodCounts => [.. Good.Foods.Select(Count)];

    /// <summary>
    /// The count of a good in the storage; 0 for no good and before the storage holds a stock. Throws for a good the catalog lacks, naming it.
    /// </summary>
    public int Count(Good good) => PlaceOf(good) is { } place && place < Stock.Count ? Stock[place] : 0;

    /// <summary>
    /// The storage holds <paramref name="stock"/>: a count for each good it names and 0 for every other good of the catalog.
    /// Throws for a good the catalog lacks, naming it.
    /// </summary>
    public void Place(IReadOnlyDictionary<Good, int> stock)
    {
        var counts = new int[Catalog.Goods.Length];
        foreach (var (good, count) in stock)
        {
            counts[PlaceOf(good) ?? throw new ArgumentException("the start stock names no good")] = count;
        }

        Stock = counts;
    }

    /// <summary>The storage takes one good in, up to the 50000 its count holds.</summary>
    public void Add(Good good) => Change(good, 1);

    /// <summary>The storage takes <paramref name="count"/> goods of a kind in, up to the 50000 its count holds.</summary>
    public void Add(Good good, int count) => Change(good, count);

    /// <summary>The storage gives one good out of its stock; it tells whether the count held one.</summary>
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
