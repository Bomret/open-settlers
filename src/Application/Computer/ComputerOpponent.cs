using System;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The computer opponent's survey (<c>Ai_UpdatePlayer</c>, <c>0x474da3</c>, <c>docs/rules/computer-survey.md</c>, "The survey"): it looks at random nodes
/// of the map for a computer player and, at the first node that suits, scores the sites or the attack targets round it into the player's goal lists.
/// It writes only the opponent's own state (<see cref="OpponentFields"/>, <see cref="GoalLists"/>).
/// </summary>
/// <remarks>The survey draws two words for each node it tries, high word first, in the original's order.</remarks>
/// <param name="players">The player blocks: which players are computer players, and their opponent state.</param>
/// <param name="map">The map.</param>
/// <param name="buildings">The building table.</param>
/// <param name="flags">The flag table; its count is the original's <c>Table70_Count</c> (<c>+0x25e</c>).</param>
/// <param name="tables">The rule tables.</param>
/// <param name="draws">The game's random draws.</param>
/// <param name="hasCastle">Whether the player's castle bit (byte 2 bit 0 of its block) is set: the player has placed its castle.</param>
/// <param name="numbering">The numbers the goals and the counters go by; the game's own where null.</param>
public sealed class ComputerOpponent(
    PlayerBlocks players,
    Map map,
    BuildingTable buildings,
    FlagTable flags,
    RuleTables tables,
    IRandomDraws draws,
    Func<int, bool> hasCastle,
    OpponentNumbering? numbering = null
)
{
    readonly OpponentNumbering _numbering = numbering ?? OpponentNumbering.Original;

    // The per-player update is skipped while the flag table's count is this or more (0x42920e to 0x429221).
    const int FlagLimit = 50;

    // The goals a site class takes (the table at 0x475230).
    static uint MaskOf(SiteClass site) =>
        site switch
        {
            SiteClass.Flag => 0x1,
            SiteClass.Mine => 0x020001e0,
            SiteClass.Small => 0x8a1e,
            SiteClass.Large => 0x00fffe1e,
            SiteClass.Castle => 0x01000000,
            _ => throw new ArgumentOutOfRangeException(nameof(site), site, "The site class takes no goals."),
        };

    // Where the evaluator's bit 0 is set the goals 11, 21, and 22 are out (0x474fa9), where its bit 1 is set the goal 0 (0x474fc4).
    const uint WithoutMilitaryGoals = 0xff9ff7ff;
    const uint WithoutFlagGoal = 0xfffffffe;

    // The own-land scan of an enemy building starts at the spiral entry 7 and takes 258 entries (0x47510d, 0x475116). The program's table
    // holds, after its entry 258, the group of the seed (9, 0) where the engine's spiral has (9, 8): the entries 259 to 264 are those six
    // (the verb offsets of the emulator).
    const int ScanFirst = 7;
    const int ScanCount = 258;

    static readonly (int Dx, int Dy)[] ScanTail = [(9, 0), (9, 9), (0, 9), (-9, 0), (-9, -9), (0, -9)];

    readonly RingSearches _searches = new(map, buildings, tables, numbering);

    // The goals the survey scores: the flag (0), the geologist (25), and the building goals 1 to 24 for which the content set has the type
    // the goal's number names (OpponentNumbering). A goal no type names is no goal (departure: the original has all 24 types), so a type the
    // original lacks is in no list.
    readonly uint _goals = tables.Catalog.Buildings.Aggregate(
        0x1u | (1u << 25),
        (set, entry) =>
            (numbering ?? OpponentNumbering.Original).OfBuilding(new BuildingType { Name = entry.Name }) is { } number
                ? set | (1u << number)
                : set
    );

    /// <summary>
    /// Runs the survey for a computer player and returns the node it scored round, or null where the survey did nothing: the flag table is too full,
    /// or none of its random nodes passed.
    /// </summary>
    public (int X, int Y)? Survey(int player)
    {
        if (flags.Count >= FlagLimit)
        {
            return null;
        }

        var fields = players.FieldsOf(player)!;
        var goals = players.GoalsOf(player)!;
        var width = map.Size.Width;
        var height = map.Size.Height;
        var rowShift = BitShift(width) + 3;
        // The mask of the node offsets: record A of every node, no record B and no byte inside a record (the state's word +0x0 at 0x474e17).
        var mask = (8 * width * height) - 1 & ~(4 * width) & ~3;
        var own = Owner.Player(player);
        // 0x474dca: the owner a free node must have is the player's where the castle bit is set, and nobody's before.
        var expected = hasCastle(player) ? own : Owner.Nobody;
        var tries = 8 * (width / 32) * (height / 32);
        for (var attempt = 0; attempt < tries; attempt++)
        {
            var high = draws.Draw();
            var low = draws.Draw();
            var offset = (int)((((uint)high << 16) | low) & (uint)mask);
            var x = (offset >> 2) & (width - 1);
            var y = (offset >> rowShift) & (height - 1);
            ref var node = ref map.At(x, y);
            if (node.Owner == expected)
            {
                if (OwnFreeNode(player, fields, goals, expected, x, y))
                {
                    return (x, y);
                }

                continue;
            }

            // 0x475015: a node of another player's land, a building object on it, and the building an enemy's military building.
            if (!IsAttackTarget(own, in node))
            {
                continue;
            }

            SearchTarget(player, x, y);
            AttackScorers.Run(fields.Counters, goals, x, y);

            return (x, y);
        }

        return null;
    }

    /// <summary>
    /// Whether a node of another player's land (the caller has told it from the player's own) is a target the opponent can attack
    /// (<c>0x475015</c> to <c>0x47516f</c>; the attack task, <c>0x46c262</c>, asks the same of its target at <c>0x46c94f</c> to <c>0x46caad</c>): a
    /// building object on it, an enemy military building that is finished and occupied at the enemy distance 3, and land of the player's own near it.
    /// </summary>
    internal bool IsAttackTarget(Owner own, in Node node) =>
        node.Owner.Code >= 4
        && node.Object.Code is >= 2 and < 5
        && AttackableBuilding(node.LinkedSlot)
        && OwnLandNear(own, buildings[node.LinkedSlot]);

    /// <summary>The ring searches of class 0 round the target node (<c>0x478f2b</c> with the class byte <c>+0x101</c> at 0): they refill the player's counters.</summary>
    internal void SearchTarget(int player, int x, int y) =>
        _searches.Run(players.FieldsOf(player)!.Counters, player, x, y, SiteClass.None);

    // 0x474e37 to 0x475014: a free node of the player's own land (or of nobody's before the castle). Returns whether the survey ends here.
    bool OwnFreeNode(int player, OpponentFields fields, GoalLists goals, Owner expected, int x, int y)
    {
        ref var node = ref map.At(x, y);
        if (!tables.ClassOf(node.Object).IsEmpty || !node.Roads.IsEmpty)
        {
            return false;
        }

        var site = BuildSite.Evaluate(tables, map, x, y, player, expected != Owner.Nobody, buildings, fields);
        if (!site.Node.IsOffRoad() || site.Site == SiteClass.None)
        {
            return false;
        }

        var mask = MaskOf(site.Site) & _goals;
        if ((fields.SiteBits & SiteBits.Military) != 0)
        {
            mask &= WithoutMilitaryGoals;
        }

        if ((fields.SiteBits & SiteBits.Flag) != 0)
        {
            mask &= WithoutFlagGoal;
        }

        _searches.Run(fields.Counters, player, x, y, site.Site);
        GoalChoice.Run(fields.Counters, fields, goals, mask, x, y);

        return true;
    }

    /// <summary>
    /// Whether the building on a node is a finished building of type 11, 21, 22, or 24 (<c>0x46ca00</c> to <c>0x46ca1f</c>): the check that, where it fails,
    /// clears the attack task's entry and starts its scan again from the goal's list, a stand-in for the original's jump into the next goal's list
    /// (ADR 0026, <c>docs/rules/computer-attack.md</c>, "The target").
    /// </summary>
    internal bool HoldsMilitaryBuilding(in Node node) => MilitaryBuilding(node.LinkedSlot);

    // 0x47509c to 0x4750f1: a finished building of type 11, 21, 22, or 24 that is occupied with the enemy distance 3 (byte 5 & 0x13 == 0x13).
    bool AttackableBuilding(int slot) =>
        MilitaryBuilding(slot)
        && (buildings[slot].Occupied || buildings[slot].AtWork)
        && buildings[slot].EnemyDistance == 3;

    bool MilitaryBuilding(int slot) =>
        slot < buildings.Count
        && !buildings[slot].IsFree
        && !buildings[slot].Constructing
        && _numbering.IsMilitary(buildings[slot].Type);

    // 0x475110 to 0x47516f: a node of the player's own land within the 258 spiral entries from the 7th, round the building's node.
    bool OwnLandNear(Owner own, Building building)
    {
        var offsets = Spiral.SearchOffsets;
        for (var entry = ScanFirst; entry < ScanFirst + ScanCount; entry++)
        {
            var (dx, dy) = entry < offsets.Count ? offsets[entry] : ScanTail[entry - offsets.Count];
            if (map.At(building.X + dx, building.Y + dy).Owner == own)
            {
                return true;
            }
        }

        return false;
    }

    static int BitShift(int power) => System.Numerics.BitOperations.Log2((uint)power);
}
