using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// Makes knights of the player's waiting jobless settlers (<see cref="CommandKind.Recruit"/>, the routine <c>0x447770</c>,
/// <c>docs/rules/computer-settings.md</c>): in table order, each jobless settler that waits in the castle takes a sword and a shield and
/// becomes a knight of level 0, until the count is made or a settler, a sword, or a shield is short. The castle's list entry of the jobless
/// is cleared with the settler it named.
/// </summary>
public sealed class RecruitHandler(
    SettlerTable settlers,
    StorageTable storages,
    PlayerBlocks players,
    GameHistory history,
    Causes causes
) : ICommandHandler
{
    /// <inheritdoc/>
    public int Kind => CommandKind.Recruit;

    /// <inheritdoc/>
    public bool Handle(Command command)
    {
        if (command.Value is not (>= 1 and <= ushort.MaxValue) || command.Word is not null)
        {
            return false;
        }

        var storage = storages.Of(command.Player);
        var left = command.Value.Value;
        var made = 0;
        for (var slot = 1; slot < settlers.Count && left > 0; slot++)
        {
            var settler = settlers[slot];
            if (
                settler.Player != command.Player
                || settler.Job is not Jobless
                || settler.Activity is not WaitsInCastle
                || storage.Count(Good.Sword) == 0
                || storage.Count(Good.Shield) == 0
            )
            {
                continue;
            }

            storage.Take(Good.Sword);
            storage.Take(Good.Shield);
            if (storage.Entry(new Jobless()) == slot)
            {
                storage.Entry(new Jobless()) = 0;
            }

            settler.TakeUp(new Knight(0));
            players.KnightMade(command.Player);
            history.RecordSettler(slot, EventType.KnightRecruited, causes.Command(history.SettlerId(slot)));
            left--;
            made++;
        }

        return made > 0;
    }
}
