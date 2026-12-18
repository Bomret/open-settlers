using System;
using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The storages' hand-out of their goods to the requests of building sites and every other request: the part of the phase routine
/// (<c>0x42965c</c>, run at the last phase of each phase cycle) that serves the requests of the flags from the stock of the storages
/// (<c>docs/rules/construction-materials.md</c>, <c>docs/rules/storehouse.md</c>).
/// Each cycle the routine draws once from the random generator (the draw taken to 0 to 7 picks the order of the steps, the program's
/// three tables). For each step and each player, from player 3 down to player 0, it lists the player's storages whose stock holds the
/// step's good and whose second outstanding slot is free (<c>0x4296ea</c> to <c>0x4299a5</c>). It then races them: one search from the
/// flags of all of them at once, level by level over the roads that hold a carrier, each flag reached labelled with the storage whose
/// search reached it first, looks for the flag whose request of the step's class ranks highest above 15. Each storage keeps the best
/// rank its own flags found, and after each level that reached a new flag the best ranks of all storages grow by a quarter and one, so
/// a nearer request has a lead over a farther one; a storage whose best rank has reached 255 searches no further
/// (<c>0x4299a5</c> to <c>0x42a0ad</c>). Each storage that found a request then hands one good, from the last listed storage down to
/// the first (<c>0x42a0ad</c> to <c>0x42a302</c>): the good of the step it holds most of (the first of equals), laid on the storage's own
/// flag with the destination, the good's count falling by one, the site counting one more good on its way, and the served request
/// keeping no rank until the building pass gives it one again.
/// <para>
/// **Stand-in:** the original puts the good in a slot of the storage item, and the storage's first settler, when no settler is leaving
/// the storage, carries it out and lays it on the storage's flag (the settler's states 12 and 11, about 130 passes after the hand-out
/// in the emulator's games); the engine lays it on the storage's flag at once, on its first empty place, and lists no storage whose
/// flag holds no empty place. The original's two outstanding slots, which hold a storage out of the listing after two hand-outs, are not
/// kept. Upgrade path: the settler's states.
/// </para>
/// </summary>
/// <param name="tables">The rule tables: the order of the steps.</param>
/// <param name="storages">The storages the hand-out serves from, in slot order: the stock, the player, and the slot of the flag of each.</param>
/// <param name="flags">The flag table.</param>
/// <param name="roads">The roads between the flags.</param>
/// <param name="buildings">The building table: a served flag's building counts the good on its way.</param>
/// <param name="goods">The goods on the flags: the put of the good on the storage's flag.</param>
/// <param name="draws">The game's random generator: the draw of the order.</param>
/// <param name="history">The history the hand-out is recorded in (no rule reads it).</param>
public sealed class StorageDistribution(
    RuleTables tables,
    IEnumerable<StorageItem> storages,
    FlagTable flags,
    RoadNetwork roads,
    BuildingTable buildings,
    GoodsTransport goods,
    IRandomDraws draws,
    GameHistory history
)
{
    // The lowest rank a request serves above (0x42965c compares 0xf below the rank).
    const int LowestRank = 0xf;

    /// <summary>
    /// Runs the routine of one phase cycle: the draw, then each step of the drawn order in turn, for each player from 3 down to 0
    /// (<c>0x42965c</c> counts the player down). A storage serves the flags of its own player only: the roads join the flags of one player.
    /// </summary>
    public void Run()
    {
        var order = tables.DistributionOrder(draws.Draw());
        if (flags.Count == 0)
        {
            return;
        }

        foreach (var step in order)
        {
            for (var player = Territory.Players - 1; player >= 0; player--)
            {
                var listed = new List<(StorageItem Item, Good Good)>();
                foreach (var storage in storages)
                {
                    // The good of the step the storage holds most of (the first of equals); none where the stock holds none.
                    var good = step.Goods.MaxBy(storage.Count);
                    if (
                        storage.Player == player
                        && storage.FlagSlot >= 0
                        && storage.Count(good) > 0
                        && flags[storage.FlagSlot].FirstEmptyPlace() >= 0
                    )
                    {
                        listed.Add((storage, good));
                    }
                }

                if (listed.Count > 0)
                {
                    Serve(listed, step);
                }
            }
        }
    }

    // 0x4299a5 to 0x42a0ad for the race, 0x42a0ad to 0x42a302 for the hand-outs.
    void Serve(List<(StorageItem Item, Good Good)> listed, DistributionStep step)
    {
        var asking = Race(listed.ConvertAll(entry => entry.Item.FlagSlot), step.Class);
        for (var index = listed.Count - 1; index >= 0; index--)
        {
            if (asking[index] < 0)
            {
                continue;
            }

            var (storage, good) = listed[index];
            var word = step.Class.Word;
            flags[asking[index]].RankRequest(word, 0);
            var counter = tables.FillCounterOf(good);
            if (counter != FillCounter.None && buildings.OfFlag(asking[index]) is { } building)
            {
                building.SetFill(counter, building.FillOf(counter) + 1);
            }

            storage.Take(good);
            var place = flags[storage.FlagSlot].FirstEmptyPlace();
            goods.LayGood(storage.FlagSlot, place, good, destination: asking[index]);
            history.RecordFlag(
                storage.FlagSlot,
                EventType.Handout,
                Cause.Goods,
                $"{history.FlagId(asking[index])} good {history.GoodText(good)}"
            );
        }
    }

    // The flag each storage's search found (-1 for none), the searches running side by side from the storages' flags (0x4299a5 to 0x42a0ad).
    int[] Race(List<int> starts, GoodClass goodClass)
    {
        var best = new int[starts.Count];
        var found = new int[starts.Count];
        Array.Fill(found, -1);
        var origin = new int[flags.Count];
        Array.Fill(origin, -1);
        var level = new List<int>();
        for (var index = 0; index < starts.Count; index++)
        {
            origin[starts[index]] = index;
            level.Add(starts[index]);
        }

        while (true)
        {
            var next = new List<int>();
            foreach (var current in level)
            {
                var owner = origin[current];
                if (best[owner] == 0xff)
                {
                    continue;
                }

                for (var direction = 5; direction >= 0; direction--)
                {
                    if (
                        !flags[current].Side(direction).HoldsCarrier
                        || roads.FlagNeighbour(current, direction) is not (>= 0 and var other)
                        || origin[other] >= 0
                    )
                    {
                        continue;
                    }

                    origin[other] = owner;
                    next.Add(other);
                    var request = flags[other].RequestOf(goodClass.Word);
                    if (request.Asks == goodClass && request.Rank > LowestRank && best[owner] < request.Rank)
                    {
                        best[owner] = request.Rank;
                        found[owner] = other;
                    }
                }
            }

            if (next.Count == 0)
            {
                return found;
            }

            level = next;
            for (var index = 0; index < best.Length; index++)
            {
                if (best[index] != 0)
                {
                    best[index] = Math.Min(best[index] + (best[index] >> 2) + 1, 0xff);
                }
            }
        }
    }
}
