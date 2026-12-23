using System;
using System.Collections.Immutable;

namespace OpenSettlers.Domain.World;

/// <summary>
/// The table the computer opponent's ring searches read (<c>0x479213</c>, <c>docs/rules/computer-survey.md</c>): one byte for each object code, 0 to
/// 127. A byte from 1 to 127 is the byte offset of the counter that the search adds a ring's weight to; 0 counts nothing (a node with no object
/// counts the terrain instead, where a search reads it); a byte with bit 7 set sends the search to the building's type, whose counter it
/// adds to. The original's table counts the flag, the buildings, the trees, the stones, and the plants in counters of their own.
/// </summary>
public sealed class ObjectCounterTable
{
    /// <summary>The number of entries, one for each object code.</summary>
    public const int Count = 128;

    /// <summary>The value that sends a search to the type of the building on the node.</summary>
    public const byte Building = 0x80;

    readonly ImmutableArray<byte> _offsets;

    /// <summary>Creates the table from its 128 entries.</summary>
    /// <exception cref="ArgumentException">Where the table does not hold 128 entries.</exception>
    public ObjectCounterTable(byte[] offsets)
    {
        if (offsets.Length != Count)
        {
            throw new ArgumentException($"The object counter table holds {Count} bytes.", nameof(offsets));
        }

        _offsets = [.. offsets];
    }

    /// <summary>The entry of an object code, 0 to 127.</summary>
    public byte this[int code] => _offsets[code];

    /// <summary>The entries in the order of the codes.</summary>
    public ImmutableArray<byte> Entries => _offsets;
}
