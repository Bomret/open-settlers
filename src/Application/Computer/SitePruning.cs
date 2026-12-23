using OpenSettlers.Domain;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The site-list pruning task (<c>0x46bab8</c> with <c>0x46bb9a</c>, <c>0x46bd68</c>, and <c>0x46c19c</c>, <c>docs/rules/computer-executor.md</c>, "The
/// pruning task"): it empties each entry of the computer player's site lists whose node no longer suits. An entry is kept where the node is the
/// player's own and the objects round it stay below the limits of the list's rule; the enemy list keeps the nodes another player owns that hold a
/// building. It reads the map and writes only the opponent's own lists.
/// </summary>
/// <param name="map">The map.</param>
/// <param name="tables">The rule tables: the class of each object code.</param>
/// <param name="players">The player blocks: the lists.</param>
public sealed class SitePruning(Map map, RuleTables tables, PlayerBlocks players)
{
    // A node and the highest object class (exclusive) it may hold, in the order the original walks them: the node, its six neighbors (east,
    // south-east, south, west, north-west, north), and for the wide rule the 12 nodes of the second ring.
    static readonly (int Dx, int Dy, int Limit)[] SmallNodes =
    [
        (0, 0, 2),
        (1, 0, 3),
        (1, 1, 3),
        (0, 1, 3),
        (-1, 0, 4),
        (-1, -1, 4),
        (0, -1, 4),
    ];

    static readonly (int Dx, int Dy, int Limit)[] WideNodes =
    [
        (0, 0, 2),
        (1, 0, 2),
        (1, 1, 2),
        (0, 1, 2),
        (-1, 0, 2),
        (-1, -1, 2),
        (0, -1, 2),
        (1, -1, 4),
        (2, 0, 4),
        (2, 1, 4),
        (2, 2, 4),
        (1, 2, 4),
        (0, 2, 4),
        (-1, 1, 4),
        (-2, 0, 4),
        (-2, -1, 4),
        (-2, -2, 4),
        (-1, -2, 4),
        (0, -2, 4),
    ];

    // The enemy list keeps a node of another player's land (bit 7 of the owner set) that holds an object of this class or above (0x46c226).
    const int EnemyClass = 4;

    /// <summary>Prunes the site lists of a computer player.</summary>
    public void Run(int player)
    {
        var own = Owner.Player(player);
        foreach (var list in players.FieldsOf(player)!.Sites.All)
        {
            for (var index = 0; index < list.Entries.Length; index++)
            {
                ref var entry = ref list.Entries[index];
                if (entry.Mark != 0 && !Keeps(list.Rule, own, entry))
                {
                    entry.Mark = 0;
                }
            }
        }
    }

    bool Keeps(SiteListRule rule, Owner own, SiteEntry entry)
    {
        ref var node = ref map.At(entry.X, entry.Y);
        if (rule == SiteListRule.Enemy)
        {
            return node.Owner.Code >= 4 && node.Owner != own && tables.ClassOf(node.Object).Value >= EnemyClass;
        }

        if (node.Owner != own)
        {
            return false;
        }

        foreach (var (dx, dy, limit) in rule == SiteListRule.Small ? SmallNodes : WideNodes)
        {
            if (tables.ClassOf(map.At(entry.X + dx, entry.Y + dy).Object).Value >= limit)
            {
                return false;
            }
        }

        return true;
    }
}
