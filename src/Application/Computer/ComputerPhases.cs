using System;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The routines of phases 33 to 48 of a game with a computer player (<c>0x4293f6</c>, <c>0x42944d</c>, <c>0x4294a4</c>, and <c>0x4294fb</c>,
/// <c>docs/rules/timing.md</c>). The phase table gives phase 33 + k the routine of player k mod 4. A routine tests the player's block for
/// both bits of a computer player. Where they are set it draws once; a draw below the player's threshold calls the executor's entry and ends the
/// pass, with the phase unchanged. Otherwise the routine adds 1 to the phase and the next player's routine runs in the same pass, and after
/// player 3's the first player's runs again until the phase reaches the phase count, where it becomes 0.
/// </summary>
/// <param name="players">The player blocks: which players are computer players, and their thresholds.</param>
/// <param name="draws">The game's random draws.</param>
/// <param name="executor">The executor's entry (<c>0x46986d</c>), called with the player whose draw was below its threshold.</param>
public sealed class ComputerPhases(PlayerBlocks players, IRandomDraws draws, Action<int> executor)
{
    /// <summary>The first phase whose routines are these.</summary>
    public const int FirstPhase = 33;

    /// <summary>Runs the routines the pass of phase <paramref name="phase"/> (33 to 48) runs, and returns the phase the pass leaves.</summary>
    public int Run(int phase)
    {
        while (true)
        {
            var player = (phase - FirstPhase) % Territory.Players;
            // 0x4293f6: the original tests byte 2 of the block for bit 7 and bit 6, the computer player's marks.
            if (players.IsComputer(player))
            {
                if (draws.Draw() < players.Threshold(player))
                {
                    executor(player);

                    return phase;
                }
            }

            phase++;
            if (phase == players.PhaseCount)
            {
                return 0;
            }
        }
    }
}
