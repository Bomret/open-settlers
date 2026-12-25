namespace OpenSettlers.Application.Testing;

// The game setups the tests of the second party start from.
public static class Setups
{
    /// <summary>Player 0 and a second party, the setup the mission start gives (<c>0x41eeeb</c>).</summary>
    public static GameStart WithSecondParty() =>
        new() { Players = [new PlayerSetup { Player = 0 }, new PlayerSetup { Player = 1, SecondParty = true }] };

    /// <summary>
    /// <see cref="WithSecondParty"/> for a world that replays an emulator recording whose player 0 is out of the game
    /// (<see cref="GameStart.Replay"/>): every verb but <c>supply</c> runs no settler supply, so player 0's byte 2 bit 6 stays clear.
    /// </summary>
    public static GameStart ReplayWithSecondParty() =>
        new()
        {
            Players =
            [
                new PlayerSetup { Player = 0, OutOfGame = true },
                new PlayerSetup { Player = 1, SecondParty = true },
            ],
            WithoutSettlerDummy = true,
        };

    /// <summary>
    /// Player 0 and player 1, both players of the game that a replay leaves out of it (<see cref="GameStart.Replay"/>): player 1 can place a castle, which
    /// a second party cannot, and so can be the castle that the other player captures.
    /// </summary>
    public static GameStart ReplayWithTwoPlayersOutOfGame() =>
        new()
        {
            Players =
            [
                new PlayerSetup { Player = 0, OutOfGame = true },
                new PlayerSetup { Player = 1, OutOfGame = true },
            ],
            WithoutSettlerDummy = true,
        };
}
