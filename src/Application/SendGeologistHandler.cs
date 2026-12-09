using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// Sends a geologist to the flag on the node (<see cref="CommandKind.SendGeologist"/>): the castle's request for a worker of the job, with the
/// flag as the place he goes to (<c>docs/rules/geologist.md</c>).
/// </summary>
public sealed class SendGeologistHandler(
    RuleTables tables,
    Map map,
    StorageTable storages,
    CastleRoster roster,
    GameHistory history,
    Causes causes
) : ICommandHandler
{
    /// <inheritdoc/>
    public int Kind => CommandKind.SendGeologist;

    /// <inheritdoc/>
    public bool Handle(Command command)
    {
        ref var node = ref map.At(command.X, command.Y);
        if (
            storages.Of(command.Player).Castle is null
            || !tables.ClassOf(node.Object).IsFlag
            || node.Owner != Owner.Player(command.Player)
            || tables.Get<WorkerRequest>(new Geologist()) is not { } request
        )
        {
            return false;
        }

        var slot = roster.RequestGeologist(node.LinkedSlot, request);
        if (slot < 0)
        {
            return false;
        }

        var flag = history.FlagId(node.LinkedSlot);
        var cause = causes.Command(flag);
        history.RecordSettler(slot, EventType.GeologistSent, cause, flag.ToString());
        history.RecordFlag(node.LinkedSlot, EventType.GeologistSent, cause, history.SettlerId(slot).ToString());

        return true;
    }
}
