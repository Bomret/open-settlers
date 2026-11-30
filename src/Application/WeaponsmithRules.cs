using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The start of the weaponsmith's worker (type 0x14) (<c>docs/rules/mining-buildings.md</c>): the start routine of job 19 (<c>0x43d5fd</c>), run where he has stepped through
/// the door, lets his node go and takes the state <c>0x27</c> (<c>0x43d6d8</c>). The state is the job's work, which a later M8 slice ports: until
/// then he waits inside, not drawn, and his turn changes nothing. At the first entry the original also writes the building's request
/// bytes: it writes the flag's request classes of the two inputs (**not ported**). It is the rules module of the Weaponsmith job (<see cref="JobRules{TJob}"/>).
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class WeaponsmithRules(JobParts parts) : JobRules<Weaponsmith>(parts)
{
    readonly SettlerMovement _movement = parts.Movement;

    /// <summary>The start routine of job 19 (<c>0x43d5fd</c>), run where the worker has stepped through the door.</summary>
    public override void Start(int slot, Settler settler, Building building)
    {
        _movement.Release(_movement.Map.Index(settler.X, settler.Y));
        // The start routine sets byte 11 to 0 (the door's mode, 0xff, does not stay).
        _movement.Become(
            settler,
            new WaitsForWork { State = 0x27 },
            _movement.ResidueOf(settler.Activity) with
            {
                Mode = 0,
            }
        );
    }
}
