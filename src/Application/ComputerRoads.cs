using System;
using System.Collections.Generic;
using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>A road the computer player's search chose: the flag node it starts at, its directions, and where it ends.</summary>
public sealed record RoadPlan
{
    /// <summary>The column of the start flag's node.</summary>
    public required int FromX { get; init; }

    /// <summary>The row of the start flag's node.</summary>
    public required int FromY { get; init; }

    /// <summary>The directions, 0 east, 1 south-east, 2 south, 3 west, 4 north-west, 5 north.</summary>
    public required IReadOnlyList<int> Directions { get; init; }

    /// <summary>The column of the end node.</summary>
    public required int EndX { get; init; }

    /// <summary>The row of the end node.</summary>
    public required int EndY { get; init; }

    /// <summary>True where the road ends on a node that gets a flag first (a candidate site); false where a flag stands.</summary>
    public required bool EndsAtNewFlag { get; init; }

    /// <summary>The cost the search gave the road.</summary>
    public required int Score { get; init; }
}

/// <summary>
/// The words of the player block that steer the computer player's road search (<c>docs/rules/computer-roads.md</c>) and that
/// the search updates: the flag mode (<c>+0x1a4</c>), the cost limit for each step (<c>+0x19c</c>), the cost threshold
/// (<c>+0x1ba</c>), the limit the first road installs (<c>+0x1a8</c>), and bit 4 of byte <c>+3</c>.
/// </summary>
public sealed class RoadSearchSettings
{
    /// <summary>The flag mode: 0 or more makes every flag a target, -1 and -2 leave out the flags of <see cref="Stamped"/>.</summary>
    public int Mode { get; set; }

    /// <summary>The cost limit for each step of a road; 0 for none.</summary>
    public int Limit { get; set; }

    /// <summary>The cost a road must stay under; 0 for none.</summary>
    public int Threshold { get; set; }

    /// <summary>The limit the first road installs where <see cref="Limit"/> is 0.</summary>
    public int Refill { get; set; } = 12;

    /// <summary>Bit 4 of the player's byte 3: the search takes free nodes as sites for a flag, not nodes on roads.</summary>
    public bool FreeSites { get; set; }

    /// <summary>The nodes of the flags the flag search stamped in its generation (<see cref="RoadSearchSettings.Mode"/> -1 and -2).</summary>
    public IReadOnlySet<(int X, int Y)> Stamped { get; set; } = new HashSet<(int, int)>();

    /// <summary>The stamped flags whose byte 2 is not 0: they stay targets in mode -2.</summary>
    public IReadOnlySet<(int X, int Y)> Far { get; set; } = new HashSet<(int, int)>();

    /// <summary>The word <c>+0x19e</c>: 0xffff while the search built no road, 0 once one was built.</summary>
    public int Result { get; set; } = 0xffff;
}

