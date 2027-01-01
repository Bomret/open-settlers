namespace OpenSettlers.Domain.Settlers;

/// <summary>
/// The whole state of a <see cref="Settler"/>, or of a free slot (its activity is <see cref="Freed"/>), as values: <see cref="Settler.State"/> takes
/// it and a new settler is built from it. A <see cref="Jobs.Job"/> and an <see cref="Settlers.Activity"/> are values themselves: neither ever changes,
/// and an activity names other things by slot.
/// </summary>
public sealed record SettlerState
{
    /// <inheritdoc cref="Settler.Job"/>
    public required Job Job { get; init; }

    /// <inheritdoc cref="Settler.Player"/>
    public required int Player { get; init; }

    /// <inheritdoc cref="Settler.Frame"/>
    public required int Frame { get; init; }

    /// <inheritdoc cref="Settler.Timer"/>
    public required ushort Timer { get; init; }

    /// <inheritdoc cref="Settler.X"/>
    public required int X { get; init; }

    /// <inheritdoc cref="Settler.Y"/>
    public required int Y { get; init; }

    /// <inheritdoc cref="Settler.Stamp"/>
    public required ushort Stamp { get; init; }

    /// <inheritdoc cref="Settler.Activity"/>
    public required Activity Activity { get; init; }
}
