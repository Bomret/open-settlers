using System.Collections.Generic;
using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// One player of the game as its setup names it (the original's player setup, <c>0x42055e</c>).
/// </summary>
public readonly record struct PlayerSetup
{
    /// <summary>The player's number, 0 to <see cref="Territory.Players"/> - 1.</summary>
    public required int Player { get; init; }

    /// <summary>
    /// Whether the player is a **Second party**: a player whose setup gives it buildings and no castle and that is not in the game (the
    /// player setup <c>0x42055e</c> and the mission start <c>0x41eeeb</c>). Every player in the game is an economy player.
    /// </summary>
    public bool SecondParty { get; init; }

    /// <summary>
    /// The player's character and intelligence where it is a **Computer player**: the player setup marks a player in the game with a
    /// character from 1 to 11 as one (<c>0x42055e</c>). Null for a player a person plays. Player 0 and a second party take none.
    /// </summary>
    public ComputerPlayer? Computer { get; init; }

    /// <summary>
    /// The player's start stock level, 0 to 49: the second byte of its start parameters, which the player setup <c>0x42055e</c> stores at
    /// <c>+0x162</c> of its block (<c>docs/rules/castle.md</c>, "The start stock"). The engine reads it for a computer player, whose goal
    /// condition 24 picks its last factors by it (<see cref="OpponentFields.StartStock"/>). Null where the setup names none: the computer
    /// player then takes the level the game hands its castles (the <c>stockLevel</c> the game is created with), as the original's one byte
    /// does for both.
    /// </summary>
    public byte? StockLevel { get; init; }
}

/// <summary>
/// The game's setup: the players it names, the economy players in the game and any second party, fixed when the game starts, as the
/// original's player setup (<c>0x42055e</c>) fixes them.
/// </summary>
public sealed record GameStart
{
    /// <summary>The setup of a game of one player: player 0, an economy player.</summary>
    public static GameStart Default { get; } = new() { Players = [new PlayerSetup { Player = 0 }] };

    /// <summary>The players the setup names, each once: the economy players in the game and any second party.</summary>
    public required IReadOnlyList<PlayerSetup> Players { get; init; }
}
