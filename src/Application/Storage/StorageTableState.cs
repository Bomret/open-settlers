using System.Collections.Immutable;

namespace OpenSettlers.Application.Storage;

/// <summary>The whole state of a <see cref="StorageTable"/> as values.</summary>
public sealed record StorageTableState
{
    /// <summary>The item of each slot in order; null for a free slot.</summary>
    public required ImmutableArray<StorageItemState?> Items { get; init; }

    /// <summary>The items outside the table that a player with no storage reads, by the player's number.</summary>
    public required ImmutableArray<StorageItemState> Outside { get; init; }

    /// <inheritdoc cref="StorageTable.Limit"/>
    public required int Limit { get; init; }
}
