using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The start of the toolmaker's worker (type 0x13) (<c>docs/rules/mining-buildings.md</c>): the start routine of job 18 (<c>0x43d511</c>), run where he has stepped through
/// the door, lets his node go and takes the state <c>0x28</c> (<c>0x43d5ec</c>). The state is the job's work, which a later M8 slice ports: until
/// then he waits inside, not drawn, and his turn changes nothing. At the first entry the original also writes the building's request
/// bytes: it writes the flag's request classes of the two inputs (**not ported**). It is the rules module of the Toolmaker job (<see cref="JobRules{TJob}"/>).
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class ToolmakerRules(JobParts parts) : JobRules<Toolmaker>(parts)
{
    readonly SettlerMovement _movement = parts.Movement;

    /// <summary>The start routine of job 18 (<c>0x43d511</c>), run where the worker has stepped through the door.</summary>
    public override void Start(int slot, Settler settler, Building building)
    {
        _movement.Release(_movement.Map.Index(settler.X, settler.Y));
        // The start routine sets byte 11 to 0 (the door's mode, 0xff, does not stay).
        _movement.Become(
            settler,
            new WaitsForWork { State = 0x28 },
            _movement.ResidueOf(settler.Activity) with
            {
                Mode = 0,
            }
        );
    }
}
