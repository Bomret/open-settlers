using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// Makes knights of the player's waiting jobless settlers (<see cref="CommandKind.Recruit"/>, the routine <c>0x447770</c>,
/// <c>docs/rules/computer-settings.md</c>): in table order, each jobless settler that waits in a storage takes a sword and a shield of that
/// storage and becomes a knight of level 0, until the count is made or a settler, a sword, or a shield is short. The storage's list head of the
/// jobless is cleared and its count of settlers without a job falls each time a knight is made, whichever settler the head names, and the head is
/// kept where none is made.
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

        var left = command.Value.Value;
        for (var slot = 1; slot < settlers.Count && left > 0; slot++)
        {
            var settler = settlers[slot];
            if (
                settler.Player != command.Player
                || settler.Job is not Jobless
                || settler.Activity is not WaitsInCastle waits
                || !storages.IsUsed(waits.Storage)
            )
            {
                continue;
            }

            var storage = storages[waits.Storage];
            if (storage.Count(Good.Sword) == 0 || storage.Count(Good.Shield) == 0)
            {
                continue;
            }

            storage.Take(Good.Sword);
            storage.Take(Good.Shield);
            storage.Entry(new Jobless()) = 0;
            // The word is 16 bits: a storage whose count is 0 wraps to 0xffff (recording recruit-mixed-0).
            storage.JoblessCount = (ushort)(storage.JoblessCount - 1);
            settler.TakeUp(new Knight(0));
            players.KnightMade(command.Player);
            history.RecordSettler(slot, EventType.KnightRecruited, causes.Command(history.SettlerId(slot)));
            left--;
        }

        return left < command.Value.Value;
    }
}
