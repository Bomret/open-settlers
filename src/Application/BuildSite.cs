using System;
using System.Collections.Generic;

namespace OpenSettlers.Simulation;

/// <summary>
/// What the build-site evaluator leaves for a node (<c>docs/rules/build-sites.md</c>): the three values the
/// original writes into the player block at <c>+0x100</c>, <c>+0x101</c>, and <c>+0x102</c>.
/// </summary>
public readonly record struct BuildSiteResult
{
    /// <summary>
    /// How the node itself stands. 0: nothing was judged, because the node belongs to another owner or holds an
    /// object. 4: the node has coast or other flag bits. 5: a flag already stands south-east of it. 6: the
    /// south-east node has flag bits. 7: the node and the node south-east of it are free.
    /// </summary>
    public required int Node { get; init; }

    /// <summary>
    /// What a building may be. 0: none. 1: a flag only. 2: a mountain site (no building of the plain; inferred: a
    /// mine). 3: a small building. 4: a large building. 5: the site of the first castle, which is judged like a large
    /// building (the player owns nothing yet).
    /// </summary>
    public required int Site { get; init; }

    /// <summary>The height the building site is levelled to; set with <see cref="Site"/> 4 or 5, else 0.</summary>
    public required int Height { get; init; }

    /// <summary>True when the first castle may stand on the node: node state 7 and site 5.</summary>
    public bool IsCastleSite => Node == 7 && Site == 5;

    /// <summary>True when a flag may be put on the node: a site that is not 0 and node state 4, 6, or 7 (<c>0x442244</c>).</summary>
    public bool AllowsFlag => Site != 0 && Node is 4 or 6 or 7;
}

/// <summary>
/// The build-site evaluator: for a node, whether a flag, a building, or the first castle may be put there. It ports
/// <c>0x44b6e6</c> with its helpers <c>0x44ba52</c>, <c>0x44bd72</c>, and <c>0x44be72</c> for a node that holds no
/// object, which covers every node where a flag or a castle goes. It reads the 37 nodes within two steps of the
/// node (the first three rings of the spiral, <c>0x41f6a5</c>), their flags, heights, owners, terrain, and object
/// classes.
/// </summary>
public static class BuildSite
{
    // The spiral entries that the evaluator reads: the node itself and rings 1, 2, and 3.
    const int Nodes = 37;

