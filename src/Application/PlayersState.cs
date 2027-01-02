using System.Collections.Immutable;

namespace OpenSettlers.Application;

/// <summary>The whole state of the <see cref="PlayerBlocks"/> as values.</summary>
public sealed record PlayersState
{
    /// <summary>The clock at the last decay of the computer players' goal timers.</summary>
    public required ushort DecayClock { get; init; }

    /// <summary>Each player's block by its number.</summary>
    public required ImmutableArray<PlayerState> Blocks { get; init; }
}
