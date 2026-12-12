using System;
using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The census task (<c>0x474265</c>, <c>docs/rules/computer-executor.md</c>, "The census"): it counts the computer player's own buildings, waiting
/// settlers, and stock into its statistics (<see cref="OpponentFields.Ratios"/>, <see cref="OpponentFields.Waiting"/>, <see cref="OpponentFields.Stock"/>).
/// It reads the game and writes only the opponent's own state.
/// </summary>
/// <param name="players">The player blocks: the opponent state and the goods the castle's placement set aside.</param>
/// <param name="buildings">The building table.</param>
/// <param name="settlers">The settler table.</param>
/// <param name="storages">The storages: the player's castle holds the stock.</param>
/// <param name="catalog">The content catalog: the original's codes of the building types, jobs, and goods.</param>
public sealed class Census(
    PlayerBlocks players,
    BuildingTable buildings,
    SettlerTable settlers,
    StorageTable storages,
    ContentCatalog catalog
)
{
    // The kinds of fill a building type adds to a category: a count of a fill byte against a weight (the helpers 0x474790, 0x4747c2, 0x4747f4,
    // 0x474826). The low byte of the fill word is byte 8, the high byte byte 9.
    readonly record struct Share
    {
        /// <summary>The category the fill is added to.</summary>
        public int Category { get; init; }

        /// <summary>Whether the share counts the high fill byte (byte 9) instead of the low one (byte 8).</summary>
        public bool High { get; init; }

        /// <summary>The weight the category's weight grows by.</summary>
        public int Weight { get; init; }
    }

    static Share Fill(int category, bool high, int weight) =>
        new()
        {
            Category = category,
            High = high,
            Weight = weight,
        };

    // The categories of the building types 3 to 23 (the jump table at 0x47434a); the types not listed add to none.
    static readonly Share[][] Shares = Table();

    // Categories 19 and 20 are the building sites' (0x4744ca).
    const int SiteCategoryPlanks = 19;
    const int SiteCategoryStones = 20;
    const int Categories = 21;
    const int SiteType = 0x20;

    static Share[][] Table()
    {
        var table = new Share[32][];
        foreach (
            var (type, shares) in new (int, Share[])[]
            {
                (3, [Fill(0, false, 16)]),
                (5, [Fill(1, false, 16)]),
                (6, [Fill(2, false, 16)]),
                (7, [Fill(3, false, 16)]),
                (8, [Fill(4, false, 16)]),
                (11, [Fill(5, true, 4)]),
                (13, [Fill(7, false, 16)]),
                (14, [Fill(6, false, 16)]),
                (15, [Fill(8, false, 16)]),
                (16, [Fill(9, false, 16)]),
                (17, [Fill(10, true, 16)]),
                (18, [Fill(15, false, 16), Fill(16, true, 16)]),
                (19, [Fill(11, false, 16), Fill(12, true, 16)]),
                (20, [Fill(14, false, 16), Fill(13, true, 16)]),
                (21, [Fill(5, true, 8)]),
                (22, [Fill(5, true, 16)]),
                (23, [Fill(17, false, 16), Fill(18, true, 16)]),
            }
        )
        {
            table[type] = shares;
        }

        return table;
    }

    /// <summary>Runs the census for a computer player.</summary>
    public void Run(int player)
    {
        var fields = players.FieldsOf(player)!;
        CountBuildings(player, fields);
        CountSettlers(player, fields);
        CountStock(player, fields);
    }

    // A fill byte's count (0x474790): the low nibble and twice the high nibble.
    static int Count(int fill) => (fill & 0xf) + ((fill & 0xf0) >> 3);

    void CountBuildings(int player, OpponentFields fields)
    {
        // 0x4742b2: a table without a building skips the walk and the ratios, which keep their words.
        if (buildings.Count == 0)
        {
            return;
        }

        var counts = new ushort[Categories];
        var weights = new ushort[Categories];
        for (var slot = 0; slot < buildings.Count; slot++)
        {
            var building = buildings[slot];
            if (
                building.IsFree
                || building.Player != player
                || catalog.EntryOf(building.Type)?.OriginalCode is not { } code
            )
            {
                continue;
            }

            // The original's bytes 8 and 9 of the item (BuildingEncoder.Fill): the fill counters and, in a military building, the knights.
            var low = (building.FillLow + building.KnightsComing + (building.Knights.Count << 4)) & 0xff;
            var high = building.FillHigh & 0xff;
            if (building.Constructing)
            {
                // 0x4744ca: a building site (the type word carries 0x20) counts its two fill bytes against twice the planks and the stones it needs.
                var site = building.Site;
                Add(counts, weights, SiteCategoryPlanks, Count(low), (byte)(2 * (site?.Planks ?? 0)));
                Add(counts, weights, SiteCategoryStones, Count(high), (byte)(2 * (site?.Stones ?? 0)));
                continue;
            }

            foreach (var share in Shares[code & (SiteType - 1)] ?? [])
            {
                Add(counts, weights, share.Category, Count(share.High ? high : low), share.Weight);
            }
        }

        for (var category = 0; category < Categories; category++)
        {
            fields.Ratios[category] = Ratio(counts[category], weights[category]);
        }
    }

    static void Add(ushort[] counts, ushort[] weights, int category, int count, int weight)
    {
        counts[category] += (ushort)count;
        weights[category] += (ushort)weight;
    }

    // 0x474922 to 0x474965: the fraction count / weight of 65536, 0xffff where they are equal. **Stand-in:** the original's 16-bit division faults
    // where the count exceeds the weight, so the engine stores 0xffff there too.
    static ushort Ratio(int count, int weight) =>
        count >= weight ? ushort.MaxValue : (ushort)(((long)count << 16) / weight);

    // 0x474979: the settlers of the player that wait in a storage (state 1), by job. A job number above 26 lies past the array and the census
    // clears that part again.
    void CountSettlers(int player, OpponentFields fields)
    {
        Array.Clear(fields.Waiting);
        for (var slot = 0; slot < settlers.Count; slot++)
        {
            var settler = settlers[slot];
            if (
                settler.Player == player
                && settler.Activity is WaitsInCastle
                && settler.Job.OriginalCode is { } code
                && code < fields.Waiting.Length
            )
            {
                fields.Waiting[code]++;
            }
        }
    }

    // 0x474a71: the stock of each entry of the player's storage item (entry e is the good with the code e + 1), a count that carries out of the
    // word staying 0xffff; and the oddity that adds the planks and stones set aside to two words past the arrays.
    void CountStock(int player, OpponentFields fields)
    {
        Array.Clear(fields.Stock);
        var storage = storages.Of(player);
        foreach (var entry in catalog.Goods)
        {
            if (entry.OriginalCode is >= 1 and var code && code <= fields.Stock.Length)
            {
                var sum = fields.Stock[code - 1] + storage.Count(new Good { Name = entry.Name });
                fields.Stock[code - 1] = (ushort)Math.Min(sum, ushort.MaxValue);
            }
        }

        var owed = players.Emergency(player);
        fields.PlankSum = (ushort)(fields.PlankSum + owed.OwedPlanks);
        fields.StoneSum = (ushort)(fields.StoneSum + owed.OwedStones);
    }
}
