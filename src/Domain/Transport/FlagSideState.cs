namespace OpenSettlers.Domain.Transport;

/// <summary>The whole state of a <see cref="FlagSide"/> as values.</summary>
public readonly record struct FlagSideState
{
    /// <inheritdoc cref="FlagSide.Length"/>
    public required LengthClass Length { get; init; }

    /// <inheritdoc cref="FlagSide.CarrierOnTheWay"/>
    public required bool CarrierOnTheWay { get; init; }

    /// <inheritdoc cref="FlagSide.Carriers"/>
    public required int Carriers { get; init; }

    /// <inheritdoc cref="FlagSide.HoldsCarrier"/>
    public required bool HoldsCarrier { get; init; }

    /// <inheritdoc cref="FlagSide.FarDirection"/>
    public required Direction FarDirection { get; init; }

    /// <inheritdoc cref="FlagSide.WaitingPlace"/>
    public required int? WaitingPlace { get; init; }
}
