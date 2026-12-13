using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The two seams of the removal that a building taken down reaches, for a bench with no carrier and no road: the carriers take nothing, and
// the priority of a good is its code.
sealed class NoCarriers : IRoadCarriers
{
    public void ForgetCause(Road road) { }

    public void CarryCause(Road road, Cause command) { }

    public void Claim(int slot, Settler settler) { }
}

sealed class CodePriorities : ITransportPriorities
{
    public int TransportPriority(Good good) => TestCatalog.CodeOf(good);
}

// The blocks of a game of player 0, a person, and player 1, a computer player or a second person.
static class TestPlayers
{
    public static PlayerBlocks Blocks(bool computer) =>
        new(
            new Dictionary<MilitarySetting, int>(),
            new GameStart
            {
                Players =
                [
                    new PlayerSetup { Player = 0 },
                    computer
                        ? new PlayerSetup
                        {
                            Player = 1,
                            Computer = new ComputerPlayer
                            {
                                Character = new Character { Value = 1 },
                                Intelligence = new Intelligence { Value = 0 },
                            },
                        }
                        : new PlayerSetup { Player = 1 },
                ],
            },
            characters: new CharacterTable([.. Enumerable.Range(0, 11).Select(_ => new ushort[CharacterTable.Words])])
        );
}
