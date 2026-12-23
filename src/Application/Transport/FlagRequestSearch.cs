using System.Collections.Generic;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Transport;

/// <summary>
/// The search of the flag whose request ranks highest, shared by the good that looks for a request (<c>0x4644ab</c> to <c>0x464a3f</c>)
/// and the storage's hand-out (<c>0x429a05</c> to <c>0x42a0ad</c>), <c>docs/rules/construction-materials.md</c>: from a flag, level by
/// level over the roads that hold a carrier (the directions from north to east), for the flag whose request word asks for the class
/// with a rank above a floor and above the best so far. After each level the best rank grows by a quarter and one (<c>0x464906</c>),
/// and the search ends where that carries out of the byte or no flag is left, so a farther request must rank above what the nearer has
/// grown to.
/// </summary>
static class FlagRequestSearch
{
    /// <summary>Finds the flag; -1 where no flag asks for the class with a rank above <paramref name="floor"/>.</summary>
    public static int Find(FlagTable flags, RoadNetwork roads, int start, GoodClass goodClass, int floor) =>
        Race(flags, roads, [start], goodClass, floor)[0];

    /// <summary>
    /// The searches of several starts running side by side (<c>0x4299a5</c> to <c>0x42a0ad</c>): each flag reached belongs to the start
    /// whose search reached it first, within a level the earlier start's flags first. Returns the flag each start found (-1 for none).
    /// A start whose best rank has reached 255 searches no further.
    /// </summary>
    public static int[] Race(FlagTable flags, RoadNetwork roads, List<int> starts, GoodClass goodClass, int floor)
    {
        var best = new int[starts.Count];
        var found = new int[starts.Count];
        System.Array.Fill(found, -1);
        var origin = new int[flags.Count];
        System.Array.Fill(origin, -1);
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
                    if (request.Asks == goodClass && request.Rank > floor && best[owner] < request.Rank)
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
                    best[index] = System.Math.Min(best[index] + (best[index] >> 2) + 1, 0xff);
                }
            }
        }
    }
}
