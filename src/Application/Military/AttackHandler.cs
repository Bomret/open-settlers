namespace OpenSettlers.Application.Military;

/// <summary>
/// Sends the attack the command names (<see cref="CommandKind.Attack"/>): the count of knights is the command's value, and no value is
/// the same as a count of none.
/// </summary>
public sealed class AttackHandler(AttackLaunch launch) : ICommandHandler
{
    /// <inheritdoc/>
    public int Kind => CommandKind.Attack;

    /// <inheritdoc/>
    public bool Handle(Command command) =>
        command.Value is { } count && launch.Launch(command.Player, command.X, command.Y, count);
}
