using System;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// A task of the executor's rotation (<c>docs/rules/computer-executor.md</c>, "The rotation"): one entry the rotation calls with the computer player
/// whose turn it is. A task acts on the game only through the player's commands (ADR 0024, INV-0020).
/// </summary>
/// <param name="name">The task's name, which the commands it sends carry as their cause in the history.</param>
/// <param name="run">The task's entry, called with the player.</param>
public sealed class OpponentTask(string name, Action<int> run)
{
    /// <summary>The task's name.</summary>
    public string Name { get; } = name;

    /// <summary>Runs the task for the player.</summary>
    public void Run(int player) => run(player);

    /// <summary>A task of the original that is not ported yet: it does nothing (<c>docs/rules/computer-executor.md</c>, "The rotation").</summary>
    public static OpponentTask Unported(string name) => new(name, _ => { });
}
