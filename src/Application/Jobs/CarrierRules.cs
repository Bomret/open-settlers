using OpenSettlers.Domain;

namespace OpenSettlers.Application.Jobs;

/// <summary>
/// The start routine of job 0 where a carrier ends his step through the door of a storage (<c>0x43cbac</c>, <c>docs/rules/storehouse.md</c>,
/// "The keeper"). The carrier a storehouse asked for becomes its keeper: the node's link is cleared, the building's flag is marked as a
/// storage's, and he is the storage's goods settler (job 4, state 12, timer <c>0x3f</c>). A carrier the storehouse did not ask for, the
/// worker slot of the building not naming him, starts nothing. It is the rules module of the carrier
/// (<see cref="JobRules{TJob}"/>); the carrier's walk on a road is <see cref="CarrierBehavior"/>'s.
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class CarrierRules(JobParts parts) : JobRules<Carrier>(parts)
{
    // The timer the keeper's start routine sets (0x43cbac).
    const ushort KeeperTimer = 0x3f;

    readonly SettlerMovement _movement = parts.Movement;
    readonly FlagTable _flags = parts.Flags;

    /// <inheritdoc />
    public override void Start(int slot, Settler settler, Building building)
    {
        if (!_movement.Tables.IsStorage(building.Type) || building.Worker != slot)
        {
            return;
        }

        _movement.Release(_movement.Map.Index(building.X, building.Y));
        _flags[building.Flag].IsStorage = true;
        settler.TakeUp(new CastleSettler());
        _movement.Become(settler, new BuiltCastle());
        settler.Timer = KeeperTimer;
    }
}
