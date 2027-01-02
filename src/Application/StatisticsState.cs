using System.Collections.Generic;
using System.Collections.Immutable;
using OpenSettlers.Domain;

namespace OpenSettlers.Application;

/// <summary>
/// The whole state of the <see cref="Statistics"/> as values: what a save holds of them and what <see cref="Statistics.Restore"/> takes back.
/// </summary>
public sealed record StatisticsState
{
    /// <summary>The number of the player who won, or null while none has (the word <c>+0x5e</c>).</summary>
    public required int? Winner { get; init; }

    /// <summary>The clock value of the last share check that fell due (the word <c>+0x20e</c>).</summary>
    public required ushort SharesStamp { get; init; }

    /// <summary>The clock value of the last goods turn that fell due (the word <c>+0x210</c>).</summary>
    public required ushort GoodsStamp { get; init; }

    /// <summary>The place of the newest entry in the share rings of each <see cref="StatisticsSpacing"/> (the words <c>+0x320</c> to <c>+0x326</c>).</summary>
    public required ImmutableArray<int> SharePositions { get; init; }

    /// <summary>The entries of the ring before it that each ring after the first still skips (the words <c>+0x328</c> to <c>+0x32c</c>).</summary>
    public required ImmutableArray<int> ShareCountdowns { get; init; }

    /// <summary>The place of the newest entry in the production rings (the word <c>+0x32e</c>).</summary>
    public required int ProductionPosition { get; init; }

    /// <summary>The share rings, one after the other: by player, then category, then spacing, each with <see cref="Statistics.ShareEntries"/> entries.</summary>
    public required ImmutableArray<byte> Shares { get; init; }

    /// <summary>The count of each good made since the last goods turn, by player.</summary>
    public required IReadOnlyDictionary<Good, ImmutableArray<byte>> Made { get; init; }

    /// <summary>The production rings of each good, one after the other by player, each with <see cref="Statistics.ProductionEntries"/> entries.</summary>
    public required IReadOnlyDictionary<Good, ImmutableArray<byte>> Production { get; init; }
}
