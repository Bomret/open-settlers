using System;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The class of the node a computer player's survey looks at, as the build-site evaluator leaves it at <c>+0x101</c> of the player block
/// (<c>docs/rules/computer-survey.md</c>); the build-site verdict's rule doc is <c>docs/rules/build-sites.md</c>. Every name but <see cref="Mine"/> is **inferred**. Any value other than 1 to 5 runs the searches of <see cref="None"/>.
/// </summary>
public enum SiteClass
{
    /// <summary>0: no site; the survey looks at an enemy military building's node. **Inferred** name.</summary>
    None = 0,

    /// <summary>1: a flag fits. **Inferred** name.</summary>
    Flag = 1,

    /// <summary>2: a mine fits. Confirmed name (<c>0x42d207</c>).</summary>
    Mine = 2,

    /// <summary>3: a small building fits. **Inferred** name.</summary>
    Small = 3,

    /// <summary>4: a large building fits. **Inferred** name.</summary>
    Large = 4,

    /// <summary>5: a castle fits. **Inferred** name.</summary>
    Castle = 5,
}

/// <summary>
/// The ring searches of a computer player's survey (<c>Ai_RunSearches</c>, <c>0x478f2b</c>, <c>docs/rules/computer-survey.md</c>, "The ring searches"). From a
/// node, a search walks the rings round it: ring k holds 6 k nodes, the walk of ring k starts one step south-east of where ring k - 1 started and
/// goes north, north-west, west, south, south-east, and east, k steps each. Every node of ring k adds the ring's weight, 18 for ring 1 and one
/// less for each ring out, to the counters that the node's owner, object, terrain, deposit, and roads name. The rings wrap at the map's edges.
/// The first counter array holds the sum over all the rings walked, and the arrays 3, 2, and 1 hold copies of it after the rings the site class
/// names, so a counter array tells how much lies within 3, 7, or 12 rings of the node.
/// </summary>
/// <remarks>The searches over a map, the building table that names a node's building, and the tables of the content set.</remarks>
/// <param name="map">The map.</param>
/// <param name="buildings">The building table; a node's link names the slot of its building.</param>
/// <param name="tables">The rule tables: the object counter table.</param>
/// <param name="numbering">The numbers the building counters go by; the game's own where null.</param>
public sealed class RingSearches(
    Map map,
    BuildingTable buildings,
    RuleTables tables,
    OpponentNumbering? numbering = null
)
{
    readonly OpponentNumbering _numbering = numbering ?? OpponentNumbering.Original;

    // The six directions of a ring walk in the order the original takes them (the neighbors north to east, 0x479293 and its siblings).
    static readonly int[] WalkDirections = [5, 4, 3, 2, 1, 0];

    // The counters that the searches name by offset.
    const int Free = 2;
    const int Enemy = 4;
    const int Plain = 6;
    const int Mountain = 8;
    const int Water = 0xa;
    const int Marsh = 0x3e;
    const int Obstacles = 0x4a;

    // One step of a search class: the rings it walks, how it reads each node, and the array that takes a copy of the sum afterwards.
    // The owner bits, terrain byte, and object byte of a node as the original keeps them: raw values the searches test by bit, no original code
    // of the catalog.
    static int OwnerBits(in Node node) => node.Owner.Code;

    static int TerrainByte(in Node node) => (node.Upper.Code << 4) | node.Lower.Code;

    static int ObjectByte(in Node node) => node.Object.Code | (node.WaterTriangle ? 0x80 : 0);

    // The node reads of the searches. Each also counts the node's owner.
    enum Scan
    {
        // 0x479293: objects by the object counter table, the terrain's plain and mountain nodes, and the deposit.
        Full,

        // 0x479403: objects, buildings by type, and roads; a node of the object table's entry 0 on terrain 0x55 counts in its own counter.
        Built,

        // 0x47958c: as Built, without the terrain 0x55 count.
        BuiltPlain,

        // 0x4796f1: owners only.
        Owners,

        // 0x47978c: objects and buildings by type, with no road, and no building that is a site.
        BuiltFinished,
    }

    // The stages of each site class: the rings it walks, how it reads each node, and the array that takes a copy of the sum afterwards (-1 for none).
    static readonly (int Rings, Scan Scan, int CopyTo)[][] Classes =
    [
        // None (0x479042): the owner of the node itself counts as the player's own.
        [
            (2, Scan.BuiltFinished, 3),
            (2, Scan.BuiltFinished, 2),
            (2, Scan.BuiltFinished, 1),
            (3, Scan.BuiltFinished, -1),
        ],
        // Flag (0x4791ec) is its own routine.
        [],
        // Mine (0x47914f).
        [(1, Scan.BuiltPlain, 3), (3, Scan.BuiltPlain, 2), (8, Scan.BuiltPlain, 1)],
        // Small (0x479105).
        [(3, Scan.Built, 3), (4, Scan.Built, 2), (5, Scan.BuiltPlain, 1)],
        // Large (0x479196).
        [(3, Scan.Built, 3), (4, Scan.Built, 2), (5, Scan.BuiltPlain, 1), (6, Scan.Owners, -1)],
        // Castle (0x4790ac).
        [(3, Scan.Full, 3), (4, Scan.Full, 2), (5, Scan.Full, 1), (6, Scan.Full, -1)],
    ];

    /// <summary>
    /// Runs the searches for a site class from the node (<paramref name="x"/>, <paramref name="y"/>) for a player, into <paramref name="counters"/>:
    /// it clears the first array, and the arrays that the class copies the sum into take their copies; the others keep their words.
    /// </summary>
    /// <exception cref="InvalidOperationException">Where the rule tables hold no object counter table.</exception>
    public void Run(OpponentCounters counters, int player, int x, int y, SiteClass siteClass)
    {
        var table =
            tables.ObjectCounters
            ?? throw new InvalidOperationException(
                "The rule tables hold no object counter table for the ring searches."
            );
        counters.ClearFirst();
        var walk = new Walk(map, buildings, _numbering, table, counters, x, y, player);
        var index = (int)siteClass is >= 1 and <= 5 ? (int)siteClass : 0;
        if (index == 0)
        {
            // 0x479042: with no site the player's own owner bits are those of the node's owner, even where nobody owns it.
            walk.Own = OwnerBits(map.At(x, y)) & 3;
        }

        if (index == 1)
        {
            walk.FlagSite();

            return;
        }

        foreach (var stage in Classes[index])
        {
            walk.Rings(stage.Rings, stage.Scan);
            if (stage.CopyTo >= 0)
            {
                counters.CopyFirstTo(stage.CopyTo);
            }
        }
    }

    sealed class Walk(
        Map map,
        BuildingTable buildings,
        OpponentNumbering numbering,
        ObjectCounterTable table,
        OpponentCounters counters,
        int x,
        int y,
        int player
    )
    {
        int _ring;
        int _weight = 18;

        // The owner bits that count as the player's own: the player's number.
        public int Own { get; set; } = player & 3;

        // The flag class (0x4798e0): where the node's terrain and the terrain of its north-west and north neighbors suit a flag, a count of 0x64 stands
        // in the obstacle counter and no ring is walked; otherwise the counter starts at 0xffff and three rings count owners, water, and roads.
        public void FlagSite()
        {
            var terrain = TerrainAt(x, y);
            var low = terrain & 0xf;
            if (low < 8 || low >= 0xb)
            {
                if (SuitsAFlag(terrain, TerrainAt(x - 1, y - 1), TerrainAt(x, y - 1)))
                {
                    counters.Put(Obstacles, 0x64);

                    return;
                }

                counters.Put(Obstacles, 0xffff);
            }

            Rings(3, Scan.Owners, flagRings: true);
        }

        static bool SuitsAFlag(int terrain, int northWest, int north) =>
            (terrain & 0xc0) == 0
                ? (northWest & 0xcc) == 0 && (north & 0xc0) == 0
                : (northWest & 0xc0) != 0 && (northWest & 0xc) != 0 && (north & 0xc0) != 0;

        int TerrainAt(int column, int row) => RingSearches.TerrainByte(map.At(column, row));

        public void Rings(int rings, Scan scan, bool flagRings = false)
        {
            for (var done = 0; done < rings; done++)
            {
                // Each ring starts one step south-east of where the one before started.
                (x, y) = (x + Direction.Steps[1].Dx, y + Direction.Steps[1].Dy);
                var side = _ring + 1;
                foreach (var direction in WalkDirections)
                {
                    var (dx, dy) = Direction.Steps[direction];
                    for (var step = 0; step < side; step++)
                    {
                        (x, y) = (x + dx, y + dy);
                        Visit(ref map.At(x, y), scan, flagRings);
                    }
                }

                _ring++;
                _weight--;
            }
        }

        void Visit(ref Node node, Scan scan, bool flagRings)
        {
            var owner = OwnerBits(node);
            counters.Add(
                owner < 4 ? Free
                    : (owner & 3) == Own ? 0
                    : Enemy,
                _weight
            );
            var objectCode = ObjectByte(node);
            if (flagRings)
            {
                // 0x4799b9: the node's water mark and its roads.
                if (objectCode >= 0x80)
                {
                    counters.Add(Water, _weight);
                }

                if (!node.Roads.IsEmpty)
                {
                    counters.Add(Obstacles, _weight);
                }

                return;
            }

            switch (scan)
            {
                case Scan.Full:
                    Full(ref node, objectCode);
                    break;
                case Scan.Owners:
                    break;
                default:
                    Built(ref node, objectCode, scan);
                    break;
            }
        }

        void Full(ref Node node, int objectCode)
        {
            var terrain = TerrainByte(node);
            var counter = objectCode >= 0x80 ? -1 : table[objectCode];
            if (objectCode >= 0x80)
            {
                counters.Add(Water, _weight);
            }
            else if (counter < ObjectCounterTable.Building)
            {
                if (counter == 0)
                {
                    if (terrain == 0x55)
                    {
                        counters.Add(Marsh, _weight);
                    }
                }
                else
                {
                    counters.Add(counter, _weight);
                }

                var deposit = RawLink(ref node) & 0xe0;
                if (deposit != 0)
                {
                    counters.Add(Obstacles + (deposit >> 4), _weight);
                }
            }

            var low = terrain & 0xf;
            if (low is >= 4 and < 8)
            {
                counters.Add(Plain, _weight);
            }
            else if (low is >= 0xb and < 0xf)
            {
                counters.Add(Mountain, _weight);
            }
        }

        void Built(ref Node node, int objectCode, Scan scan)
        {
            if (objectCode >= 0x80)
            {
                counters.Add(Water, _weight);
            }
            else
            {
                var counter = table[objectCode];
                if (counter == 0)
                {
                    if (scan == Scan.Built && TerrainByte(node) == 0x55)
                    {
                        counters.Add(Marsh, _weight);
                    }
                }
                else if (counter >= ObjectCounterTable.Building)
                {
                    if (TypeCounter(RawLink(ref node), scan == Scan.BuiltFinished) is { } type)
                    {
                        counters.Add(Water + (2 * type), _weight);
                    }
                }
                else
                {
                    counters.Add(counter, _weight);
                }
            }

            if (scan != Scan.BuiltFinished && !node.Roads.IsEmpty)
            {
                counters.Add(Obstacles, _weight);
            }
        }

        // The byte the original keeps at the node's record B: the link to a flag or a building, or the deposit.
        static int RawLink(ref Node node) => node.Link ?? node.LakeDetail;

        // The building type that counts for a slot: bits 2 to 6 of its type byte, which are the low five bits of the number the original gives
        // the type (OpponentNumbering). A slot that holds no building, and a building of a type the original lacks, count nothing (the original's
        // table holds only the types it numbers). A site is skipped where the search says so.
        int? TypeCounter(int slot, bool skipSites)
        {
            if (slot >= buildings.Count || buildings[slot].IsFree || (skipSites && buildings[slot].Constructing))
            {
                return null;
            }

            return numbering.OfBuilding(buildings[slot].Type) is { } number ? number & 0x1f : null;
        }
    }
}
