using System.Linq;

namespace OpenSettlers.Simulation;

// The emergency program of every player and the countdowns of the settler pass that run for computer players alone
// (docs/rules/emergency-program.md, docs/rules/computer-player.md).
public sealed partial class PlayerBlocks
{
    readonly EmergencyState[] _emergency =
    [
        .. Enumerable.Range(0, Territory.Players).Select(_ => new EmergencyState()),
    ];
    readonly ComputerCountdowns[] _countdowns =
    [
        .. Enumerable.Range(0, Territory.Players).Select(_ => new ComputerCountdowns()),
    ];

    /// <summary>The emergency program of the player (the bytes <c>+0x163</c> to <c>+0x16c</c> of its block).</summary>
    public EmergencyState Emergency(int player) => _emergency[Territory.CheckPlayer(player)];

    /// <summary>The countdowns of the player the settler pass runs down (the words <c>+0x1b0</c>, <c>+0x1b2</c>, and <c>+0x170</c>).</summary>
    public ComputerCountdowns Countdowns(int player) => _countdowns[Territory.CheckPlayer(player)];

    /// <summary>
    /// The countdowns of <c>Player_MakeSettlers</c> (<c>0x428a75</c>) for each player in the game, in player order: where the player's byte 2
    /// has bit 7 (the computer player's test, <see cref="IsComputer"/>) the words <c>+0x1b2</c> and <c>+0x1b0</c> count down to 0; where it has
    /// bit 2 (<see cref="ComputerCountdowns.SurgeRuns"/>) the word <c>+0x170</c> counts down by one, and the bits that name its stretch change at
    /// 0 and at <c>0x3ff</c>.
    /// </summary>
    public void StepCountdowns()
    {
        for (var player = 0; player < Territory.Players; player++)
        {
            if (!HasGameBit(player))
            {
                continue;
            }

            var countdowns = _countdowns[player];
            if (IsComputer(player))
            {
                countdowns.StepWords();
            }

            countdowns.StepSurge();
        }
    }
}
