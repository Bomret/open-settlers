using OpenSettlers.Simulation;

namespace OpenSettlers.Application.Testing;

// The game setups the tests of the second party start from.
public static class Setups
{
    /// <summary>Player 0 and a second party, the setup the mission start gives (<c>0x41eeeb</c>).</summary>
    public static GameStart WithSecondParty() =>
        new() { Players = [new PlayerSetup { Player = 0 }, new PlayerSetup { Player = 1, SecondParty = true }] };
}
