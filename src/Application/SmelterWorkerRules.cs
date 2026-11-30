using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The start of the worker of a smelter (types 0x12 and 0x17) (<c>docs/rules/mining-buildings.md</c>): the start routine of job 10 (<c>0x43d035</c>), run where he has stepped through
/// the door, lets his node go and takes the state <c>0x1e</c> (<c>0x43d13c</c>). The state is the job's work, which a later M8 slice ports: until
/// then he waits inside, not drawn, and his turn changes nothing. At the first entry the original also writes the building's request
/// bytes: it sets byte 13 by the smelter's type and writes the flag's request classes of the two inputs (**not ported**). It is the rules module of the SmelterWorker job (<see cref="JobRules{TJob}"/>).
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class SmelterWorkerRules(JobParts parts) : JobRules<SmelterWorker>(parts)
{
    readonly SettlerMovement _movement = parts.Movement;

    /// <summary>The start routine of job 10 (<c>0x43d035</c>), run where the worker has stepped through the door.</summary>
    public override void Start(int slot, Settler settler, Building building)
    {
        _movement.Release(_movement.Map.Index(settler.X, settler.Y));
        // The start routine sets byte 11 to 0 and byte 13 to 0 for the iron smelter, 0xff for any other building (the gold smelter).
        var residue = _movement.ResidueOf(settler.Activity);
        var target = (residue.Target & 0xff) | (building.Type == BuildingType.IronSmelter ? 0 : 0xff00);
        _movement.Become(settler, new WaitsForWork { State = 0x1e }, residue with { Mode = 0, Target = target });
    }
}
