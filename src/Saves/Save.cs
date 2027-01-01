namespace OpenSettlers.Saves;

/// <summary>What a save slot's file holds of one game: its full state (ADR 0030), and what a person knows the game by.</summary>
public sealed record Save
{
    /// <summary>The name the save slot list shows; any text.</summary>
    public required string Name { get; init; }

    /// <summary>The world number of the game's map, as the seed bar shows it; the state holds the map's size.</summary>
    public required string WorldNumber { get; init; }

    /// <summary>The state the game goes on from.</summary>
    public required GameState State { get; init; }

    /// <summary>The save of a running game, named by its world number and its game time.</summary>
    /// <param name="worldNumber">The world number, as the seed bar shows it.</param>
    /// <param name="state">The game's state between two ticks.</param>
    public static Save Of(string worldNumber, GameState state) =>
        new()
        {
            Name = $"{worldNumber}, {GameTime.Of(state.TickCount)}",
            WorldNumber = worldNumber,
            State = state,
        };
}
