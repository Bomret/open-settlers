using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Domain.Transport;

/// <summary>
/// The finished roads of the player in the order they were built, and the questions the rules ask of them: the road that
/// leaves a flag in a direction, and the flag and direction at its far end.
/// </summary>
public sealed class RoadNetwork
{
    readonly List<Road> _roads = [];

    // The first road of the list at each side of a flag. The searches of a late game ask for it many thousand times a tick.
    readonly Dictionary<(int Flag, int Direction), Road> _bySide = [];

    /// <summary>A network with no road.</summary>
    public RoadNetwork() { }

    /// <summary>A network of the roads of <paramref name="state"/>, in their order.</summary>
    public RoadNetwork(ImmutableArray<Road> state)
    {
        foreach (var road in state)
        {
            Add(road);
        }
    }

    /// <summary>The whole state of the network as values: the roads in their order, each with its own copy of the directions.</summary>
    public ImmutableArray<Road> State() => [.. _roads.Select(road => road with { Directions = [.. road.Directions] })];

    /// <summary>The roads in the order they were built (a road that was split or joined takes the end of the list).</summary>
    public IReadOnlyList<Road> Roads => _roads;

    /// <summary>Adds a road at the end of the list.</summary>
    public void Add(Road road)
    {
        _roads.Add(road);
        foreach (var side in SidesOf(road))
        {
            _bySide.TryAdd(side, road);
        }
    }

    /// <summary>Removes a road.</summary>
    public void Remove(Road road)
    {
        _roads.Remove(road);
        foreach (var side in SidesOf(road))
        {
            _bySide.Remove(side);
            if (_roads.Find(other => SidesOf(other).Contains(side)) is { } next)
            {
                _bySide[side] = next;
            }
        }
    }

    /// <summary>The road that leaves a flag in a direction, or null.</summary>
    public Road? RoadAt(int flag, int direction) => _bySide.GetValueOrDefault((flag, direction));

    static IEnumerable<(int Flag, int Direction)> SidesOf(Road road) =>
        [(road.FromSlot, road.FromDirection), (road.ToSlot, road.ToDirection)];

    /// <summary>The flag at the other end of a road that leaves a flag in a direction, and the direction the road leaves it in.</summary>
    public static (int Flag, int Direction) FarEnd(Road road, int flag, int direction) =>
        road.FromSlot == flag && road.FromDirection == direction
            ? (road.ToSlot, road.ToDirection)
            : (road.FromSlot, road.FromDirection);

    /// <summary>The flag at the other end of the road that leaves a flag in a direction, or -1 where none does.</summary>
    public int FlagNeighbour(int flag, int direction) =>
        RoadAt(flag, direction) is { } road ? FarEnd(road, flag, direction).Flag : -1;

    /// <summary>
    /// The flag at the other end of the land road that leaves a flag in a direction, or -1 where none does. The searches of the settlers
    /// follow these alone (the land bits, byte <c>+4</c> of a flag's item): only a boatman crosses a water road.
    /// </summary>
    public int LandNeighbour(int flag, int direction) =>
        RoadAt(flag, direction) is { Water: false } road ? FarEnd(road, flag, direction).Flag : -1;

    /// <summary>
    /// The route search of the settlers' walk (<c>0x4398ea</c> with <c>0x42ca7a</c>) over the flags:
    /// the direction a settler at flag <paramref name="from"/> takes first to reach flag <paramref name="to"/>, or -1 where no
    /// land road joins them, in a table of <paramref name="flagCount"/> flags. The search runs breadth first from
    /// <paramref name="from"/>, tries the directions of a flag from north (5) to east (0), and hands each flag it reaches
    /// the first direction of the flag it came from; of several routes of the same number of flags it keeps the first one it
    /// reached.
    /// </summary>
    public int Route(int flagCount, int from, int to)
    {
        if (from < 0 || to < 0 || from >= flagCount || to >= flagCount || from == to)
        {
            return -1;
        }

        var reached = new bool[flagCount];
        var first = new int[flagCount];
        var queue = new Queue<int>();
        reached[from] = true;
        for (var direction = 5; direction >= 0; direction--)
        {
            var next = LandNeighbour(from, direction);
            if (next >= 0)
            {
                reached[next] = true;
                first[next] = direction;
                queue.Enqueue(next);
            }
        }

        while (queue.Count > 0)
        {
            var flag = queue.Dequeue();
            for (var direction = 5; direction >= 0; direction--)
            {
                var next = LandNeighbour(flag, direction);
                if (next >= 0 && !reached[next])
                {
                    reached[next] = true;
                    first[next] = first[flag];
                    queue.Enqueue(next);
                }
            }
        }

        return reached[to] ? first[to] : -1;
    }
}
