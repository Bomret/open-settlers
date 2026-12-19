using System;
using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The storehouse's handler of the computer opponent's building review (<c>0x46b231</c>, <c>docs/rules/computer-building-review.md</c>, "The
/// storehouse"): a storehouse with its worker inside sets its two storage switches from what it holds. It looks for the first occupied military
/// building of the player among the spiral entries 7 to 264 round the storehouse, and the building's enemy distance picks the row of the
/// thresholds (<c>0x46b681</c>). The weighted sum of the storehouse's goods sets the goods switch against the first two words of the row; the
/// settlers without a job set the settlers switch against the last two. A storehouse above its first threshold that has another storage to
/// send to empties out, which each costs 100 of the review's budget (a search for that storage) and adds to the player's word <c>+0x1b2</c>
/// (<see cref="ComputerCountdowns.Second"/>) while it is below <c>0x2710</c>.
/// </summary>
public sealed class StorehouseReview
{
    readonly PlayerBlocks _players;
    readonly IReadOnlyList<Building> _buildings;
    readonly Map _map;
    readonly StorageTable _storages;
    readonly FlagTable _flags;
    readonly Func<int, int> _goodsSearch;
    readonly Func<int, int> _pick;
    readonly ContentCatalog _catalog;
    readonly OpponentNumbering _numbering;

    /// <summary>Builds the handler over the game's tables, running the searches the original runs.</summary>
    /// <param name="players">The player blocks: the word <c>+0x1b2</c>.</param>
    /// <param name="buildings">The building table.</param>
    /// <param name="map">The map the search for the military building reads.</param>
    /// <param name="storages">The storage items.</param>
    /// <param name="flags">The flag table: a storage's flag carries its switches.</param>
    /// <param name="goods">The goods transport, whose flag search for a storage the goods part runs (<c>Flag_StorageSearch</c>, <c>0x45d3ea</c>).</param>
    /// <param name="roads">The roads between the flags, which the settlers' pick of a storage searches (<c>Storage_Pick</c>, <c>0x45d09b</c>).</param>
    /// <param name="catalog">The content catalog: which building types are storages and the goods the weights go by.</param>
    /// <param name="numbering">The numbers the opponent's counters go by: a good's number gives its weight, a building type's number whether it is military.</param>
    public StorehouseReview(
        PlayerBlocks players,
        IReadOnlyList<Building> buildings,
        Map map,
        StorageTable storages,
        FlagTable flags,
        GoodsTransport goods,
        RoadNetwork roads,
        ContentCatalog catalog,
        OpponentNumbering numbering
    )
        : this(
            players,
            buildings,
            map,
            storages,
            flags,
            goods.FlagStorageSearch,
            new StorageSearch(flags, roads, storages).Pick,
            catalog,
            numbering
        ) { }

    // The searches are the two parameters that answer a flag with the flag of another storage, or -1: a test gives them the answers of a recording.
    internal StorehouseReview(
        PlayerBlocks players,
        IReadOnlyList<Building> buildings,
        Map map,
        StorageTable storages,
        FlagTable flags,
        Func<int, int> goodsSearch,
        Func<int, int> pick,
        ContentCatalog catalog,
        OpponentNumbering numbering
    )
    {
        _players = players;
        _buildings = buildings;
        _map = map;
        _storages = storages;
        _flags = flags;
        _goodsSearch = goodsSearch;
        _pick = pick;
        _catalog = catalog;
        _numbering = numbering;
    }

    // The price of a search for another storage (0x46b54a, 0x46b731), and of the handler's exit (0x46b8bc, 0x46b8f5).
    const int SearchPrice = 100;
    const int ExitPrice = 10;

    // The spiral entries 7 to 264 (0x46b26c: the table's pointer plus 0x1c, 258 turns of the loop).
    const int FirstEntry = 7;
    const int LastEntry = 264;

    // The limit of the player's word +0x1b2 below which an emptying out adds to it (0x46b5a7, 0x46b78e), and the two sums it adds.
    const int CountdownLimit = 0x2710;
    const int GoodsEmptying = 0x2328;
    const int SettlersEmptying = 0xbb8;

    // The four rows of 0x46b681 by the military building's enemy distance: goods emptied out from, goods refused from, settlers emptied out from (or
    // refused from where no other storage is reached), settlers accepted below.
    static readonly (int GoodsEmpty, int GoodsRefuse, int SettlersAbove, int SettlersBelow)[] Rows =
    [
        (15000, 10000, 200, 100),
        (4000, 3000, 200, 100),
        (1000, 600, 200, 100),
        (500, 0, 0, 0),
    ];

    /// <summary>Whether the review's handler of the storehouse judges a building of <paramref name="type"/>: a storage that is not the castle.</summary>
    public bool Handles(BuildingType type) =>
        type != BuildingType.Castle && _catalog.EntryOf(type) is { IsStorage: true };

    /// <summary>Reviews the storehouse in <paramref name="slot"/> of the player and returns the price the review takes off its budget.</summary>
    public int Run(int player, Building storehouse, int slot)
    {
        // Only a storehouse with its worker inside is handled (0x46b231); any other returns with no price.
        if (!storehouse.WorkerInside)
        {
            return 0;
        }

        if (_storages.OfBuilding(slot) is { } item && PostOf(player, storehouse) is { } post)
        {
            return Judge(player, item, Rows[post.EnemyDistance & 3]) + ExitPrice;
        }

        return ExitPrice;
    }

    // The first occupied military building of the player in the spiral's order (0x46b2c7 to 0x46b3a2): the node holds an object of a building (the
    // codes 2 to 4), and its link names a finished building of the player of one of the military types.
    Building? PostOf(int player, Building storehouse)
    {
        for (var entry = FirstEntry; entry <= LastEntry; entry++)
        {
            var (dx, dy) = Spiral.ReviewOffsets[entry];
            var node = _map.At(storehouse.X + dx, storehouse.Y + dy);
            if (
                node.Object.Kind is not (MapObjectKind.Hut or MapObjectKind.LargeHut or MapObjectKind.Castle)
                || node.LinkedSlot >= _buildings.Count
                || _buildings[node.LinkedSlot] is not { IsFree: false, Constructing: false } building
                || building.Player != player
                || !_numbering.IsMilitary(building.Type)
                // The occupied bit (bit 4 of byte 5, tested by bt at 0x46b349 whatever the type) is Occupied for a hut or a tower and AtWork for a castle.
                || !(building.Occupied || building.AtWork)
            )
            {
                continue;
            }

            return building;
        }

        return null;
    }

    // The two parts of the handler; returns the searches' price.
    int Judge(int player, StorageItem item, (int GoodsEmpty, int GoodsRefuse, int SettlersAbove, int SettlersBelow) row)
    {
        var flag = _flags[item.FlagSlot];
        var countdowns = _players.Countdowns(player);
        var price = 0;

        var weight = Weight(item);
        if (weight >= row.GoodsEmpty)
        {
            price += SearchPrice;
            if (_goodsSearch(item.FlagSlot) < 0)
            {
                SetGoods(item, flag, SwitchMode.Accept);
            }
            else if (item.GoodsSwitch != SwitchMode.EmptyOut && countdowns.Second >= CountdownLimit)
            {
                SetGoods(item, flag, SwitchMode.Refuse);
            }
            else
            {
                if (item.GoodsSwitch != SwitchMode.EmptyOut)
                {
                    countdowns.Second += GoodsEmptying;
                }

                SetGoods(item, flag, SwitchMode.EmptyOut);
            }
        }
        else
        {
            SetGoods(item, flag, weight >= row.GoodsRefuse ? SwitchMode.Refuse : SwitchMode.Accept);
        }

        if (item.JoblessCount >= row.SettlersAbove)
        {
            price += SearchPrice;
            if (_pick(item.FlagSlot) < 0)
            {
                SetSettlers(item, flag, SwitchMode.Accept);
            }
            else if (item.SettlersSwitch != SwitchMode.EmptyOut && countdowns.Second >= CountdownLimit)
            {
                SetSettlers(item, flag, SwitchMode.Refuse);
            }
            else
            {
                if (item.SettlersSwitch != SwitchMode.EmptyOut)
                {
                    countdowns.Second += SettlersEmptying;
                }

                SetSettlers(item, flag, SwitchMode.EmptyOut);
            }
        }
        else
        {
            SetSettlers(item, flag, item.JoblessCount < row.SettlersBelow ? SwitchMode.Accept : SwitchMode.Refuse);
        }

        return price;
    }

    static void SetGoods(StorageItem item, Flag flag, SwitchMode mode)
    {
        item.GoodsSwitch = mode;
        flag.AcceptsGoods = mode == SwitchMode.Accept;
    }

    static void SetSettlers(StorageItem item, Flag flag, SwitchMode mode)
    {
        item.SettlersSwitch = mode;
        flag.AcceptsSettlers = mode == SwitchMode.Accept;
    }

    // The sum the goods part tests (0x46b3e1 to 0x46b52f): the item's stock words of the goods numbered 9 to 26, each weighted by how many times the
    // routine doubles the running sum after it adds it (the word of the good numbered n is the item's word at 6 + 2 (n - 1)), a sum that leaves
    // the 16-bit word being 0xffff. The weights are 4 for the goods 9 and 10, 8 for 11 to 13, 16 for 16 to 24, 32 for 14, 25, and 26, and 64 for the good 15.
    int Weight(StorageItem item)
    {
        long sum = 0;
        foreach (var entry in _catalog.Goods)
        {
            if (_numbering.OfGood(entry.Name) is { } number)
            {
                sum += (long)WeightOf(number) * item.Count(new Good { Name = entry.Name });
            }
        }

        return (int)Math.Min(sum, ushort.MaxValue);
    }

    static int WeightOf(int number) =>
        number switch
        {
            9 or 10 => 4,
            >= 11 and <= 13 => 8,
            >= 16 and <= 24 => 16,
            15 => 64,
            14 or 25 or 26 => 32,
            _ => 0,
        };
}
