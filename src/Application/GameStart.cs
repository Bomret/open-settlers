using System.Collections.Generic;

namespace OpenSettlers.Simulation;

/// <summary>
/// One player of the game as its setup names it (the original's player setup, <c>0x42055e</c>).
/// </summary>
public readonly record struct PlayerSetup
{
    /// <summary>The player's number, 0 to <see cref="Territory.Players"/> - 1.</summary>
    public required int Player { get; init; }

    /// <summary>
    /// Whether the player is a **Second party**: a player in the game whose setup gives it buildings and no castle (the mission start,
    /// <c>0x41eeeb</c>). Every other player in the game is an economy player.
    /// </summary>
    public bool SecondParty { get; init; }
}

/// <summary>
/// The game's setup: the players in the game and which of them is a second party, fixed when the game starts, as the original's player
/// setup (<c>0x42055e</c>) fixes them.
/// </summary>
public sealed record GameStart
{
    /// <summary>The setup of a game of one player: player 0, an economy player.</summary>
    public static GameStart Default { get; } = new() { Players = [new PlayerSetup { Player = 0 }] };

    /// <summary>The players in the game, each once.</summary>
    public required IReadOnlyList<PlayerSetup> Players { get; init; }

    /// <summary>Player 0 and a second party, the setup the mission start gives (<c>0x41eeeb</c>).</summary>
    public static GameStart WithSecondParty(int player = 1) =>
        new() { Players = [new PlayerSetup { Player = 0 }, new PlayerSetup { Player = player, SecondParty = true }] };
}
