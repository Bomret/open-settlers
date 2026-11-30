using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The start of the miner of a mine (types 5 to 8) (<c>docs/rules/mining-buildings.md</c>): the start routine of job 9 (<c>0x43dae0</c>), run where he has stepped through
/// the door, lets his node go and takes the state <c>0x1d</c> (<c>0x43dc62</c>). The state is the job's work, which a later M8 slice ports: until
/// then he waits inside, not drawn, and his turn changes nothing. At the first entry the original also writes the building's request
/// bytes: it takes the table byte of the mine's type for his digging, marks the building working, writes the flag's request class and sets the player's mine bit for the type 5 (all **not ported**). It is the rules module of the Miner job (<see cref="JobRules{TJob}"/>).
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class MinerRules(JobParts parts) : JobRules<Miner>(parts)
{
    readonly SettlerMovement _movement = parts.Movement;

    /// <summary>The start routine of job 9 (<c>0x43dae0</c>), run where the worker has stepped through the door.</summary>
    public override void Start(int slot, Settler settler, Building building)
    {
        _movement.Release(_movement.Map.Index(settler.X, settler.Y));
        // The start routine sets byte 11 to 0 (the door's mode, 0xff, does not stay).
        _movement.Become(
            settler,
            new WaitsForWork { State = 0x1d },
            _movement.ResidueOf(settler.Activity) with
            {
                Mode = 0,
            }
        );
    }
}
