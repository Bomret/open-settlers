using System;
using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Domain.Military;

/// <summary>
/// The tables that shape the blows of a fight (<c>0x4321ff</c>, <c>docs/rules/military-fight.md</c>, "The blows"): eight sequences of blow
/// values, the number of poses each blow value draws from, and the poses themselves. The blows decide when a fight ends and how the two knights
/// look, never who wins, but each blow draws twice from the game's generator, so the tables are part of the order of draws (INV-0002). The
/// History Edition source reads them from the program; the basic set states stand-ins (<see cref="StandIn"/>).
/// </summary>
public sealed class FightBlows
{
    /// <summary>The number of sequences (<c>0x43217f</c>): the second draw of a fight picks one by <c>r &amp; 0x70</c>.</summary>
    public const int Sequences = 8;

    /// <summary>The size of a sequence and of a row of poses in bytes.</summary>
    public const int RowSize = 16;

    /// <summary>The number of blow values: 0 to 4.</summary>
    public const int Values = 5;

    /// <summary>The first value that ends a sequence: an entry with its top bit set (the program writes 0xff).</summary>
    public const int EndOfSequence = 0x80;

    readonly ImmutableArray<byte> _sequences;
    readonly ImmutableArray<byte> _choices;
    readonly ImmutableArray<byte> _poses;

    /// <summary>
    /// Creates the tables from the program's bytes: <paramref name="sequences"/> (eight rows of 16), <paramref name="choices"/> (one byte for
    /// each blow value), and <paramref name="poses"/> (a row of 16 for each blow value; a pose is the frame offset of the winner in the high
    /// nibble and of the loser in the low nibble).
    /// </summary>
    /// <exception cref="ArgumentException">Where a table has another size, a sequence has no end, or a blow value has more choices than its row holds.</exception>
    public FightBlows(byte[] sequences, byte[] choices, byte[] poses)
    {
        if (sequences.Length != Sequences * RowSize || choices.Length != Values || poses.Length != Values * RowSize)
        {
            throw new ArgumentException(
                "A fight's tables hold 8 sequences of 16, 5 choice counts, and 5 rows of 16 poses."
            );
        }

        for (var row = 0; row < Sequences; row++)
        {
            if (!sequences.Skip(row * RowSize).Take(RowSize).Any(entry => entry >= EndOfSequence))
            {
                throw new ArgumentException($"The blow sequence {row} has no end.", nameof(sequences));
            }
        }

        if (choices.Any(count => count == 0 || count > RowSize))
        {
            throw new ArgumentException("A blow value draws from 1 to 16 poses.", nameof(choices));
        }

        _sequences = [.. sequences];
        _choices = [.. choices];
        _poses = [.. poses];
    }

    /// <summary>
    /// **Stand-in** for a set that states no blows of its own (the basic set, a test's bare tables): every sequence is the blows 0 to 4 and
    /// back, every blow value has one pose, and the winner's and the loser's frame offsets are the value itself.
    /// </summary>
    public static FightBlows StandIn { get; } = new(StandInSequences(), [1, 1, 1, 1, 1], StandInPoses());

    /// <summary>The blow value at the index of the sequence; <see cref="EndOfSequence"/> or more where the sequence ends.</summary>
    public int Blow(int sequence, int index) => _sequences[(sequence * RowSize) + index];

    /// <summary>The number of poses a blow of the value draws from.</summary>
    public int Choices(int value) => _choices[value];

    /// <summary>The pose of the blow's value at the pick: the winner's frame offset in the high nibble, the loser's in the low.</summary>
    public int Pose(int value, int pick) => _poses[(value * RowSize) + pick];

    static byte[] StandInSequences()
    {
        byte[] row = [0, 1, 2, 3, 4, 3, 2, 1, 0, 0xff, 0, 0, 0, 0, 0, 0];
        var all = new byte[Sequences * RowSize];
        for (var sequence = 0; sequence < Sequences; sequence++)
        {
            row.CopyTo(all, sequence * RowSize);
        }

        return all;
    }

    static byte[] StandInPoses()
    {
        var poses = new byte[Values * RowSize];
        for (var value = 0; value < Values; value++)
        {
            poses[value * RowSize] = (byte)((value << 4) | value);
        }

        return poses;
    }
}
