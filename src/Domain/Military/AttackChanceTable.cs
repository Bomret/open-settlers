using System;
using System.Collections.Immutable;

namespace OpenSettlers.Domain.Military;

/// <summary>
/// The table the computer opponent's attack task reads (<c>0x46c240</c>, <c>docs/rules/computer-attack.md</c>): one word for each military level, 0 to
/// 16, that scales the player's chance to attack. The History Edition source reads the original's and the basic set states its own.
/// </summary>
public sealed class AttackChanceTable
{
    /// <summary>The number of entries, one for each military level.</summary>
    public const int Count = 17;

    readonly ImmutableArray<ushort> _words;

    /// <summary>Creates the table from its 17 words.</summary>
    /// <exception cref="ArgumentException">Where the table does not hold 17 words.</exception>
    public AttackChanceTable(ushort[] words)
    {
        if (words.Length != Count)
        {
            throw new ArgumentException($"The attack chance table holds {Count} words.", nameof(words));
        }

        _words = [.. words];
    }

    /// <summary>The entries in the order of the levels.</summary>
    public ImmutableArray<ushort> Words => _words;
}
