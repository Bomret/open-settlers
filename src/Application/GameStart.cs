using System.Collections.Generic;
using OpenSettlers.Domain;

namespace OpenSettlers.Application;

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
    /// <c>+0x162</c> of its block (<c>docs/rules/castle.md</c>, "The start stock"). It sets the goods of the player's castle, and
    /// a computer player's goal condition 24 picks its last factors by it (<see cref="OpponentFields.StartStock"/>), as the original's one
    /// byte does for both. Null where the setup names none: the player then takes the level the game is created with.
    /// </summary>
    public byte? StockLevel { get; init; }

    /// <summary>
    /// The player's settler rate, 0 to 40, which sets how often its settler supply makes a settler (<see cref="Settlers.SettlerSupply"/>,
    /// <c>docs/rules/new-settlers.md</c>). A game with the supply refuses any other rate. Null where the setup names none: the player then
    /// takes the rate the game is created with.
    /// </summary>
    public byte? SettlerRate { get; init; }

    /// <summary>
    /// Whether the player's byte 2 bit 6 ("in the game") stays clear although it gives commands. The emulator verbs that run without the
    /// settler supply (<c>construct</c>, <c>remove</c>, <c>goods</c>, among others) call neither the player setup <c>0x42055e</c> nor the supply's
    /// start, so the original's player check <c>0x42abed</c> returns at once for their player and its castle starts no emergency program
    /// (<c>docs/rules/emergency-program.md</c>). A world that replays such a recording sets it. A game of play never does, and a computer
    /// player cannot, since its bit 7 comes with bit 6, and a second party cannot, since it is already outside the game. The setup refuses both.
    /// </summary>
    public bool OutOfGame { get; init; }
}

/// <summary>
/// The game's setup: the players it names, the economy players in the game and any second party, fixed when the game starts, as the
/// original's player setup (<c>0x42055e</c>) fixes them.
/// </summary>
public sealed record GameStart
{
    /// <summary>The setup of a game of one player: player 0, an economy player.</summary>
    public static GameStart Default { get; } = new() { Players = [new PlayerSetup { Player = 0 }] };

    /// <summary>
    /// The setup of a world that replays an emulator recording whose player is out of the game (<see cref="PlayerSetup.OutOfGame"/>) and that
    /// ran without the settler table's dummy (<see cref="WithoutSettlerDummy"/>): player 0 alone.
    /// </summary>
    public static GameStart Replay { get; } =
        new() { Players = [new PlayerSetup { Player = 0, OutOfGame = true }], WithoutSettlerDummy = true };

    /// <summary>The players the setup names, each once: the economy players in the game and any second party.</summary>
    public required IReadOnlyList<PlayerSetup> Players { get; init; }

    /// <summary>
    /// The state's word <c>+0x5a</c> where a replayed emulator recording writes it itself (the click <c>z@</c> of the verb <c>gold</c>, which runs no
    /// <c>0x421cdc</c>): the share is this word, whoever is in the game. Null, as in every game of play: the players in the game set the share
    /// (<see cref="PlayerBlocks.Share"/>).
    /// </summary>
    public int? MoraleShare { get; init; }

    /// <summary>
    /// Whether the replayed emulator recording ran without the settler table's dummy (the scenario setting <c>dummy=settler</c>), so the first
    /// castle's settler had the slot 0, which a node's settler word reads as nobody (<see cref="Settlers.SettlerMovement.SlotZeroIsNobody"/>). A game
    /// of play never sets it: the original's start takes the dummy (<c>0x421530</c>).
    /// </summary>
    public bool WithoutSettlerDummy { get; init; }
}