/// <summary>
/// The computer player's road search (<c>0x46e00b</c>), its node judgment (<c>0x470032</c>), and the checks of its commit
/// (<c>0x46f7cb</c>), over the typed map (<c>docs/rules/computer-roads.md</c>). The search works on a grid of 19 by 19 nodes
/// around the start node and finds the cheapest paths of up to 21 steps to the flags and the sites it marked. The commit's
/// own writes are not made here: <see cref="Run"/> hands each accepted road to the caller, who sends it as the commands
/// <see cref="CommandKind.PlaceFlag"/> and <see cref="CommandKind.BuildRoad"/> (ADR 0024).
/// </summary>
public sealed class ComputerRoads(
    RuleTables tables,
    Map map,
    IReadOnlyList<Building> buildings,
    RoadNetwork network,
    FlagTable flags
)
{
    const int Side = 19;
    const int Cells = Side * Side;
    const int Centre = 180;
    const byte Unset = 0xff;
    const byte Blocked = 0x7f;

    // The step of each cell index for the directions 0 to 5 (east, south-east, south, west, north-west, north).
    static readonly int[] CellSteps = [1, 20, 19, -1, -20, -19];

    // The cells next to a cell that the node judgment reads: west, north, north-west, east, south, south-east.
    static readonly int[] Around = [-1, -19, -20, 1, 19, 20];

    // The cost the avoidance of a farm and of a forester's hut adds around it, row by row (0x46f6f1, 0x46f722).
    static readonly byte[] FarmAvoidance =
    [
        7,
        7,
        7,
        7,
        0,
        0,
        0,
        7,
        8,
        8,
        8,
        7,
        0,
        0,
        7,
        8,
        9,
        9,
        8,
        7,
        0,
        7,
        8,
        9,
        9,
        9,
        8,
        7,
        0,
        7,
        8,
        9,
        9,
        8,
        7,
        0,
        0,
        7,
        8,
        8,
        8,
        7,
        0,
        0,
        0,
        7,
        7,
        7,
        7,
    ];

    static readonly byte[] ForesterAvoidance =
    [
        4,
        4,
        4,
        4,
        4,
        4,
        4,
        0,
        0,
        0,
        0,
        0,
        0,
        4,
        5,
        5,
        5,
        5,
        5,
        5,
        4,
        0,
        0,
        0,
        0,
        0,
        4,
        5,
        6,
        6,
        6,
        6,
        6,
        5,
        4,
        0,
        0,
        0,
        0,
        4,
        5,
        6,
        7,
        7,
        7,
        7,
        6,
        5,
        4,
        0,
        0,
        0,
        4,
        5,
        6,
        7,
        8,
        8,
        8,
        7,
        6,
        5,
        4,
        0,
        0,
        4,
        5,
        6,
        7,
        8,
        9,
        9,
        8,
        7,
        6,
        5,
        4,
        0,
        4,
        5,
        6,
        7,
        8,
        9,
        9,
        9,
        8,
        7,
        6,
        5,
        4,
        0,
        4,
        5,
        6,
        7,
        8,
        9,
        9,
        8,
        7,
        6,
        5,
        4,
        0,
        0,
        4,
        5,
        6,
        7,
        8,
        8,
        8,
        7,
        6,
        5,
        4,
        0,
        0,
        0,
        4,
        5,
        6,
        7,
        7,
        7,
        7,
        6,
        5,
        4,
        0,
        0,
        0,
        0,
        4,
        5,
        6,
        6,
        6,
        6,
        6,
        5,
        4,
        0,
        0,
        0,
        0,
        0,
        4,
        5,
        5,
        5,
        5,
        5,
        5,
        4,
        0,
        0,
        0,
        0,
        0,
        0,
        4,
        4,
        4,
        4,
        4,
        4,
        4,
    ];

    /// <summary>One target the search reached: its cost, whether it is a site, and the path.</summary>
    public sealed record Candidate
    {
        /// <summary>The cost; a site's cost is raised by half.</summary>
        public required int Score { get; init; }

        /// <summary>True for a free node that would get a flag; false for a flag.</summary>
        public required bool IsSite { get; init; }

        /// <summary>The directions of the path from the start.</summary>
        public required IReadOnlyList<int> Directions { get; init; }
    }

    /// <summary>
    /// The targets the search finds from the node for the player, in the order of the original's list (by target number).
    /// Nothing changes in the map.
    /// </summary>
    public IReadOnlyList<Candidate> Candidates(int player, int x, int y, RoadSearchSettings settings)
    {
        var grid = new byte[Cells];
        Array.Fill(grid, Unset);
        grid[Centre] = 0;
        var flagTargets = 0x40;
        var siteTargets = 0x50;

        // The rings of nodes around the start, 6 * (r + 1) nodes each, walked from the east with the sides
        // south, west, north-west, north, east, south-east.
        var cell = Centre;
        int[] sides = [2, 3, 4, 5, 0, 1];
        for (var ring = 0; ring < 8; ring++)
        {
            var progress = false;
            cell += CellSteps[0];
            foreach (var side in sides)
            {
                for (var i = 0; i <= ring; i++)
                {
                    progress |= JudgeRing(grid, cell, ring);
                    cell += CellSteps[side];
                }
            }

            if (!progress)
            {
                break;
            }
        }

        grid[Centre] = Blocked;
        foreach (var next in new[] { Centre + 1, Centre + 20, Centre + 19, Centre - 1, Centre - 20, Centre - 19 })
        {
            if (grid[next] < 0x80)
            {
                grid[next] = (byte)Math.Min(0x3f, grid[next] + 0x1e);
            }
        }

        AvoidFieldsAndForests(grid, player, x, y);
        return Paths(grid, x, y);

        bool JudgeRing(byte[] cells, int c, int ring) =>
            JudgeNode(cells, c, ring, player, x, y, settings, ref flagTargets, ref siteTargets);
    }

    /// <summary>
    /// The flag search (<c>0x46a599</c>) for the flag on the node: a flag with all six roads does nothing. Otherwise it
    /// stamps the flags the roads reach, and where a storage's flag lies within three layers it sets the flag mode -2, the
    /// threshold 100, and the limit 20, else the mode -1 with both 0; then it runs the road search from the flag.
    /// </summary>
    /// <param name="player">The computer player.</param>
    /// <param name="x">The column of the flag's node.</param>
    /// <param name="y">The row of the flag's node.</param>
    /// <param name="isStorageFlag">Tells whether the flag of a slot is a storage's (the flag item's request class has bit 6).</param>
    /// <param name="send">Sends a road, as for <see cref="Run"/>.</param>
    /// <returns>The settings the road search ran with, whose <see cref="RoadSearchSettings.Stamped"/> holds the stamped flags.</returns>
    public RoadSearchSettings? ConnectFlag(
        int player,
        int x,
        int y,
        Func<int, bool> isStorageFlag,
        Func<RoadPlan, bool> send
    )
    {
        var start = flags.SlotAt(x, y);
        var roads = 0;
        for (var d = 0; d < Direction.Count; d++)
        {
            roads += network.RoadAt(start, d) is null ? 0 : 1;
        }

        if (roads == Direction.Count)
        {
            return null;
        }

        var stamped = new HashSet<int>();
        var far = new HashSet<int>();
        var found = false;
        var layers = 2;
        var label = 0;
        var current = new List<int> { start };
        while (true)
        {
            var next = new List<int>();
            foreach (var slot in current)
            {
                if (label != 0)
                {
                    far.Add(slot);
                }

                for (var d = Direction.Count - 1; d >= 0; d--)
                {
                    var neighbour = network.FlagNeighbour(slot, d);
                    if (neighbour >= 0 && stamped.Add(neighbour))
                    {
                        found |= isStorageFlag(neighbour);
                        next.Add(neighbour);
                    }
                }
            }

            if (--layers < 0)
            {
                label = 0xff;
                if (found)
                {
                    break;
                }
            }

            if (next.Count == 0)
            {
                break;
            }

            current = next;
        }

        RoadSearchSettings settings = found
            ? new()
            {
                Mode = -2,
                Threshold = 100,
                Limit = 20,
                Result = 0,
            }
            : new() { Mode = -1 };
        settings.Stamped = Nodes(stamped);
        settings.Far = Nodes(far);
        Run(player, x, y, settings, send);
        return settings;

        HashSet<(int X, int Y)> Nodes(HashSet<int> slots)
        {
            var nodes = new HashSet<(int, int)>();
            foreach (var slot in slots)
            {
                nodes.Add((flags[slot].X & (map.Size.Width - 1), flags[slot].Y & (map.Size.Height - 1)));
            }

            return nodes;
        }
    }

    /// <summary>
    /// Runs the search for the player from the node, as the original's callers do: it lists the targets, takes the cheapest
    /// that stays under the threshold and the limit for each step, and hands its road to <paramref name="send"/>; where the
    /// road was built it goes on with the next one. Returns the word <c>+0x19e</c>.
    /// </summary>
    /// <param name="player">The computer player.</param>
    /// <param name="x">The column of the start node.</param>
    /// <param name="y">The row of the start node.</param>
    /// <param name="settings">The player's words, which the search updates.</param>
    /// <param name="send">Sends the road (a flag first where the plan says so) and tells whether the road was built.</param>
    public int Run(int player, int x, int y, RoadSearchSettings settings, Func<RoadPlan, bool> send)
    {
        var list = new List<Candidate>(Candidates(player, x, y, settings));
        while (true)
        {
            var best = -1;
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i].Score != 0 && (best < 0 || list[i].Score < list[best].Score))
                {
                    best = i;
                }
            }

            if (best < 0)
            {
                return settings.Result;
            }

            var chosen = list[best];
            if (settings.Threshold != 0 && chosen.Score >= settings.Threshold)
            {
                return settings.Result;
            }

            if (settings.Limit != 0 && ((settings.Limit * chosen.Directions.Count) & 0xffff) <= chosen.Score)
            {
                list[best] = chosen with { Score = 0 };
                continue;
            }

            list[best] = chosen with { Score = 0 };
            var plan = Commit(player, x, y, chosen, settings);
            if (plan is null || !send(plan))
            {
                continue;
            }

            if (settings.Mode <= 0)
            {
                if (settings.Threshold == 0)
                {
                    settings.Threshold = Math.Min(chosen.Score * 2, 0x46);
                }

                if (settings.Limit == 0)
                {
                    settings.Limit = settings.Refill;
                }
            }
            else if (--settings.Mode == 0)
            {
                settings.Threshold = 0x46;
                settings.Limit = 10;
            }

            settings.Result = 0;
        }
    }

    /// <summary>
    /// The checks of the original's commit (<c>0x46f7cb</c>): no node of the path but the last has a road, and a site end is
    /// judged for a flag. Returns the road to send, or null where the commit refuses it.
    /// </summary>
    RoadPlan? Commit(int player, int x, int y, Candidate chosen, RoadSearchSettings settings)
    {
        var (cx, cy) = (x, y);
        for (var i = 0; i < chosen.Directions.Count; i++)
        {
            var (dx, dy) = Direction.Steps[chosen.Directions[i]];
            (cx, cy) = (cx + dx, cy + dy);
            if (i < chosen.Directions.Count - 1 && !map.At(cx, cy).Roads.IsEmpty)
            {
                return null;
            }
        }

        if (chosen.IsSite)
        {
            var (state, site, bit1) = Judge(player, cx, cy);
            if (state == 4)
            {
                if (site == 0 || bit1)
                {
                    return null;
                }
            }
            else if (!settings.FreeSites || state != 7 || site == 0 || bit1)
            {
                return null;
            }
        }

        return new RoadPlan
        {
            FromX = x,
            FromY = y,
            Directions = chosen.Directions,
            EndX = cx,
            EndY = cy,
            EndsAtNewFlag = chosen.IsSite,
            Score = chosen.Score,
        };
    }

    /// <summary>
    /// The result of the build-site evaluator for the node of a player whose castle stands, with bit 1 of the player's byte 3
    /// (<c>docs/rules/computer-roads.md</c>): the evaluator sets it and clears it only where the node passes its first checks
    /// and none of the six nodes around holds a flag.
    /// </summary>
    (int State, int Site, bool Bit1) Judge(int player, int x, int y)
    {
        var result = BuildSite.Evaluate(tables, map, x, y, player, true, buildings);
        var node = map.At(x, y);
        var cleared = node.Owner == Owner.Player(player) && tables.ClassOf(node.Object).IsEmpty;
        if (cleared && !node.Roads.IsEmpty && (node.Roads.IsOnly(1) || node.Roads.IsOnly(4)))
        {
            cleared = false;
        }

        if (cleared && AllWater(x, y))
        {
            cleared = false;
        }

        if (cleared)
        {
            for (var i = 0; i < Direction.Count && cleared; i++)
            {
                var (dx, dy) = Direction.Steps[i];
                cleared = !tables.ClassOf(map.At(x + dx, y + dy).Object).IsFlag;
            }
        }

        return (result.Node, result.Site, !cleared);
    }

    // The six triangles around a node are all water.
    bool AllWater(int x, int y)
    {
        var a = map.At(x, y);
        var west = map.At(x - 1, y);
        var northWest = map.At(x - 1, y - 1);
        var north = map.At(x, y - 1);
        return a.Upper.IsWater
            && a.Lower.IsWater
            && west.Lower.IsWater
            && northWest.Upper.IsWater
            && northWest.Lower.IsWater
            && north.Upper.IsWater;
    }

    // 0x470032: the judgment of one node of a ring. Returns whether the node got a cost.
    bool JudgeNode(
        byte[] grid,
        int cell,
        int ring,
        int player,
        int cx,
        int cy,
        RoadSearchSettings settings,
        ref int flagTargets,
        ref int siteTargets
    )
    {
        var anyOpen = false;
        foreach (var around in Around)
        {
            anyOpen |= (uint)(cell + around) < Cells && grid[cell + around] < 0x40;
        }

        if (!anyOpen)
        {
            return false;
        }

        var (x, y) = (cx + cell % Side - 9, cy + cell / Side - 9);
        var node = map.At(x, y);
        if (node.Owner != Owner.Player(player))
        {
            return false;
        }

        if (node.FlagMark)
        {
            var target = true;
            if (settings.Mode < 0)
            {
                var nodeKey = (x & (map.Size.Width - 1), y & (map.Size.Height - 1));
                if (settings.Mode != -1 && settings.Far.Contains(nodeKey))
                {
                    target = true;
                }
                else if (settings.Stamped.Contains(nodeKey))
                {
                    target = false;
                }
            }

            if (target && flagTargets != 0x50)
            {
                grid[cell] = (byte)flagTargets++;
            }

            return false;
        }

        if (settings.FreeSites)
        {
            return JudgeFreeSite(grid, cell, ring, player, x, y, node, ref siteTargets);
        }

        if (node.LakeMark)
        {
            return false;
        }

        if (tables.ClassOf(node.Object).Value >= 2)
        {
            return false;
        }

        if (!node.Roads.IsEmpty)
        {
            if (settings.Mode >= 0)
            {
                var (state, site, bit1) = Judge(player, x, y);
                if (state == 4 && site == 1 && !bit1 && siteTargets != 0x7f)
                {
                    grid[cell] = (byte)siteTargets++;
                }
            }

            return false;
        }

        var (nodeState, nodeSite, _) = Judge(player, x, y);
        if (nodeState >= 5 && nodeSite >= 2)
        {
            grid[cell] = (byte)(nodeSite == 3 ? 3 : 0x14);
            return true;
        }

        if (node.WaterTriangle || map.At(x - 1, y - 1).WaterTriangle)
        {
            grid[cell] = 4;
            return true;
        }

        // The six nodes around: the cost is 0 inside the player's land and 3 at its border.
        var own = Owner.Player(player);
        var inside = true;
        foreach (var (dx, dy) in new[] { (-1, -1), (0, -1), (1, 0), (1, 1), (0, 1), (-1, 0) })
        {
            inside &= map.At(x + dx, y + dy).Owner == own;
            if (!inside)
            {
                break;
            }
        }

        grid[cell] = (byte)(inside ? 0 : 3);
        return true;
    }

    // The branch of 0x470032 for byte 3 bit 4: nodes without road or object, and the sites for a flag away from the start.
    bool JudgeFreeSite(byte[] grid, int cell, int ring, int player, int x, int y, Node node, ref int siteTargets)
    {
        if (!node.Roads.IsEmpty || node.Object.Exists)
        {
            return false;
        }

        // The last of the four terrain checks of the original tests the wrong byte, so it always passes.
        var water =
            node.Upper.IsWater
            && node.Lower.IsWater
            && map.At(x - 1, y).Lower.IsWater
            && map.At(x - 1, y - 1).Upper.IsWater
            && map.At(x - 1, y - 1).Lower.IsWater;
        if (water)
        {
            grid[cell] = 2;
            return true;
        }

        if (ring >= 3)
        {
            var (state, site, bit1) = Judge(player, x, y);
            if (state is 7 or 4 && site == 1 && !bit1 && siteTargets != 0x7f)
            {
                grid[cell] = (byte)siteTargets++;
            }
        }

        return false;
    }

    // The farms' and the foresters' fields and woods raise the cost of the nodes around them.
    void AvoidFieldsAndForests(byte[] grid, int player, int cx, int cy)
    {
        for (var dy = -15; dy <= 15; dy++)
        {
            for (var dx = -15; dx <= 15; dx++)
            {
                var node = map.At(cx + dx, cy + dy);
                var hut = node.Object == MapObject.Hut;
                var largeHut = node.Object == MapObject.LargeHut;
                if (!(hut || largeHut) || node.LinkedSlot >= buildings.Count)
                {
                    continue;
                }

                var building = buildings[node.LinkedSlot];
                if (building.Player != player)
                {
                    continue;
                }

                if (hut && building.Type == BuildingType.Forester)
                {
                    Apply(grid, dx + 9, dy + 9, ForesterAvoidance, 13);
                }
                else if (largeHut && building.Type == BuildingType.Farm)
                {
                    Apply(grid, dx + 9, dy + 9, FarmAvoidance, 7);
                }
            }
        }
    }

    static void Apply(byte[] grid, int gx, int gy, byte[] template, int size)
    {
        for (var ty = 0; ty < size; ty++)
        {
            for (var tx = 0; tx < size; tx++)
            {
                var (px, py) = (gx - size / 2 + tx, gy - size / 2 + ty);
                if (px is < 0 or >= Side || py is < 0 or >= Side)
                {
                    continue;
                }

                var at = py * Side + px;
                if (grid[at] < 0x40)
                {
                    grid[at] = (byte)Math.Min(0x3f, grid[at] + template[ty * size + tx]);
                }
            }
        }
    }

    // The layers of the search: the paths of one step, two steps, and so on up to 21, each cell keeping its cheapest cost.
    List<Candidate> Paths(byte[] grid, int cx, int cy)
    {
        var dist = new int[Cells];
        Array.Fill(dist, 0xffff);
        var bestCost = new int[64];
        var bestPath = new (ulong Path, bool Set)[64];
        var source = new List<(int Cost, int Cell, ulong Path)> { (0xffff, Centre, 0) };
        for (var layer = 0; layer < 21 && source.Count > 0; layer++)
        {
            var next = new List<(int, int, ulong)>();
            foreach (var (cost, cell, path) in source)
            {
                if (cost != dist[cell])
                {
                    continue;
                }

                var here = (cost + 3) & 0xffff;
                for (var d = 0; d < 6; d++)
                {
                    var to = cell + CellSteps[d];
                    if ((uint)to >= Cells || grid[to] >= Blocked || here >= dist[to])
                    {
                        continue;
                    }

                    var total = (here + grid[to]) & 0xffff;
                    var from = map.At(cx + cell % Side - 9, cy + cell / Side - 9).Height;
                    var height = map.At(cx + to % Side - 9, cy + to / Side - 9).Height;
                    var slope = Math.Abs(height - from);
                    if (slope >= 2)
                    {
                        total +=
                            slope == 2 ? 1
                            : slope == 3 ? 3
                            : 8;
                    }

                    if (total >= dist[to])
                    {
                        continue;
                    }

                    dist[to] = total;
                    var extended = (path << 3) | (uint)(d + 1);
                    if (grid[to] < 0x40)
                    {
                        next.Add((total, to, extended));
                    }
                    else
                    {
                        bestCost[grid[to] - 0x40] = total;
                        bestPath[grid[to] - 0x40] = (extended, true);
                    }
                }
            }

            source = [.. next];
        }

        var found = new List<Candidate>();
        for (var k = 0; k < 63; k++)
        {
            if (bestCost[k] == 0)
            {
                continue;
            }

            var target = 0x40 + k;
            var score = (bestCost[k] - target) & 0xffff;
            var site = target > 0x4f;
            if (site)
            {
                score += score >> 1;
            }

            var steps = new List<int>();
            var path = bestPath[k].Path;
            for (var shift = 60; shift >= 0; shift -= 3)
            {
                var code = (int)(path >> shift & 7);
                if (code != 0 || steps.Count > 0)
                {
                    steps.Add(code - 1);
                }
            }

            found.Add(
                new Candidate
                {
                    Score = score & 0xffff,
                    IsSite = site,
                    Directions = steps,
                }
            );
        }

        return found;
    }
}
