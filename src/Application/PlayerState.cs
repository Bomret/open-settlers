using System.Collections.Immutable;
using OpenSettlers.Domain;

namespace OpenSettlers.Application;

/// <summary>The state of one player's block (<see cref="PlayerBlocks"/>) as values.</summary>
public sealed record PlayerState
{
    /// <inheritdoc cref="PlayerBlocks.Weight"/>
    public required uint Weight { get; init; }

    /// <inheritdoc cref="PlayerBlocks.Strength"/>
    public required int Strength { get; init; }

    /// <inheritdoc cref="PlayerBlocks.KnightsAt"/>
    public required ImmutableArray<int> KnightsAt { get; init; }

    /// <inheritdoc cref="PlayerBlocks.GoldInBuildings"/>
    public required int GoldInBuildings { get; init; }

    /// <inheritdoc cref="PlayerBlocks.GoldRoom"/>
    public required int GoldRoom { get; init; }

    /// <inheritdoc cref="PlayerBlocks.CastleGold"/>
    public required int CastleGold { get; init; }

    /// <inheritdoc cref="PlayerBlocks.JoblessCountdown"/>
    public required int JoblessCountdown { get; init; }

    /// <inheritdoc cref="PlayerBlocks.Morale"/>
    public required Morale Morale { get; init; }

    /// <inheritdoc cref="PlayerBlocks.StrengthRatio"/>
    public required int StrengthRatio { get; init; }

    /// <inheritdoc cref="PlayerBlocks.GoldTotal"/>
    public required int GoldTotal { get; init; }

    /// <inheritdoc cref="PlayerBlocks.MoraleAdjustment"/>
    public required short MoraleAdjustment { get; init; }

    /// <inheritdoc cref="PlayerBlocks.CastleSettler"/>
    public required int CastleSettler { get; init; }

    /// <inheritdoc cref="PlayerBlocks.FreedCastleItem"/>
    public required StorageItemState? FreedCastleItem { get; init; }

    /// <inheritdoc cref="PlayerBlocks.Defenders"/>
    public required int Defenders { get; init; }

    /// <summary>The value of each military setting.</summary>
    public required ImmutableDictionary<MilitarySetting, int> Military { get; init; }

    /// <summary>The word of each distribution setting.</summary>
    public required ImmutableDictionary<DistributionSetting, ushort> Distribution { get; init; }

    /// <inheritdoc cref="PlayerBlocks.ExecutorState"/>
    public required int ExecutorState { get; init; }

    /// <summary>The player's castle, or null while it has placed none.</summary>
    public required Castle? Castle { get; init; }

    /// <summary>The emergency program.</summary>
    public required EmergencyProgramState Emergency { get; init; }

    /// <summary>The countdowns of the settler pass.</summary>
    public required CountdownState Countdowns { get; init; }

    /// <summary>What the computer opponent keeps; null for a player that is none.</summary>
    public required OpponentState? Opponent { get; init; }
}
