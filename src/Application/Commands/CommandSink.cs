using System;

namespace OpenSettlers.Application.Commands;

/// <summary>
/// The command sink of the computer opponent (ADR 0024, INV-0020, <c>docs/rules/computer-executor.md</c>, "The command sink"): a command of a computer
/// player applies at once, in the tick and pass it is sent, through the game's handlers, and the sink tells whether the rules refused it. It never
/// enqueues into the <see cref="CommandQueue"/>, so a replay from the seed, the layout, and the person's commands alone gives the same game. The sink keeps
/// the checks of a person's command (the player in the game, no second party, the node on the map) and refuses the command of any player that is no
/// computer player, player 0 and a second party included.
/// </summary>
/// <param name="players">The player blocks: which players are computer players.</param>
/// <param name="tick">The tick the pass runs in.</param>
/// <param name="apply">The game's application of a command with the cause the history records.</param>
public sealed class CommandSink(PlayerBlocks players, Func<long> tick, Func<Command, string, bool> apply)
{
    /// <summary>
    /// Sends the command of <paramref name="command"/>'s player, whose <see cref="Command.Tick"/> is the tick now, and tells whether the rules
    /// applied it. A refused command changes nothing. <paramref name="cause"/> names the goal or task that sent it: the history records it, no rule
    /// and no digest reads it.
    /// </summary>
    public bool Send(Command command, string cause) =>
        players.IsComputer(command.Player) && apply(command with { Tick = tick() }, cause);
}
