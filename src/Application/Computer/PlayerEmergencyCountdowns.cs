using System;
using System.Linq;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The emergency program of every player and the countdowns of the settler pass (<c>docs/rules/emergency-program.md</c>,
/// <c>docs/rules/computer-player.md</c>). <see cref="PlayerBlocks"/> holds it and states what each member does.
/// </summary>
sealed class PlayerEmergencyCountdowns
{
    readonly EmergencyState[] _emergency =
    [
        .. Enumerable.Range(0, Territory.Players).Select(_ => new EmergencyState()),
    ];
    readonly ComputerCountdowns[] _countdowns =
    [
        .. Enumerable.Range(0, Territory.Players).Select(_ => new ComputerCountdowns()),
    ];

    public EmergencyState Emergency(int player) => _emergency[Territory.CheckPlayer(player)];

    public ComputerCountdowns Countdowns(int player) => _countdowns[Territory.CheckPlayer(player)];

    public void StepCountdowns(Func<int, bool> hasGameBit, Func<int, bool> isComputer)
    {
        for (var player = 0; player < Territory.Players; player++)
        {
            if (!hasGameBit(player))
            {
                continue;
            }

            var countdowns = _countdowns[player];
            if (isComputer(player))
            {
                countdowns.StepWords();
            }

            countdowns.StepSurge();
        }
    }
}
