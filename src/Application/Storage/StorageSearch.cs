using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Application.Storage;

/// <summary>
/// The search of the settlers' requests over the flags of a player's roads (<c>Building_RequestWorker</c> <c>0x42be63</c>, <c>Road_RequestCarrier</c>
/// <c>0x42b455</c>, <c>Storage_Pick</c> <c>0x45d09b</c>; <c>docs/rules/storehouse.md</c>, "The searches"): a breadth first search from one flag or two,
/// generation by generation, the directions of a flag from north (5) to east (0), that examines the flags of storages as it takes them off its
/// queue. It tests no player: the roads reach the flags of the player alone.
/// </summary>
/// <param name="flags">The flag table.</param>
/// <param name="roads">The roads between the flags.</param>
/// <param name="storages">The storage items: a storage flag is the flag of an item.</param>
sealed class StorageSearch(FlagTable flags, RoadNetwork roads, StorageTable storages)
{
    /// <summary>
    /// The generations a request goes on for after the first storage that can make its settler of one without a job (the player's word
    /// <c>+0x10a</c>, 7 from the player setup <c>0x42055e</c>), counting the generation of that storage: the request takes a storage that
    /// holds a settler of the job itself where one lies that near, else the first storage that can make him.
    /// </summary>
    public const int ContinuedGenerations = 7;

    /// <summary>
    /// The item of the storage whose flag the slot names: a flag a storage marks (<see cref="Flag.IsStorage"/>, bit 6 of the flag's byte
    /// <c>+0x42</c>, which the castle's placement and a storehouse's keeper set and a take-down clears) of an item that stands, null for any
    /// other flag. No switch clears the mark, so the requests find a storage that refuses settlers or empties them out.
    /// </summary>
    StorageItem? StorageAt(int flag) => flags[flag].IsStorage ? storages.OfFlag(flag) : null;

    /// <summary>
    /// The flags the roads reach from the <paramref name="starts"/> in the order the search takes them off its queue, each with its
    /// generation (the start flags are generation 0) and the index of the start it was reached from.
    /// </summary>
    /// <param name="starts">The flags the search starts at, queued in this order.</param>
    /// <param name="landOnly">Whether the search follows land roads only (a carrier's request does).</param>
    public IEnumerable<(int Flag, int Generation, int Origin)> Flags(IReadOnlyList<int> starts, bool landOnly)
    {
        var reached = new bool[flags.Count];
        var generation = new List<(int Flag, int Origin)>();
        for (var origin = 0; origin < starts.Count; origin++)
        {
            if (starts[origin] < 0)
            {
                continue;
            }

            // A flag that is two starts keeps the mark of the later one (0x42b455 writes the far end's mark over the road's own flag's).
            var at = generation.FindIndex(entry => entry.Flag == starts[origin]);
            if (at >= 0)
            {
                generation[at] = (starts[origin], origin);
            }
            else
            {
                reached[starts[origin]] = true;
                generation.Add((starts[origin], origin));
            }
        }

        for (var depth = 0; generation.Count > 0; depth++)
        {
            var next = new List<(int Flag, int Origin)>();
            foreach (var (flag, origin) in generation)
            {
                yield return (flag, depth, origin);
                for (var direction = 5; direction >= 0; direction--)
                {
                    if (
                        roads.RoadAt(flag, direction) is { } road
                        && !(landOnly && road.Water)
                        && RoadNetwork.FarEnd(road, flag, direction).Flag is var neighbour
                        && !reached[neighbour]
                    )
                    {
                        reached[neighbour] = true;
                        next.Add((neighbour, origin));
                    }
                }
            }

            generation = next;
        }
    }

    /// <summary>Whether the search from the <paramref name="starts"/> reaches the flag of a storage.</summary>
    public bool Reaches(IReadOnlyList<int> starts, bool landOnly) =>
        Flags(starts, landOnly).Any(reached => StorageAt(reached.Flag) is not null);

    /// <summary>
    /// The storage a request takes its settler from: the first storage in the search's order that <paramref name="holds"/> the settler, else
    /// the first that <paramref name="makes"/> one of a settler without a job, where the search went on for the generations
    /// <see cref="ContinuedGenerations"/> counts (a storage that holds the settler beats the maker where it lies that near). Null where no
    /// storage does either. The origin is the start the storage's flag was reached from.
    /// </summary>
    public (StorageItem Item, int Origin, bool Made)? Find(
        IReadOnlyList<int> starts,
        bool landOnly,
        Func<StorageItem, bool> holds,
        Func<StorageItem, bool> makes
    )
    {
        (StorageItem Item, int Origin, int Generation)? maker = null;
        foreach (var (flag, generation, origin) in Flags(starts, landOnly))
        {
            if (maker is { } found && generation - found.Generation >= ContinuedGenerations)
            {
                break;
            }

            if (StorageAt(flag) is not { } item)
            {
                continue;
            }

            if (holds(item))
            {
                return (item, origin, false);
            }

            if (maker is null && makes(item))
            {
                maker = (item, origin, generation);
            }
        }

        return maker is { } picked ? (picked.Item, picked.Origin, true) : null;
    }

    /// <summary>
    /// The walk home's pick (<c>Storage_Pick</c>, <c>0x45d09b</c>): the flag of the first storage the search from the flag takes off its queue
    /// (the flag itself where it is one), or -1 where no road leads to a storage. A storage whose flag takes no settlers
    /// (<see cref="Flag.AcceptsSettlers"/>, bit 7 of the flag's byte <c>+0x42</c>, which a refusing or emptying settlers switch clears) is no pick.
    /// </summary>
    public int Pick(int flag) =>
        Flags([flag], landOnly: false)
            .FirstOrDefault(
                reached => flags[reached.Flag].AcceptsSettlers && storages.OfFlag(reached.Flag) is not null,
                (Flag: -1, Generation: 0, Origin: 0)
            )
            .Flag;
}
