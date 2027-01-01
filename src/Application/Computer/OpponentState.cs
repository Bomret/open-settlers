using System.Collections.Immutable;

namespace OpenSettlers.Application.Computer;

/// <summary>What a computer opponent keeps between its turns, as values: its <see cref="OpponentFields"/> and its <see cref="GoalLists"/>.</summary>
public sealed record OpponentState
{
    /// <summary>The goal lists: the eight entries of each goal, one goal after the other.</summary>
    public required ImmutableArray<GoalEntry> Goals { get; init; }

    /// <inheritdoc cref="OpponentFields.StartStock"/>
    public required byte StartStock { get; init; }

    /// <inheritdoc cref="OpponentFields.SiteBits"/>
    public required byte SiteBits { get; init; }

    /// <summary>The words of the four arrays of counters, one array after the other.</summary>
    public required ImmutableArray<ushort> Counters { get; init; }

    /// <inheritdoc cref="OpponentFields.ExecutorCount"/>
    public required ushort ExecutorCount { get; init; }

    /// <inheritdoc cref="OpponentFields.ReviewCursor"/>
    public required ushort ReviewCursor { get; init; }

    /// <inheritdoc cref="OpponentFields.GoalTimers"/>
    public required ImmutableArray<ushort> GoalTimers { get; init; }

    /// <inheritdoc cref="OpponentFields.Ratios"/>
    public required ImmutableArray<ushort> Ratios { get; init; }

    /// <inheritdoc cref="OpponentFields.Waiting"/>
    public required ImmutableArray<ushort> Waiting { get; init; }

    /// <inheritdoc cref="OpponentFields.Stock"/>
    public required ImmutableArray<ushort> Stock { get; init; }

    /// <inheritdoc cref="OpponentFields.Needs"/>
    public required ImmutableArray<ushort> Needs { get; init; }

    /// <inheritdoc cref="OpponentFields.BuildThreshold"/>
    public required ushort BuildThreshold { get; init; }

    /// <inheritdoc cref="OpponentFields.Road"/>
    public required RoadSearchState Road { get; init; }

    /// <inheritdoc cref="OpponentFields.MilitaryLevel"/>
    public required ushort MilitaryLevel { get; init; }

    /// <inheritdoc cref="OpponentFields.KnightTotal"/>
    public required ushort KnightTotal { get; init; }

    /// <summary>The eight entries of the list of captured flags; null for an empty one.</summary>
    public required ImmutableArray<(int X, int Y)?> Captured { get; init; }

    /// <inheritdoc cref="OpponentFields.ScanCursor"/>
    public required int ScanCursor { get; init; }

    /// <summary>The entries of each site list, in the order of <see cref="SiteLists.All"/>.</summary>
    public required ImmutableArray<ImmutableArray<SiteEntry>> Sites { get; init; }
}
