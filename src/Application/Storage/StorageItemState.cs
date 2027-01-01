using System.Collections.Immutable;

namespace OpenSettlers.Application.Storage;

/// <summary>The whole state of a <see cref="StorageItem"/> as values.</summary>
public sealed record StorageItemState
{
    /// <inheritdoc cref="StorageItem.Player"/>
    public required int Player { get; init; }

    /// <inheritdoc cref="StorageItem.Slot"/>
    public required int Slot { get; init; }

    /// <inheritdoc cref="StorageItem.BuildingSlot"/>
    public required int BuildingSlot { get; init; }

    /// <inheritdoc cref="StorageItem.FlagSlot"/>
    public required int FlagSlot { get; init; }

    /// <inheritdoc cref="StorageItem.JoblessCount"/>
    public required ushort JoblessCount { get; init; }

    /// <inheritdoc cref="StorageItem.GoodsSwitch"/>
    public required SwitchMode GoodsSwitch { get; init; }

    /// <inheritdoc cref="StorageItem.SettlersSwitch"/>
    public required SwitchMode SettlersSwitch { get; init; }

    /// <inheritdoc cref="StorageItem.LeavingCount"/>
    public required int LeavingCount { get; init; }

    /// <inheritdoc cref="StorageItem.FirstOutstanding"/>
    public required OutstandingSlot FirstOutstanding { get; init; }

    /// <inheritdoc cref="StorageItem.SecondOutstanding"/>
    public required OutstandingSlot SecondOutstanding { get; init; }

    /// <summary>The slot of the settler that waits first for each job; no entry for a job nobody waits for.</summary>
    public required ImmutableDictionary<Job, int> Waiting { get; init; }

    /// <summary>The count of each good of the catalog; empty for an item that holds no stock yet.</summary>
    public required ImmutableDictionary<Good, int> Stock { get; init; }
}
