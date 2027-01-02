namespace OpenSettlers.Application.Computer;

/// <summary>The whole state of the <see cref="ComputerCountdowns"/> of a player as values.</summary>
public sealed record CountdownState
{
    /// <inheritdoc cref="ComputerCountdowns.First"/>
    public required int First { get; init; }

    /// <inheritdoc cref="ComputerCountdowns.Second"/>
    public required int Second { get; init; }

    /// <inheritdoc cref="ComputerCountdowns.Surge"/>
    public required int Surge { get; init; }

    /// <inheritdoc cref="ComputerCountdowns.SurgeRuns"/>
    public required bool SurgeRuns { get; init; }

    /// <inheritdoc cref="ComputerCountdowns.SurgeEarly"/>
    public required bool SurgeEarly { get; init; }

    /// <inheritdoc cref="ComputerCountdowns.SurgeLate"/>
    public required bool SurgeLate { get; init; }
}
