using System.Collections.Immutable;

namespace OpenSettlers.Domain;

/// <summary>
/// What a building type claims of the territory around it (<c>docs/rules/territory.md</c>): a weight for each distance from the
/// building, 0 at the building's own node out to <see cref="Weights"/>.Length - 1 (at most <see cref="MostRadius"/>). A node goes to
/// the player whose buildings weigh most at it, the sum of their weights capped at <see cref="Cap"/>; a weight of
/// <see cref="Full"/> holds the node outright. The distance is the number of steps over the six directions of the node grid.
/// </summary>
public sealed record TerritoryClaim
{
    /// <summary>The weight that holds a node outright: no sum of other weights reaches it.</summary>
    public const int Full = -1;

    /// <summary>The largest sum of weights a player's buildings give a node, below <see cref="Full"/>.</summary>
    public const int Cap = 0x7f;

    /// <summary>The farthest distance a claim reaches, the radius of the window the update works over.</summary>
    public const int MostRadius = 8;

    /// <summary>The weight at each distance from the building, <see cref="Full"/> or 0 to <see cref="Cap"/>; the first is the building's own node.</summary>
    public required ImmutableArray<int> Weights { get; init; }

    /// <summary>The farthest distance the claim reaches.</summary>
    public int Radius => Weights.Length - 1;
}
