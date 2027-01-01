using System.Collections.Immutable;

namespace OpenSettlers.Domain.Transport;

/// <summary>
/// The whole state of a <see cref="Flag"/>, or of a free slot with the item its last flag left, as values: <see cref="Flag.State"/> takes it and a new
/// flag is built from it.
/// </summary>
public sealed record FlagState
{
    /// <inheritdoc cref="Flag.X"/>
    public required int X { get; init; }

    /// <inheritdoc cref="Flag.Y"/>
    public required int Y { get; init; }

    /// <inheritdoc cref="Flag.Player"/>
    public required int Player { get; init; }

    /// <summary>Whether the flag is a storage's (<see cref="Flag.IsStorage"/>). The two marks beside it stand for themselves.</summary>
    public required bool IsStorage { get; init; }

    /// <inheritdoc cref="Flag.AcceptsGoods"/>
    public required bool AcceptsGoods { get; init; }

    /// <inheritdoc cref="Flag.AcceptsSettlers"/>
    public required bool AcceptsSettlers { get; init; }

    /// <inheritdoc cref="Flag.CarrierRequestFailed"/>
    public required bool CarrierRequestFailed { get; init; }

    /// <inheritdoc cref="Flag.NeedsGoodsTurn"/>
    public required bool NeedsGoodsTurn { get; init; }

    /// <summary>The six sides by their direction, 0 to 5.</summary>
    public required ImmutableArray<FlagSideState> Sides { get; init; }

    /// <summary>The two requests by their <see cref="RequestWord"/>.</summary>
    public required ImmutableArray<Request> Requests { get; init; }

    /// <summary>The <see cref="Flag.PlaceCount"/> places for goods.</summary>
    public required ImmutableArray<FlagPlaceState> Places { get; init; }
}
