using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Application.Computer;

/// <summary>One entry of an executor site list: a mark (the word that is 0 for an empty entry) and a node (<c>docs/rules/computer-executor.md</c>, "The site lists").</summary>
public struct SiteEntry
{
    /// <summary>The word at the entry's start; 0 marks an entry that holds none. What a non-zero mark says is the filling task's.</summary>
    public ushort Mark { get; set; }

    /// <summary>The node's column.</summary>
    public ushort X { get; set; }

    /// <summary>The node's row.</summary>
    public ushort Y { get; set; }
}

/// <summary>
/// The shape a site list's entries must keep for the pruning task to leave them in (<c>0x46bb9a</c>, <c>0x46bd68</c>, <c>0x46c19c</c>).
/// </summary>
public enum SiteListRule
{
    /// <summary>The node and its six neighbors free of what hinders a small site (<c>0x46bb9a</c>).</summary>
    Small,

    /// <summary>The node and the nodes of two rings round it clear (<c>0x46bd68</c>).</summary>
    Wide,

    /// <summary>An enemy-owned node that holds a building (<c>0x46c19c</c>).</summary>
    Enemy,
}

/// <summary>
/// A computer player's list of nodes the executor works through (a block of six-byte entries in the player block). The opponent's tasks fill a list
/// and the pruning task removes the entries whose node no longer suits. A list is named by its offset in the block.
/// </summary>
/// <param name="offset">The list's offset in the player block.</param>
/// <param name="capacity">The number of entries.</param>
/// <param name="rule">What the pruning keeps.</param>
public sealed class SiteList(int offset, int capacity, SiteListRule rule)
{
    /// <summary>The list's offset in the player block.</summary>
    public int Offset { get; } = offset;

    /// <summary>What the pruning keeps in the list.</summary>
    public SiteListRule Rule { get; } = rule;

    /// <summary>The entries.</summary>
    public SiteEntry[] Entries { get; } = new SiteEntry[capacity];
}

/// <summary>The seven site lists of a computer player's block, in the order the pruning task works through them.</summary>
public sealed class SiteLists
{
    /// <summary>
    /// The lists in the order the pruning task works through them: <c>+0x464</c> (72 entries), <c>+0x644</c> (8), <c>+0x704</c> (8), <c>+0x614</c> (8),
    /// <c>+0x674</c> (24), <c>+0x734</c> (64), and <c>+0x914</c> (72).
    /// </summary>
    public SiteList[] All { get; } =
    [
        new(0x464, 72, SiteListRule.Small),
        new(0x644, 8, SiteListRule.Small),
        new(0x704, 8, SiteListRule.Small),
        new(0x614, 8, SiteListRule.Wide),
        new(0x674, 24, SiteListRule.Wide),
        new(0x734, 64, SiteListRule.Wide),
        new(0x914, 72, SiteListRule.Enemy),
    ];

    /// <summary>The entries of each list, in the order of <see cref="All"/>.</summary>
    internal ImmutableArray<ImmutableArray<SiteEntry>> State() =>
        [.. All.Select(list => list.Entries.ToImmutableArray())];

    /// <summary>Takes back the entries <see cref="State"/> gave. Throws <see cref="System.ArgumentException"/> where a list has more or fewer.</summary>
    internal void Restore(ImmutableArray<ImmutableArray<SiteEntry>> lists)
    {
        StateList.Check(lists, All.Length, nameof(OpponentState.Sites));
        for (var at = 0; at < All.Length; at++)
        {
            StateList.Take(lists[at], All[at].Entries, nameof(OpponentState.Sites));
        }
    }
}
