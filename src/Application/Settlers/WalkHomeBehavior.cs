using System;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Settlers;

// The walk home of a settler whose work was taken away, as the teardown of a building sends it (0x461b77 sets state 0x1c,
// docs/rules/settlers.md, "Walking home"). It starts with the claim of the node it stands on (state 0x1c). Then comes the search for the nearest
// flag of its player that a land road leaves (state 0x19). Then come the free walk to it (state 0x10, the woodcutter behaviour's) and the
// arrival (0x4385ab), which starts the walk along the land roads to a storage (state 2 with the mode 0xfe). Last comes the entry into a
// storage (EnterStorage). A boatman on the water takes state 0x1a in place of state 0x19, the same search with its own fallback, and
// rows (state 0x1b, the walk behaviour's) until he is on land. **Not ported:** the arrival of the jobs whose branch of 0x437ddd is not
// the generic one (see Job.ArrivesHomeGenerically).

/// <summary>
/// The behaviour of the settlers on the walk home: the activities <see cref="ClaimsHomeNode"/>, <see cref="SearchesHome"/>, and
/// <see cref="SeeksShore"/>, and the arrival and the entry into the storage that the walks of the settlers call.
/// </summary>
/// <param name="movement">The settlers' ground: the node of each settler, the timer, the change of activity.</param>
/// <param name="storages">The storages: the walk home goes to the storage of the settler's player.</param>
/// <param name="flags">The flag table.</param>
/// <param name="roads">The roads between the flags.</param>
/// <param name="history">The history the behaviour records its changes in (no rule reads it).</param>
/// <param name="draws">The random generator the search draws from where no flag is near.</param>
public sealed class WalkHomeBehavior(
    SettlerMovement movement,
    StorageTable storages,
    FlagTable flags,
    RoadNetwork roads,
    GameHistory history,
    IRandomDraws draws
)
{
    // The pick of the storage the walk home goes to (0x45d09b).
    readonly StorageSearch _search = new(flags, roads, storages);

    // The timer a storage's keeper waits out before he looks at the outstanding slots: his start (0x43cbac) and his way back in (0x43ceea) set it.
    internal const ushort KeeperTimer = 0x3f;

    // The entries of the spiral table the search reads: 1 to 258, from either end.
    const int SearchEntries = 258;

    // The settlers on the walk home, from the claim of their node to the entry into the storage: the steps of the shared walk
    // routines record the walk home as their cause (history only, no rule reads it).
    readonly System.Collections.Generic.HashSet<int> _walking = [];

    Map Map => movement.Map;

    /// <summary>Registers the behaviour of the activities of the walk home.</summary>
    public void Register(ActivityRegistry registry)
    {
        registry.Register<SearchesHome>((slot, settler, _) => Search(slot, settler));
        registry.Register<ClaimsHomeNode>((slot, settler, _) => Claim(slot, settler));
        registry.Register<SeeksShore>((slot, settler, _) => SeekShore(slot, settler));
        registry.Register<Wanders>((slot, settler, _) => Wander(slot, settler));
    }

    /// <summary>Whether the settler in the slot is on the walk home, from the claim of its node to the entry into the storage.</summary>
    public bool IsWalking(int slot) => _walking.Contains(slot);

    /// <summary>The settler in the slot is on the walk home (its node is claimed or its search begun by the teardown).</summary>
    public void Begin(int slot) => _walking.Add(slot);

    /// <summary>
    /// State 0x1c (0x434946): the settler takes the node it stands on when no other settler stands there, with the frame
    /// 0x52, no timer, and the mode 0, and goes on as state 0x19. Else it waits.
    /// </summary>
    public void Claim(int slot, Settler settler)
    {
        var index = Map.Index(settler.X, settler.Y);
        if (movement.Occupant(index) is not null)
        {
            return;
        }

        movement.Occupy(index, slot);
        _walking.Add(slot);
        settler.Frame = 0x52;
        settler.Timer = 0;
        movement.Become(settler, new SearchesHome());
        settler.Stamp = movement.Clock;
        history.RecordSettler(slot, EventType.ClaimedHome, Cause.WalkHome);
    }

    /// <summary>
    /// The storage the walk home goes to (0x45d09b). It is the flag of the nearest storage by land roads from the flag the settler stands on. That is
    /// the first of the storages the search over the flags takes off its queue (the directions of a flag from north to east, and the flag itself
    /// where it is a storage's). It is -1 where no land road leads to a storage, also for a player who has none.
    /// </summary>
    public int StorageFlag(int flag) => _search.Pick(flag);

    /// <summary>
    /// The settler's job takes it into the storage it stands in the door of. This is 0x43cd06 for every job but 4 and 21. The routines of all the other
    /// jobs in the table at 0x43ca54 begin with the test of the mode 0xfe. The node it stands on is free again, and it waits in the
    /// storage's
    /// list (state 1, mode 0, the item's slot as heading, no target). The turn of state 1 enters it in the list. A settler without a job (job 21)
    /// enters through 0x43cc5f, which also counts it in the item's word at +0x40. The item is the one of the building at the node, the walk's
    /// storage.
    /// The keeper (job 4) who carried a good out enters through 0x43ceea: the node is free again and he waits for the next good (state 12, timer
    /// 0x3f). The item does not change.
    /// </summary>
    public void EnterStorage(int slot, int node, Settler settler)
    {
        _walking.Remove(slot);
        if (movement.BuildingAt(node) is not { } building || storages.OfFlag(building.Flag) is not { } item)
        {
            return;
        }

        if (settler.Job is CastleSettler)
        {
            movement.Release(node);
            movement.Become(settler, new BuiltCastle());
            settler.Timer = KeeperTimer;
            history.RecordSettler(
                slot,
                EventType.EnteredStorage,
                Cause.Settlers,
                history.BuildingId(item.BuildingSlot).ToString()
            );

            return;
        }

        if (settler.Job is Jobless)
        {
            item.JoblessCount++;
        }

        movement.Release(node);
        settler.Activity = new WaitsInCastle { Storage = item.Slot };
        history.RecordSettler(
            slot,
            EventType.EnteredStorage,
            Cause.WalkHome,
            history.BuildingId(item.BuildingSlot).ToString()
        );
    }

    // The history ID of the building of the settler's player's storage, null where the player has none.
    string? StorageId(Settler settler) =>
        storages.Of(settler.Player).BuildingSlot is >= 0 and var building
            ? history.BuildingId(building).ToString()
            : null;

    // The owner a node of the settler's player has (0x4354b8).
    static Owner OwnerOf(Settler settler) => Owner.Player(settler.Player);

    // Whether a flag of the settler's player stands on the node and a land road leaves it (the flag mark of the node, bits 0 to 5 of the
    // flag item's byte 4 not 0, the owners equal: 0x4355 and 0x4385ab).
    bool HomeFlag(Settler settler, int x, int y)
    {
        var index = Map.Index(x, y);
        if (!Map.At(index).FlagMark || Map.At(index).Owner != OwnerOf(settler))
        {
            return false;
        }

        var flag = flags.SlotAt(x, y);

        return flag >= 0 && Enumerable.Range(0, 6).Any(direction => roads.LandNeighbour(flag, direction) >= 0);
    }

    /// <summary>
    /// State 0x19 (0x4353ef), once its timer has run out: the spiral search around the settler for the nearest such flag (the
    /// entries 1 to 258 of the table, or 258 to 1 where byte 11 is not 0: the far end first), whose offset becomes the vector of the
    /// free walk (bytes 11 and 12, byte 13 = 0x80 marks a walk to a flag, byte 14 = -1 and byte 15 = 0). Where none is found a
    /// random node is taken (HomeNode). The jobs 22 to 26 take state 0x35 where the others take 0x10.
    /// </summary>
    public void Search(int slot, Settler settler)
    {
        if (!movement.TimerRan(settler))
        {
            // TimerRan has counted the timer down and stamped the settler: the clock moves between two turns, so the stamp
            // changed, and the turn is a change to record.
            history.RecordSettler(slot, EventType.SearchedHome, Cause.WalkHome);

            return;
        }

        var (dx, dy) = NearestHomeFlag(settler, ((SearchesHome)settler.Activity).FarEndFirst) ?? HomeNode(settler);
        var walk = new Trip { Remaining = new Vector(dx, dy), Purpose = new Home() };
        settler.Activity = settler.Job is Knight ? new KnightWalks { Trip = walk } : new WalksFree { Trip = walk };
        settler.Timer = 0;
        history.RecordSettler(slot, EventType.SearchedHome, Cause.WalkHome);
    }

    /// <summary>
    /// State 0x1a (0x4350f8), once its timer has run out: the boatman looks for the nearest flag home through the spiral entries
    /// 1 to 258. Where none is found he draws offsets from -16 to 15 until the node holds no object; its owner, its height, and its
    /// water are not looked at. The offsets become the vector he rows (state 0x1b) with the timer 0.
    /// </summary>
    public void SeekShore(int slot, Settler settler)
    {
        if (!movement.TimerRan(settler))
        {
            history.RecordSettler(slot, EventType.SearchedHome, Cause.WalkHome);

            return;
        }

        var (dx, dy) = NearestHomeFlag(settler, farEndFirst: false) ?? RowNode(settler);
        movement.Become(
            settler,
            new RowsToShore
            {
                Trip = new Trip { Remaining = new Vector(dx, dy), Purpose = new Home() },
            }
        );
        settler.Timer = 0;
        history.RecordSettler(slot, EventType.SearchedHome, Cause.WalkHome);
    }

    // The node a boatman rows to where no flag is in reach (the fallback of 0x4350f8).
    (int East, int South) RowNode(Settler settler)
    {
        while (true)
        {
            var draw = draws.Draw();
            var dx = (draw & 31) - 16;
            var dy = (draw >> 8 & 31) - 16;
            var index = Map.Index((settler.X + dx) & (Map.Size.Width - 1), (settler.Y + dy) & (Map.Size.Height - 1));
            if (!Map.At(index).Object.Exists)
            {
                return (dx, dy);
            }
        }
    }

    // The offset of the nearest flag home in the entries 1 to 258 of the spiral table, read from either end; null where none is.
    (int East, int South)? NearestHomeFlag(Settler settler, bool farEndFirst)
    {
        var width = Map.Size.Width - 1;
        var height = Map.Size.Height - 1;
        for (var count = 0; count < SearchEntries; count++)
        {
            var (dx, dy) = Spiral.SearchOffsets[farEndFirst ? SearchEntries - count : 1 + count];
            if (HomeFlag(settler, (settler.X + dx) & width, (settler.Y + dy) & height))
            {
                return (dx, dy);
            }
        }

        return null;
    }

    /// <summary>
    /// State 0x49 (0x43584a), the turn after a settler stepped out of a storage that empties its settlers out. The generator's draw gives two
    /// offsets, its low byte and its high byte each masked with 15 and less 8. A result that is not negative gets 8 added back, and a negative one
    /// has 7 more taken away (0x4358c9). So each offset lies from 8 to 15 nodes away on either side. The draw is repeated until the node holds no
    /// object and has a height other than 0. The offsets become the vector of the free walk on the way home as the search's do
    /// (<see cref="Search"/>): state 0x10 (0x35 for the jobs 22 to 26) with the timer 0.
    /// </summary>
    public void Wander(int slot, Settler settler)
    {
        var width = Map.Size.Width - 1;
        var height = Map.Size.Height - 1;
        int dx;
        int dy;
        while (true)
        {
            var draw = draws.Draw();
            dx = Away((draw & 0xff) & 15);
            dy = Away((draw >> 8 & 0xff) & 15);
            var index = Map.Index((settler.X + dx) & width, (settler.Y + dy) & height);
            if (!Map.At(index).Object.Exists && Map.At(index).Height != 0)
            {
                break;
            }
        }

        var walk = new Trip { Remaining = new Vector((sbyte)dx, (sbyte)dy), Purpose = new Home() };
        settler.Activity = settler.Job is Knight ? new KnightWalks { Trip = walk } : new WalksFree { Trip = walk };
        settler.Timer = 0;
        _walking.Add(slot);
        history.RecordSettler(slot, EventType.SearchedHome, Cause.WalkHome);
    }

    // An offset of the draw, 0 to 15, as 0x4358c9 to 0x4358ef turn it: 8 to 15 stay, 0 to 7 become -15 to -8.
    static int Away(int value) => value >= 8 ? value : value - 15;

    // The random choice where no flag is near (0x43560c): the draw of the generator gives two offsets, its low byte and
    // its high byte each masked and less a half, for ten tries around the settler (a mask of 15), then twenty each (masks 31 and
    // 63); a node is taken that holds no object (object code 0) and a height not 0, and in the three rings of the
    // settler's own player. After the three rings any such node is taken. **Inferred:** the second and third rings and the
    // last phase (no emulator run reaches them; the first ring is matched). Returns the offsets, wrapped to bytes as the
    // vector holds them.
    (int Dx, int Dy) HomeNode(Settler settler)
    {
        var width = Map.Size.Width - 1;
        var height = Map.Size.Height - 1;
        var owner = OwnerOf(settler);
        var tries = 10;
        var mask = 15;
        var half = 8;
        var anywhere = false;
        while (true)
        {
            if (tries == 0)
            {
                if (mask == 0x3f)
                {
                    anywhere = true;
                    mask = 15;
                    half = 8;
                    tries = -1;
                }
                else
                {
                    tries = 0x13;
                    mask = mask * 2 + 1;
                    half *= 2;
                }
            }
            else
            {
                tries--;
            }

            var draw = draws.Draw();
            var dx = (draw & 0xff & mask) - half;
            var dy = (draw >> 8 & mask) - half;
            var index = Map.Index((settler.X + dx) & width, (settler.Y + dy) & height);
            if (!Map.At(index).Object.Exists && Map.At(index).Height != 0 && (anywhere || Map.At(index).Owner == owner))
            {
                return ((sbyte)dx, (sbyte)dy);
            }
        }
    }

    /// <summary>
    /// The arrival of a settler on the way home (0x4385ab): on a flag of its player with a land road it starts the walk to the
    /// storage (state 2, mode 0xfe, target 0, heading 0, next 0, timer 0); anywhere else it searches again (state 0x19, mode 0).
    /// </summary>
    public void ArriveHome(int slot, Settler settler)
    {
        settler.Timer = 0;
        if (HomeFlag(settler, settler.X, settler.Y))
        {
            settler.Activity = new Walks
            {
                Errand = new ToStorage(),
                Heading = new Heading { Value = 0 },
            };
            history.RecordSettler(slot, EventType.ArrivedHome, Cause.WalkHome, StorageId(settler));

            return;
        }

        movement.Become(settler, new SearchesHome());
        history.RecordSettler(slot, EventType.ArrivedHome, Cause.WalkHome);
    }
}
