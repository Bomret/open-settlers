namespace OpenSettlers.Application.Computer;

/// <summary>The whole state of an <see cref="EmergencyState"/> as values.</summary>
public sealed record EmergencyProgramState
{
    /// <inheritdoc cref="EmergencyState.Over"/>
    public required bool Over { get; init; }

    /// <inheritdoc cref="EmergencyState.PlankShortage"/>
    public required bool PlankShortage { get; init; }

    /// <inheritdoc cref="EmergencyState.StoneShortage"/>
    public required bool StoneShortage { get; init; }

    /// <inheritdoc cref="EmergencyState.WoodcutterReady"/>
    public required bool WoodcutterReady { get; init; }

    /// <inheritdoc cref="EmergencyState.SawmillReady"/>
    public required bool SawmillReady { get; init; }

    /// <inheritdoc cref="EmergencyState.StonecutterReady"/>
    public required bool StonecutterReady { get; init; }

    /// <inheritdoc cref="EmergencyState.Restricted"/>
    public required bool Restricted { get; init; }

    /// <inheritdoc cref="EmergencyState.Timer"/>
    public required int Timer { get; init; }

    /// <inheritdoc cref="EmergencyState.OwedPlanks"/>
    public required int OwedPlanks { get; init; }

    /// <inheritdoc cref="EmergencyState.OwedStones"/>
    public required int OwedStones { get; init; }

    /// <inheritdoc cref="EmergencyState.FirstWoodcutter"/>
    public required int FirstWoodcutter { get; init; }

    /// <inheritdoc cref="EmergencyState.FirstSawmill"/>
    public required int FirstSawmill { get; init; }

    /// <inheritdoc cref="EmergencyState.FirstStonecutter"/>
    public required int FirstStonecutter { get; init; }
}
