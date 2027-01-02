using System.Collections.Immutable;

namespace OpenSettlers.Application.Computer;

/// <summary>The whole state of the <see cref="RoadSearchSettings"/> of a computer player as values.</summary>
public sealed record RoadSearchState
{
    /// <inheritdoc cref="RoadSearchSettings.Mode"/>
    public required int Mode { get; init; }

    /// <inheritdoc cref="RoadSearchSettings.Limit"/>
    public required int Limit { get; init; }

    /// <inheritdoc cref="RoadSearchSettings.Threshold"/>
    public required int Threshold { get; init; }

    /// <inheritdoc cref="RoadSearchSettings.Refill"/>
    public required int Refill { get; init; }

    /// <inheritdoc cref="RoadSearchSettings.WaterRoads"/>
    public required bool WaterRoads { get; init; }

    /// <inheritdoc cref="RoadSearchSettings.Stamped"/>
    public required ImmutableArray<(int X, int Y)> Stamped { get; init; }

    /// <inheritdoc cref="RoadSearchSettings.Far"/>
    public required ImmutableArray<(int X, int Y)> Far { get; init; }

    /// <inheritdoc cref="RoadSearchSettings.Result"/>
    public required int Result { get; init; }
}
