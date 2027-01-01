using System.Collections.Immutable;

namespace OpenSettlers.Domain.World;

/// <summary>The whole state of a <see cref="Map"/> as values: <see cref="Map.State"/> takes it and a new map is built from it.</summary>
public sealed record MapState
{
    /// <inheritdoc cref="Map.Size"/>
    public required MapSize Size { get; init; }

    /// <summary>The nodes in row-major order, each a copy.</summary>
    public required ImmutableArray<Node> Nodes { get; init; }

    /// <summary>The random generator as the map's generation left it (<see cref="Map.Generator"/>). The game's own generator has gone on from it.</summary>
    public required RandomGenerator Generator { get; init; }

    /// <inheritdoc cref="Map.Resource1Total"/>
    public required int Resource1Total { get; init; }
}