    /// <summary>
    /// Judges a node for a player. <paramref name="hasCastle"/> tells whether the player's castle stands; the
    /// original then compares owners with the player's own and ends in site 4 where it ends in site 5 without one.
    /// A node whose object is a flag or a building gives the result 0, 0, 0: the original judges those from its
    /// flag and building tables, which this port does not hold yet. <paramref name="buildings"/> is the building table, which a
    /// large site that waits for its digger within the third ring of the node is read from (<c>docs/rules/digging.md</c>); none
    /// reads no such site.
    /// </summary>
    public static BuildSiteResult Evaluate(
        RuleTables tables,
        Map map,
        int x,
        int y,
        int player,
        bool hasCastle,
        IReadOnlyList<Building>? buildings = null,
        OpponentFields? opponent = null
    )
    {
        // The evaluator sets bit 1 of byte +3 of the player block when it starts (0x44b63a, 0x44b6e6); it is the computer player's survey that reads
        // the byte, so only a call that hands the opponent's fields keeps it.
        if (opponent is not null)
        {
            opponent.SiteBits |= SiteBits.Flag;
        }

        var owner = hasCastle ? Owner.Player(player) : Owner.Nobody;

        var nodes = new Node[Nodes];
        for (var i = 0; i < Nodes; i++)
        {
            var (dx, dy) = Spiral.Offsets[i];
            nodes[i] = map.At(x + dx, y + dy);
        }

        ObjectClass Class(int i) => tables.ClassOf(nodes[i].Object);
        Terrain Up(int i) => nodes[i].Upper;
        Terrain Low(int i) => nodes[i].Lower;
        int Height(int i) => nodes[i].Height;

        if (nodes[0].Owner != owner)
        {
            return default;
        }

        var own = Class(0);
        if (own.IsFlagOrBuilding)
        {
            return default;
        }

        // Node: how the node itself stands.
        int node;
        var edge = nodes[0].Roads;
        if (edge.IsEmpty)
        {
            node =
                Class(2).IsFlag ? 5
                : nodes[2].Roads.IsEmpty ? 7
                : 6;
        }
        else if (edge.IsOnly(1) || edge.IsOnly(4))
        {
            return default;
        }
        else
        {
            node = 4;
        }

        var site = 0;
        if (!own.IsEmpty)
        {
            return new()
            {
                Node = node,
                Site = 0,
                Height = 0,
            };
        }

        if (Up(0).IsWater && Low(0).IsWater && Low(4).IsWater && Up(5).IsWater && Low(5).IsWater && Up(6).IsWater)
        {
            return new()
            {
                Node = node,
                Site = 0,
                Height = 0,
            };
        }

        var flagNear = false;
        for (var i = 1; i <= 6; i++)
        {
            if (Class(i).IsFlag)
            {
                if (node == 4)
                {
                    return new()
                    {
                        Node = node,
                        Site = 0,
                        Height = 0,
                    };
                }

                flagNear = true;
                break;
            }
        }

        if (!flagNear && opponent is not null)
        {
            // 0x44bb91: bit 1 goes where no node of the first ring holds a flag.
            opponent.SiteBits &= unchecked((byte)~SiteBits.Flag);
        }

        if (!flagNear && hasCastle)
        {
            site = 1;
            if (node == 4)
            {
                return new()
                {
                    Node = node,
                    Site = site,
                    Height = 0,
                };
            }
        }

        for (var i = 1; i <= 6; i++)
        {
            if (Class(i).IsBuilding)
            {
                return new()
                {
                    Node = node,
                    Site = site,
                    Height = 0,
                };
            }
        }

        if (node != 5 && !Class(2).IsEmpty)
        {
            return new()
            {
                Node = node,
                Site = site,
                Height = 0,
            };
        }

        foreach (var i in new[] { 7, 8, 14, 1, 3 })
        {
            if (Class(i).IsFlag)
            {
                return new()
                {
                    Node = node,
                    Site = site,
                    Height = 0,
                };
            }
        }

        if (Up(1).IsWater || Low(3).IsWater || Up(2).IsWater || Low(2).IsWater)
        {
            return new()
            {
                Node = node,
                Site = site,
                Height = 0,
            };
        }

        for (var i = 1; i <= 6; i++)
        {
            if (nodes[i].Owner != owner)
            {
                return new()
                {
                    Node = node,
                    Site = site,
                    Height = 0,
                };
            }
        }

        // The six triangles around the node: plain land and mountain can be built on, and no mixture of the two;
        // the other terrain (water, snow, swamp) cannot (0x44be72).
        var kinds = 0;
        foreach (var terrain in new[] { Up(0), Low(0), Low(4), Up(5), Low(5), Up(6) })
        {
            kinds |= terrain.Kind switch
            {
                TerrainKind.Plain => 0,
                TerrainKind.Mountain => 1,
                _ => 2,
            };
        }

        if (kinds > 1)
        {
            return new()
            {
                Node = node,
                Site = site,
                Height = 0,
            };
        }

        if (kinds != 0)
        {
            return new()
            {
                Node = node,
                Site = hasCastle ? 2 : site,
                Height = 0,
            };
        }

        if (hasCastle)
        {
            site = 3;
        }

        if (opponent is not null)
        {
            // 0x44bf01 to 0x44bfc9: bit 0 is set where a node of the second ring holds a building of type 11, 21, 22, or 24, else cleared.
            var military = false;
            for (var i = 7; i <= 18 && !military; i++)
            {
                military = nodes[i].Object.Code is >= 2 and < 5 && IsMilitary(tables, buildings, nodes[i].LinkedSlot);
            }

            opponent.SiteBits = military
                ? (byte)(opponent.SiteBits | SiteBits.Military)
                : (byte)(opponent.SiteBits & ~SiteBits.Military);
        }

        for (var i = 1; i <= 6; i++)
        {
            var c = Class(i);
            if (c.IsLarge && !c.IsFlag)
            {
                return new()
                {
                    Node = node,
                    Site = site,
                    Height = 0,
                };
            }
        }

        for (var i = 7; i <= 18; i++)
        {
            if (Class(i).IsLargeBuilding)
            {
                return new()
                {
                    Node = node,
                    Site = site,
                    Height = 0,
                };
            }
        }

        if (
            Up(0) != Terrain.Lowland
            || Low(0) != Terrain.Lowland
            || Low(4) != Terrain.Lowland
            || Up(5) != Terrain.Lowland
            || Low(5) != Terrain.Lowland
            || Up(6) != Terrain.Lowland
        )
        {
            return new()
            {
                Node = node,
                Site = site,
                Height = 0,
            };
        }

        // The heights of the 12 nodes of the second ring bound the levelled height, and so do the target heights of the large building
        // sites that wait for their digger within the third ring (0x44c151 to 0x44c204, in 0x44bd72): a node holding the object code 3
        // whose building is under construction and whose progress word is still 0.
        int low = 0x1f,
            high = 0;
        for (var i = 7; i <= 18; i++)
        {
            var h = Height(i);
            low = Math.Min(low, h);
            high = Math.Max(high, h);
        }

        if (buildings is not null)
        {
            for (var i = 19; i < Nodes; i++)
            {
                if (
                    nodes[i].Object == MapObject.LargeHut
                    && nodes[i].LinkedSlot is var slot
                    && slot < buildings.Count
                    && buildings[slot] is { Constructing: true, Progress: 0, Site: { } waiting } waitingBuilding
                )
                {
                    // The word at 14 holds the target height of a site, and the clock of its take-down once it is taken down (0x4617fd);
                    // the program reads its low byte whole.
                    var height = waitingBuilding.IsDemolishing ? waitingBuilding.Stamp & 0xff : waiting.TargetHeight;
                    low = Math.Min(low, height);
                    high = Math.Max(high, height);
                }
            }
        }

        if (high - low >= 9)
        {
            return new()
            {
                Node = node,
                Site = site,
                Height = 0,
            };
        }

        var sum = 2 * Height(0);
        for (var i = 1; i <= 6; i++)
        {
            sum += Height(i);
        }

        var level = sum >> 3;
        var ceiling = Math.Max(high - 4, 0);
        level = Math.Max(level, ceiling);
        level = Math.Min(level, low + 4);
        if (level == 0)
        {
            level = 1;
        }

        return new()
        {
            Node = node,
            Site = hasCastle ? 4 : 5,
            Height = level,
        };
    }

    // Whether the building in the slot has the original type 11, 21, 22, or 24 (the evaluator ignores the site bit of the type byte, 0x7c).
    static bool IsMilitary(RuleTables tables, IReadOnlyList<Building>? buildings, int slot) =>
        buildings is not null
        && slot < buildings.Count
        && !buildings[slot].IsFree
        && tables.Catalog.EntryOf(buildings[slot].Type)?.OriginalCode is { } code
        && (code & 0x1f) is 11 or 21 or 22 or 24;
}

/// <summary>The bits of byte <c>+3</c> of a player block that the build-site evaluator writes (<c>docs/rules/build-sites.md</c>).</summary>
public static class SiteBits
{
    /// <summary>Bit 0: a building of type 11, 21, 22, or 24 stands within the second ring of the node judged last.</summary>
    public const int Military = 1;

    /// <summary>Bit 1: a flag stands on a node of the first ring, or the judgment ended before it looked.</summary>
    public const int Flag = 2;

    /// <summary>Bit 4: the road search takes free nodes as sites for a flag (the free-site mode, <c>docs/rules/computer-roads.md</c>); the build task sets and clears it.</summary>
    public const int FreeSites = 0x10;
}
