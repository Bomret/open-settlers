namespace OpenSettlers.Domain.Transport;

/// <summary>The whole state of a place for goods on a flag (<see cref="WaitingGood"/>) as values.</summary>
public readonly record struct FlagPlaceState
{
    /// <inheritdoc cref="WaitingGood.Good"/>
    public required Good Good { get; init; }

    /// <inheritdoc cref="WaitingGood.Destination"/>
    public required int? Destination { get; init; }

    /// <inheritdoc cref="WaitingGood.Way"/>
    public required Direction? Way { get; init; }
}
