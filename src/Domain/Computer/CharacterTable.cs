using System;
using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Domain.Computer;

/// <summary>
/// The six words a computer player copies into its block for its character (<c>0x420ba0</c>, <c>docs/rules/computer-player.md</c>): the original's
/// routine reads one word of each of six tables of 11 words, by the character. The words stand in the order of the player block's
/// offsets <c>+0x18e</c>, <c>+0x190</c>, <c>+0x192</c>, <c>+0x194</c>, <c>+0x196</c>, and <c>+0x198</c>. They cap the player's military level, weigh
/// its attacks, mask the attack targets it may choose, and cap its drive to expand; the slices that read them name each word.
/// </summary>
public sealed class CharacterTable
{
    /// <summary>The number of words a character has.</summary>
    public const int Words = 6;

    readonly ImmutableArray<ImmutableArray<ushort>> _rows;

    /// <summary>Creates the table from one row of six words for each character 1 to 11, in the order of the characters.</summary>
    /// <exception cref="ArgumentException">Where there are not 11 rows of six words.</exception>
    public CharacterTable(ushort[][] rows)
    {
        if (rows.Length != Character.Last || rows.Any(row => row.Length != Words))
        {
            throw new ArgumentException(
                $"The character table holds {Character.Last} rows of {Words} words.",
                nameof(rows)
            );
        }

        _rows = [.. rows.Select(row => row.ToImmutableArray())];
    }

    /// <summary>The six words of <paramref name="character"/>, in the order of the offsets <c>+0x18e</c> to <c>+0x198</c>.</summary>
    public ImmutableArray<ushort> Of(Character character) => _rows[character.Value - Character.First];
}
