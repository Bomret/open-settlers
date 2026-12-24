using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Storage;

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
/// the first (<c>0x42a0ad</c> to <c>0x42a302</c>): the good of the step it holds most of (the first of equals), put in the first free
/// outstanding slot of the storage with the asking flag as its destination, the good's count falling by one, the site counting one more good
/// on its way, and the served request keeping no rank until the building pass gives it one again. The storage's keeper carries the good out
/// to the storage's flag (<see cref="CastleRoster"/>).
/// </summary>
/// <param name="tables">The rule tables: the order of the steps.</param>
/// <param name="storages">The storages the hand-out serves from, in slot order: the stock, the player, and the slot of the flag of each.</param>
/// <param name="flags">The flag table.</param>
/// <param name="roads">The roads between the flags.</param>
/// <param name="buildings">The building table: a served flag's building counts the good on its way.</param>
/// <param name="settlers">The settler table: the worker of a served building, which the direct path reads.</param>
/// <param name="goods">The goods on the flags: the put of an emptied-out good on the storage's flag.</param>
/// <param name="draws">The game's random generator: the draw of the order.</param>
/// <param name="history">The history the hand-out is recorded in (no rule reads it).</param>
public sealed class StorageDistribution(
    RuleTables tables,
    IEnumerable<StorageItem> storages,
    FlagTable flags,
    RoadNetwork roads,
    BuildingTable buildings,
    SettlerTable settlers,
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
                // A storage whose goods switch empties it out hands out in the listing itself, in slot order, and is no part of the race (0x429784 tests bit 1 of the item's byte 1).
                foreach (var storage in storages.Where(s => s.Player == player && s.GoodsSwitch == SwitchMode.EmptyOut))
                {
                    Evacuate(storage);
                }

                var listed = new List<(StorageItem Item, Good Good)>();
                foreach (var storage in storages)
                {
                    // The good of the step the storage holds most of (the first of equals); none where the stock holds none.
                    var good = step.Goods.MaxBy(storage.Count);
                    if (
                        storage.Player == player
                        && storage.GoodsSwitch != SwitchMode.EmptyOut
                        && storage.Count(good) > 0
                        && storage.SecondOutstanding.IsFree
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

    // The empty-out branch of the listing (0x429784 to 0x429901): the storage sends out one of the goods it holds, the one of the highest evacuation
    // rank (the player's order of the goods, 0x445643; a good of rank 0 stays), with no destination. The original scans the good numbers 25 down to 0 with a strict "greater", so on a tie the highest code wins; this scan takes the catalog's
    // first of equal ranks, and the ranks are all different (the History Edition's are 1 to 26 each once, the basic set's priorities are unique). Stand-in as
    // for the hand-out: the good is laid on the storage's flag at once where the flag holds an empty place (the original puts it in an outstanding
    // slot, +0x3a or +0x3b, and the goods settler carries it out later).
    void Evacuate(StorageItem storage)
    {
        Good? chosen = null;
        var best = 0;
        foreach (var entry in tables.Catalog.Goods)
        {
            var good = new Good { Name = entry.Name };
            if (storage.Count(good) > 0 && tables.EvacuationRank(good) is var rank && rank > best)
            {
                best = rank;
                chosen = good;
            }
        }

        if (chosen is not { } sent || flags[storage.FlagSlot].FirstEmptyPlace() is not (>= 0 and var place))
        {
            return;
        }

        storage.Take(sent);
        goods.LayGood(storage.FlagSlot, place, sent);
        history.RecordFlag(
            storage.FlagSlot,
            EventType.Handout,
            Cause.Goods,
            $"emptied out good {history.GoodText(sent)}"
        );
    }

    // The slot of the flag the direct path names as the destination: the program writes the constant 0x3c, the offset of the slot's destination in the
    // item, where the keeper's own turn writes the destination itself. The original's flag word is the engine's slot plus one.
    const int DirectDestination = 0x3c - 1;

    // The direct path of the hand-out (0x42a250 to 0x42a2e1), while no settler is leaving the storage: the settler the SERVED building names as its
    // worker takes the good of the first slot at once where he is a keeper in state 12. No game reaches it: a building that asks for goods has a
    // worker in another state or none, and none names the dummy in the original's settler slot 0.
    void TakeDirectly(StorageItem storage, int asking)
    {
        if (
            storage.LeavingCount == 0
            && buildings.OfFlag(asking) is { Worker: > 0 and var worker }
            && worker < settlers.Count
            && settlers[worker] is { Activity: BuiltCastle } keeper
        )
        {
            keeper.Activity = new StepsOutWithGood
            {
                Good = storage.TakeOutstanding().Good,
                Destination = DirectDestination,
            }.Carrying(keeper.Activity.Residue);
            history.RecordSettler(worker, EventType.KeeperTookGood, Cause.Goods);
        }
    }

    // 0x4299a5 to 0x42a0ad for the race, 0x42a0ad to 0x42a302 for the hand-outs.
    void Serve(List<(StorageItem Item, Good Good)> listed, DistributionStep step)
    {
        var asking = FlagRequestSearch.Race(
            flags,
            roads,
            listed.ConvertAll(entry => entry.Item.FlagSlot),
            step.Class,
            LowestRank
        );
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
            storage.PutOutstanding(good, asking[index]);
            TakeDirectly(storage, asking[index]);
            history.RecordFlag(
                storage.FlagSlot,
                EventType.Handout,
                Cause.Goods,
                $"{history.FlagId(asking[index])} good {history.GoodText(good)}"
            );
        }
    }
}
