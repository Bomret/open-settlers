using OpenSettlers.Domain;

namespace OpenSettlers.Application.Jobs;

/// <summary>
/// The boat builder's house and its worker (type 3, job 17; <c>docs/rules/boat-builder.md</c>): the start routine of the job at the door
/// (<c>0x43d475</c>) lets the door's node go, writes the request of the flag for planks, and waits (state 0x29). **Not ported:** the
/// rank the building's handler (<c>0x42e429</c>) gives the request, and the work on a boat. It is the rules module of the boat builder
/// job (<see cref="JobRules{TJob}"/>).
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class BoatBuilderRules(JobParts parts) : JobRules<BoatBuilder>(parts)
{
    readonly SettlerMovement _movement = parts.Movement;
    readonly FlagTable _flags = parts.Flags;

    /// <summary>A layout stands him in a finished house.</summary>
    public override bool CanStandInHut => true;

    /// <summary>Registers his wait in the house.</summary>
    public override void Register(ActivityRegistry registry) => registry.Register<MakesBoats>((_, _, _) => { });

    /// <inheritdoc />
    public override void Start(int slot, Settler settler, Building building)
    {
        _movement.Release(_movement.Map.Index(settler.X, settler.Y));
        var residue = _movement.ResidueOf(settler.Activity);
        if (residue.Mode != 0)
        {
            FoodHutRequest.Ask(_movement, _flags, building, Good.Plank);
        }

        _movement.Become(settler, new MakesBoats(), residue with { Mode = 0 });
    }
}
