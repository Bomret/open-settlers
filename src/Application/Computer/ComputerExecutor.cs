using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The computer player's executor (<c>Ai_ExecutorEntry</c>, <c>0x46986d</c>, <c>docs/rules/computer-executor.md</c>): the phases 33 to 48 call it for the
/// player whose draw was below its threshold. It jumps by the executor state: state 0 sites the player's castle (<see cref="CastleSiting"/>), whose placement
/// sets state 1 (<see cref="PlaceCastleHandler"/>), state 1 runs the survey and counts the castle's 24 turns down, state 2
/// counts up and runs the survey on seven of eight turns and the opponent task of the rotation's slot on the eighth, state 3 idles.
/// </summary>
/// <param name="players">The player blocks: the executor state and count.</param>
/// <param name="survey">The survey entry (<c>0x474da3</c>).</param>
/// <param name="rotation">The 16 slots of the rotation, in order.</param>
/// <param name="siting">The turn of state 0 (<c>0x474bf4</c>); null does nothing.</param>
public sealed class ComputerExecutor(
    PlayerBlocks players,
    Action<int> survey,
    IReadOnlyList<OpponentTask> rotation,
    Action<int>? siting = null
)
{
    /// <summary>The number of slots of the rotation.</summary>
    public const int Slots = 16;

    /// <summary>The executor's state 0, in which every computer player starts: it has no castle and looks for a site.</summary>
    public const int Siting = 0;

    /// <summary>The count the castle's placement starts the executor with (<c>0x474d8c</c>).</summary>
    public const int StartCount = 24;

    /// <summary>The executor's state 1: the survey runs on each of the first turns, counting <see cref="StartCount"/> down.</summary>
    public const int Counting = 1;

    /// <summary>The executor's state 2: the survey and the rotation's tasks.</summary>
    public const int Rotating = 2;

    // Where the count's low bits are 0 the turn is a task's: the survey runs on the other seven of eight.
    const int TaskMask = 7;

    // The entries the rotation's 16 slots call, in slot order (the table at 0x46997a): the census and the pruning are ported here, the other entries
    // are named by their address until the slice that ports one names it.
    static readonly string[] Entries =
    [
        "task-47378a",
        "census",
        "task-469a7a",
        "task-46aaca",
        "task-46c262",
        "census",
        "task-469a7a",
        "task-469db4",
        "pruning",
        "census",
        "task-469a7a",
        "task-469a7a",
        "task-46c262",
        "census",
        "task-469a7a",
        "task-469db4",
    ];

    /// <summary>
    /// The executor of a game: the rotation's slots call the census, the pruning, and the build task, and so do the tasks the caller hands in; a slot whose
    /// task is not handed in does nothing (<see cref="OpponentTask.Unported"/>).
    /// </summary>
    public static ComputerExecutor Of(
        PlayerBlocks players,
        Action<int> survey,
        Census census,
        SitePruning pruning,
        BuildingReview? review = null,
        SettingsTask? settings = null,
        FlagRoads? flagRoads = null,
        ComputerBuildTask? build = null,
        AttackTask? attack = null,
        CastleSiting? siting = null
    )
    {
        var tasks = new Dictionary<string, OpponentTask>
        {
            ["census"] = new("census", census.Run),
            ["pruning"] = new("pruning", pruning.Run),
        };
        if (review is not null)
        {
            tasks["task-46aaca"] = new(BuildingReview.Name, player => review.Run(player));
        }

        if (settings is not null)
        {
            tasks["task-47378a"] = settings.AsTask();
        }

        if (flagRoads is not null)
        {
            tasks["task-469db4"] = flagRoads.Task;
        }

        if (build is not null)
        {
            tasks["task-469a7a"] = new("task-469a7a", build.Run);
        }

        if (attack is not null)
        {
            tasks["task-46c262"] = attack.AsTask();
        }

        return new ComputerExecutor(
            players,
            survey,
            [.. Entries.Select(entry => tasks.TryGetValue(entry, out var task) ? task : OpponentTask.Unported(entry))],
            siting is null ? null : siting.Run
        );
    }

    /// <summary>One turn of the executor for a computer player.</summary>
    public void Turn(int player)
    {
        var fields = players.FieldsOf(player)!;
        switch (players.ExecutorState[player])
        {
            case Siting:
                siting?.Invoke(player);

                break;
            case Counting:
                survey(player);
                fields.ExecutorCount = (ushort)(fields.ExecutorCount - 1);
                if (fields.ExecutorCount == 0)
                {
                    players.SetExecutorState(player, Rotating);
                    fields.ExecutorCount = ushort.MaxValue;
                    // 0x474bb8: the build task's threshold starts from 0 when the rotation begins.
                    fields.BuildThreshold = 0;
                }

                break;
            case Rotating:
                fields.ExecutorCount = (ushort)(fields.ExecutorCount + 1);
                if ((fields.ExecutorCount & TaskMask) != 0)
                {
                    survey(player);
                }
                else
                {
                    rotation[(fields.ExecutorCount >> 3) & (Slots - 1)].Run(player);
                }

                break;
        }
    }
}
