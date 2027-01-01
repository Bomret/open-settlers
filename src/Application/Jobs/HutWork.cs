using System;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Jobs;

/// <summary>
/// The states the workers who go out from a hut and come back to it share: the woodcutter's, the stonecutter's, the forester's, and the
/// fisher's (their rules modules hold what each does). The shared states are the door, the step out onto the hut's flag, the
/// free walk (the walk home's too), the entry into a hut, the search home, and the map's object pass (docs/rules/woodcutting.md). At the
/// door a settler entering a storage goes first, then the start routine of the module of its job runs; at the end of a free walk the
/// module's arrival runs; an event's cause is the layout's or the walk home's before the module's. A settler whose job has no module
/// starts nothing, records as the settlers' rules, and arrives as <see cref="ArriveByDefault"/> does. The behaviour takes the
/// activities of a door, the step onto the flag, the free walk, and the entry into a hut.
/// It also takes the boatman's row to the shore.
/// </summary>
/// <param name="movement">The settlers' ground: the node of each settler, the timer, the change of activity, the tables.</param>
/// <param name="settlers">The settler table.</param>
/// <param name="flags">The flag table.</param>
/// <param name="history">The history the behaviour records its changes in (no rule reads it).</param>
/// <param name="draws">The random generator the object pass draws from.</param>
/// <param name="walkHome">The walk home, where the free walk arrives and the door leads into the storage.</param>
/// <param name="layGood">Lays a good on a place of a flag: the flag slot, the place, and the good.</param>
/// <param name="inLayout">Whether a layout is being built: its rules record their events with the cause layout.</param>
/// <param name="statistics">The statistics that count the goods the workers make; null counts none.</param>
public sealed class HutWork(
    SettlerMovement movement,
    SettlerTable settlers,
    FlagTable flags,
    GameHistory history,
    IRandomDraws draws,
    WalkHomeBehavior walkHome,
    Action<int, int, Good> layGood,
    Func<bool> inLayout,
    Statistics? statistics = null
)
{
    // The object pass (0x428d10): the clock at its last run, its countdown (a debt that wraps while 20 units are due),
    // and the cursor's column and row.
    ushort _objectStamp;
    ushort _objectTimer;
    int _objectX;
    int _objectY;

    // The decay counter (+0x28c, 0x428da0): each node the pass visits takes one off it, and it starts again at 0x10 where it ran below 0.
    // The handler of the codes 0x70 to 0x78 clears the object while it is 0.
    ushort _objectDecay;

    /// <summary>
    /// The object pass's state, for the digest: the clock at its last run, its countdown, the cursor's column and row, and the decay
    /// counter.
    /// </summary>
    public (ushort Stamp, ushort Timer, int X, int Y, ushort Decay) ObjectPassState =>
        (_objectStamp, _objectTimer, _objectX, _objectY, _objectDecay);

    /// <summary>The object pass goes on from the state <see cref="ObjectPassState"/> gave.</summary>
    internal void Restore((ushort Stamp, ushort Timer, int X, int Y, ushort Decay) state) =>
        (_objectStamp, _objectTimer, _objectX, _objectY, _objectDecay) = state;

    // The job rules modules by the type of their job: the hooks the shared states call. A job without a module has none.
    readonly System.Collections.Generic.Dictionary<Type, JobRules> _modules = [];

    Map Map => movement.Map;

    /// <summary>
    /// Registers a job rules module: the start routine, the arrival, and the cause the shared states call for a settler of its job.
    /// </summary>
    public void RegisterModule(JobRules rules) => _modules.Add(rules.JobType, rules);

    internal JobRules? RulesOf(Job job) => _modules.TryGetValue(job.GetType(), out var rules) ? rules : null;

    /// <summary>
    /// The arrival at the end of a free walk of a job whose module overrides none: the generic arrival home where the job arrives home
    /// generically or the walk is the walk home, else nothing. This is <see cref="JobRules.Arrive"/>'s default and the arrival of a job
    /// without a module.
    /// </summary>
    internal void ArriveByDefault(int slot, Settler settler)
    {
        var walk =
            settler.Activity as WalksFree
            ?? throw new InvalidOperationException(
                "an arrival is the end of a free walk, and the settler is not on one"
            );
        if (walk.Trip.Purpose is Attacks)
        {
            // State 0x34 (0x43013b): the knight stands on the target's flag. The arrival of the knight's jobs (0x43858f) sets the state and
            // clears the timer, so the fight or the capture starts at the knight's next turn (FightBehavior).
            settler.Activity = new AtEnemyFlag { Trip = walk.Trip };
            settler.Timer = 0;
            RecordWork(slot, EventType.AttackerArrived);
        }
        else if (settler.Job.ArrivesHomeGenerically || walk.Trip.Purpose is Home)
        {
            ArriveHome(slot, settler);
        }
    }

    /// <summary>
    /// Registers the behaviour of the shared activities: the door, the entry into a hut, the step onto the flag, and the
    /// free walk. It also registers the step out with a good and its put (those of a worker who makes a good inside his
    /// building and of a storage's keeper), and the boatman's row to the shore.
    /// </summary>
    public void Register(ActivityRegistry registry)
    {
        registry.Register<Door>((slot, settler, _) => PassDoor(slot, settler));
        registry.Register<EntersBuilding>((slot, settler, _) => EnterHut(slot, settler));
        registry.Register<StepsOntoFlag>((slot, settler, _) => StepOut(slot, settler));
        registry.Register<StepsOutWithGood>((slot, settler, _) => StepOutWithGood(slot, settler));
        registry.Register<PutsDownGood>((slot, settler, _) => PutDownGood(slot, settler));
        registry.Register<WalksFree>((slot, settler, _) => FreeWalk(slot, settler));
        registry.Register<RowsToShore>((slot, settler, _) => Row(slot, settler));
        registry.Register<LeavesToAttack>((slot, settler, _) => StepOut(slot, settler));
    }

    // The rest of state 0x35 (0x435e5d) once the timer's check and the look at the neighbors (FightBehavior) are done: the free walk of state
    // 0x10 (0x436c38) behind them. <paramref name="timerRan"/> is the result of the timer's check, which the caller made.
    internal void KnightWalkOn(int slot, Settler settler, bool timerRan)
    {
        settler.Activity = new WalksFree { Trip = ((KnightWalks)settler.Activity).Trip };
        FreeWalk(slot, settler, timerRan);
        if (settler.Activity is WalksFree walk)
        {
            settler.Activity = new KnightWalks { Trip = walk.Trip };
        }
    }

    // The frame of a settler that waits for a busy node (0x43e44b).
    const int WaitFrame = 0x52;
    const int FlagPlaces = 8;

    /// <summary>
    /// The start of state 0xb for a worker who made a good inside his building (0x43e1d0): the good counts for the player's statistics, once however long
    /// the worker waits for the flag, and the worker steps out (<see cref="StepOutWithGood"/>). A storage's keeper brings a good he did not make and starts
    /// behind the count.
    /// </summary>
    internal void StepOutWithNewGood(int slot, Settler settler)
    {
        statistics?.CountMade(settler.Player, ((StepsOutWithGood)settler.Activity).Good);
        StepOutWithGood(slot, settler);
    }

    /// <summary>
    /// State 0xb (0x43e228): the step from the door onto the flag south-east of it, as the step of state 7 is (0x43e036), with one more
    /// condition: the flag must have a free place. A node with another settler on it, or a flag with no free place, makes him wait
    /// with the frame 0x52. The time of the step is scaled by the door's speed, and he waits it out in state 5 before he lays the good down.
    /// </summary>
    internal void StepOutWithGood(int slot, Settler settler)
    {
        var here = Map.Index(settler.X, settler.Y);
        var (x, y, next) = movement.Neighbour(settler, 1);
        var standing = movement.Occupant(here);
        if (
            (standing == slot || standing is null)
            && movement.Occupant(next) is null
            && flags[Map.At(next).LinkedSlot].FirstEmptyPlace() >= 0
        )
        {
            var door = movement.BuildingAt(here);
            var shape = 0xd + movement.Height(next) - movement.Height(here);
            var carried = (StepsOutWithGood)settler.Activity;
            movement.Move(slot, settler, x, y, next);
            settler.Frame = (byte)shape;
            var speed = (byte)(movement.Tables.DoorSpeed(door) ^ 0x1f);
            settler.Timer = (ushort)((ushort)(movement.Tables.StepTime(shape) * speed) >> 5);
            settler.Stamp = movement.Clock;
            // Byte 14 (the miner's digging byte) stays in the item through the step and the put.
            var kept = new Residue { Heading = movement.ResidueOf(settler.Activity).Heading };
            settler.Activity = new WaitsOutStep
            {
                Then = new PutsDownGood
                {
                    Good = carried.Good,
                    Destination = carried.Destination,
                    Residue = kept,
                },
                Residue = kept,
            };
        }
        else
        {
            settler.Frame = WaitFrame;
            settler.Timer = 0;
        }

        history.RecordSettler(slot, EventType.StepOut, Cause.Settlers);
    }

    // State 0xd (0x43c6aa): the good goes on the first empty place of the flag, or on the last place where the first seven hold goods, with the
    // settler's word at 12 as its destination (0x43c797): a storage's keeper brings one, the other workers cleared theirs. The flag's turn is due. The
    // settler's byte 11 is 0 from here on, and he goes into the building (state 6).
    void PutDownGood(int slot, Settler settler)
    {
        var carried = (PutsDownGood)settler.Activity;
        var flag = Map.At(settler.X, settler.Y).LinkedSlot;
        var place = flags[flag].FirstEmptyPlace() is >= 0 and var empty ? empty : FlagPlaces - 1;
        layGood(flag, place, carried.Good);
        if (carried.Destination is { } bound)
        {
            flags[flag].Places[place].SendTo(bound);
        }

        history.RecordFlag(flag, EventType.PutGood, Cause.Settlers, history.SettlerId(slot).ToString());
        movement.Become(settler, new EntersBuilding(), movement.ResidueOf(settler.Activity) with { Mode = 0 });
        EnterHut(slot, settler);
    }

    // State 4, a settler that stepped through a door (0x43c96b): once its timer is down to the time the door leaves it, it
    // runs the routine of its job when a building stands there that is not marked bit 5; else it is state 0x19.
    void PassDoor(int slot, Settler settler)
    {
        var door = (Door)settler.Activity;
        var delta = ClockUnits.Since(movement.Clock, settler.Stamp);
        settler.Stamp = movement.Clock;
        var old = settler.Timer;
        settler.Timer = (ushort)(old - delta);
        if (delta <= old && (short)((ushort)door.TimeLeft - settler.Timer) < 0)
        {
            RecordWork(slot, EventType.Door);

            return;
        }

        var node = Map.Index(settler.X, settler.Y);
        var building = movement.BuildingAt(node);
        if (building is { IsDemolishing: false })
        {
            settler.Timer = (ushort)door.TimeLeft;
            // The table at 0x43ca54 sends a storage's keeper to his own entry with any mode. Every other job enters a storage by the mode 0xfe.
            if (door.EnteringStorage || settler.Job is CastleSettler)
            {
                // The timer and stamp change is this rule's. EnterStorage records its own.
                RecordWork(slot, EventType.Door);
                walkHome.EnterStorage(slot, node, settler);

                return;
            }

            RulesOf(settler.Job)?.Start(slot, settler, building);
        }
        else
        {
            movement.Become(settler, new SearchesHome());
            settler.Timer = 0;
        }

        RecordWork(slot, EventType.Door);
    }

    /// <summary>
    /// Records the change a rule of the huts' modules made to the settler in the slot (ADR 0011): its state now, the rule's type, and the
    /// rule's area where the settler carries no command cause: the layout while one builds, the walk home for a settler on it, and else
    /// the cause of the settler's job (woodcutting, stonecutting, forestry, or the settlers' rules).
    /// </summary>
    internal void RecordWork(int slot, string type, string? other = null) =>
        history.RecordSettler(
            slot,
            type,
            walkHome.IsWalking(slot) ? Cause.WalkHome
                : inLayout() ? Cause.Layout
                : RulesOf(settlers[slot].Job)?.Cause ?? Cause.Settlers,
            other
        );

    // The generic arrival at the end of a free walk home (0x4385ab); the job rules modules take it through the JobParts.
    internal void ArriveHome(int slot, Settler settler)
    {
        walkHome.ArriveHome(slot, settler);
        RecordWork(slot, EventType.Arrive);
    }

    // State 7, the step from the hut onto its flag (0x43e036): south-east, when the settler's node and that node are free
    // of other settlers; the time of the step is scaled by the door's speed, and the settler waits it out in state 5.
    internal void StepOut(int slot, Settler settler)
    {
        var here = Map.Index(settler.X, settler.Y);
        var (x, y, next) = movement.Neighbour(settler, 1);
        var standing = movement.Occupant(here);
        if ((standing == slot || standing is null) && movement.Occupant(next) is null)
        {
            var door = movement.BuildingAt(here);
            var shape = 0xd + movement.Height(next) - movement.Height(here);
            movement.Move(slot, settler, x, y, next);
            settler.Frame = (byte)shape;
            var speed = (byte)(movement.Tables.DoorSpeed(door) ^ 0x1f);
            settler.Timer = (ushort)((ushort)(movement.Tables.StepTime(shape) * speed) >> 5);
            settler.Stamp = movement.Clock;
            settler.Activity = new WaitsOutStep { Then = ((StepsBefore)settler.Activity).Then };
            RecordWork(slot, EventType.StepOut);

            return;
        }

        settler.Frame = 0x52;
        settler.Timer = 0;
        RecordWork(slot, EventType.StepOut);
    }

    // State 0x10, the free walk along a vector (0x436c38). Byte 15 holds the walk's memory: with bit 3 set and the low three
    // bits 0 the vector is used up and the settler has arrived (0x437ddd); the low three bits otherwise name the last
    // step's direction plus one, and bits 4 to 7 a debt of turns. Each step picks a direction (Choose), steps, takes the step's
    // time into the timer, and goes on while that does not wrap it.
    // **Not ported:** the passing of settlers when every direction is taken (the settler waits 0x7f units with the
    // frame 0x52 as it does when a blocked step is tried again), and the checks of a target node marked solid.
    void FreeWalk(int slot, Settler settler, bool? timerRan = null)
    {
        var arrived = FreeWalkTurn(slot, settler, timerRan);
        RecordWork(slot, EventType.FreeWalk);
        if (arrived)
        {
            if (RulesOf(settler.Job) is { } rules)
            {
                rules.Arrive(slot, settler);
            }
            else
            {
                ArriveByDefault(slot, settler);
            }
        }
    }

    // One turn of the free walk; true where the vector is used up and the settler has arrived. A caller that checked the timer itself
    // passes the result, and the check is not made twice.
    bool FreeWalkTurn(int slot, Settler settler, bool? timerRan = null)
    {
        if (!(timerRan ?? movement.TimerRan(settler)))
        {
            return false;
        }

        RulesOf(settler.Job)?.WalkTurn(settler);
        var walk = (WalksFree)settler.Activity;
        var trip = walk.Trip;
        while (true)
        {
            var memory = trip.Memory;
            if ((memory & 8) != 0 && (memory & 7) == 0)
            {
                return true;
            }

            var direction = Choose(
                settler,
                trip.Remaining,
                ref memory,
                (memory & 8) != 0 ? (memory & 7) + 5 : (memory & 7) - 1
            );
            trip = trip with { Memory = memory };
            if (direction < 0)
            {
                settler.Activity = walk with { Trip = trip };
                settler.Frame = 0x52;
                settler.Timer = 0x7f;

                return false;
            }

            var (x, y, next) = movement.Neighbour(settler, direction);
            trip = trip with { Remaining = trip.Remaining.After(direction) };
            if (trip.Remaining.IsUsedUp)
            {
                trip = trip with { Memory = 8 };
            }

            settler.Activity = walk with { Trip = trip };
            var here = Map.Index(settler.X, settler.Y);
            var shape = 4 + 9 * direction + movement.Height(next) - movement.Height(here);
            movement.Move(slot, settler, x, y, next);
            if (SettlerMovement.AddToTimer(settler, movement.Tables.StepTime(shape)))
            {
                settler.Frame = (byte)shape;

                return false;
            }
        }
    }

    // State 0x1b, a boatman rows to the shore (0x4349a0). At each node, once the timer has run out, a node without the lake mark
    // ends the row: the boatman walks home from there (state 0x19, mode 0, timer 0). On the water he takes the steps of the free
    // walk with these differences: a used-up vector is no arrival, a node is free where it holds no object and no settler, and the
    // debt of turns that overflows wraps around.
    // **Stand-in** (ADR 0026): with the vector used up, no walk's memory, and water where the step of such a vector leads, the
    // original steps there and back for good. He takes state 0x1a again instead, and so another vector
    // (docs/rules/carriers.md, "The boatman").
    void Row(int slot, Settler settler)
    {
        if (!movement.TimerRan(settler))
        {
            RecordWork(slot, EventType.FreeWalk);

            return;
        }

        while (true)
        {
            var row = (RowsToShore)settler.Activity;
            var trip = row.Trip;
            if (!Map.At(settler.X, settler.Y).LakeMark)
            {
                movement.Become(settler, new SearchesHome());
                settler.Timer = 0;

                break;
            }

            var memory = trip.Memory;
            if (trip.Remaining.IsUsedUp && (memory & 0xf) == 0 && Circles(settler))
            {
                movement.Become(settler, new SeeksShore());
                settler.Timer = 0;

                break;
            }

            var direction = Choose(
                settler,
                trip.Remaining,
                ref memory,
                (memory & 8) != 0 ? (memory & 7) + 5 : (memory & 7) - 1,
                onWater: true
            );
            if (direction < 0)
            {
                settler.Activity = row with { Trip = trip with { Memory = memory } };
                settler.Frame = 0x52;
                settler.Timer = 0x7f;

                break;
            }

            var (x, y, next) = movement.Neighbour(settler, direction);
            settler.Activity = row with
            {
                Trip = trip with { Remaining = trip.Remaining.After(direction), Memory = memory },
            };
            var shape = 4 + 9 * direction + movement.Height(next) - movement.Height(Map.Index(settler.X, settler.Y));
            movement.Move(slot, settler, x, y, next);
            if (SettlerMovement.AddToTimer(settler, movement.Tables.StepTime(shape)))
            {
                settler.Frame = (byte)shape;

                break;
            }
        }

        RecordWork(slot, EventType.FreeWalk);
    }

    // Whether the step a used-up vector asks for first stays on the water.
    bool Circles(Settler settler)
    {
        var next = movement.Neighbour(settler, movement.Tables.WalkDirection(HeadingClass(0, 0), 0)).Index;

        return Map.At(next).LakeMark && Free(next, onWater: true);
    }

    // A node the walk may step onto: not marked solid (the lake mark) and holding no settler. A boatman who rows may step off the
    // water, and onto any node with no object.
    bool Free(int index, bool onWater) =>
        (onWater ? !Map.At(index).Object.Exists : !Map.At(index).LakeMark) && movement.Occupant(index) is null;

    // The direction a row entry names (0 east to 5 north, -1 for an entry that names none: a table with no row) where the
    // step it leads to is free; -1 for such an entry and for a node that is taken.
    int Candidate(Settler settler, int direction, bool onWater) =>
        direction >= 0 && Free(movement.Neighbour(settler, direction).Index, onWater) ? direction : -1;

    // The direction of the next step (0 to 5) or -1 where all are taken, and the memory it leaves in byte 15. A settler with a
    // memory (row 0 or more: the low bits less one, or plus five with bit 3) tries the six directions of that row of the
    // table (0x436e96): the candidate k costs 2, 1, 0, -1, -2, or -3 turns of the debt in bits 4 to 7, a debt that would
    // run out takes the step with the memory cleared, one that would overflow starts again from the vector. Else the
    // first direction of the vector's heading class is tried, and then the other five (0x4375ee) with a memory of the
    // step, the parity of the class and the candidate, and half of 6 less the candidate's counter as the debt.
    int Choose(Settler settler, Vector remaining, ref int memory, int memoryRow, bool onWater = false)
    {
        if (memoryRow >= 0)
        {
            for (var candidate = 0; candidate < 6; candidate++)
            {
                var entry = movement.Tables.WalkDirection(memoryRow, candidate);
                var direction = Candidate(settler, entry, onWater);
                if (direction < 0)
                {
                    continue;
                }

                var delta = 2 - candidate;
                if (delta < 0)
                {
                    var sum = memory + (-delta << 4);
                    if (sum > 0xff && !onWater)
                    {
                        memory = 0;

                        return Fresh(settler, remaining, ref memory, onWater);
                    }

                    memory = sum & 0xff;
                }
                else if (delta > 0)
                {
                    if (memory < delta << 4)
                    {
                        memory = 0;

                        return direction;
                    }

                    memory -= delta << 4;
                }

                memory = (memory & 0xf8) | (direction + 1);

                return direction;
            }

            memory &= 0xf0;

            return -1;
        }

        return Fresh(settler, remaining, ref memory, onWater);
    }

    // The choice from the vector's heading class (0x437072).
    int Fresh(Settler settler, Vector remaining, ref int memory, bool onWater)
    {
        var heading = HeadingClass(remaining.East, remaining.South);
        var first = Candidate(settler, movement.Tables.WalkDirection(heading, 0), onWater);
        if (first >= 0)
        {
            return first;
        }

        for (var candidate = 1; candidate < 6; candidate++)
        {
            var direction = Candidate(settler, movement.Tables.WalkDirection(heading, candidate), onWater);
            if (direction < 0)
            {
                continue;
            }

            var counter = 5 - candidate;
            var parity = ((heading ^ counter) & 1) != 0 ? 8 : 0;
            memory = direction + 1 + parity + ((6 - counter) >> 1 << 4);

            return direction;
        }

        memory &= 0xf0;

        return -1;
    }

    // The class of the vector (east, south) left to walk, which picks the row of directions (0x437072): 12 for a vector
    // that points west and north, 18 for one that points east and south, plus 1 to 5 for how flat it is.
    static int HeadingClass(int east, int south)
    {
        var hint = 0xc;
        if (east < 0)
        {
            var west = (byte)-east;
            if (south < 0)
            {
                var north = (byte)-south;
                if (north < west)
                {
                    hint += 2;
                    if ((byte)(north + north) < west)
                    {
                        hint++;
                    }
                }
                else if (north < (byte)(west + west))
                {
                    hint++;
                }
            }
            else
            {
                hint += 4;
                if (south >= west)
                {
                    hint++;
                }
            }

            return hint;
        }

        hint += 6;
        if (south < 0)
        {
            hint += 4;
            if ((byte)-south >= east)
            {
                hint++;
            }
        }
        else if (south >= east)
        {
            if (south < (byte)(east + east))
            {
                hint++;
            }
        }
        else
        {
            hint += 2;
            if ((byte)(south + south) < east)
            {
                hint++;
            }
        }

        return hint;
    }

    /// <summary>
    /// The settler arrived at the flag on the way back from its work: the vector's east steps are the byte the entry into the hut sets to
    /// 0, and the settler goes into the hut.
    /// </summary>
    internal void ReturnToHut(int slot, Settler settler, Trip trip)
    {
        settler.Activity = new WalksFree { Trip = trip with { Remaining = new Vector(0, trip.Remaining.South) } };
        EnterHut(slot, settler);
    }

    /// <summary>
    /// The settler lays a good he made outside on the first empty place of the flag it stands on (0x436b46), and the good counts for the player's
    /// statistics (0x436c22). A flag with no empty place takes nothing, and nothing counts. The flag changes and records with <paramref name="cause"/>; the
    /// settler does not.
    /// </summary>
    internal void PutGood(int slot, Settler settler, Good good, Cause cause)
    {
        var flag = Map.At(settler.X, settler.Y).LinkedSlot;
        var place = flags[flag].FirstEmptyPlace();
        if (place >= 0)
        {
            layGood(flag, place, good);
            statistics?.CountMade(settler.Player, good);
            history.RecordFlag(flag, EventType.PutGood, cause, history.SettlerId(slot).ToString());
        }
    }

    // The step from a flag into the building north-west of it (0x43c7c2, and the turn of state 6): the settler takes the
    // node when no settler stands on it, with the time of the step and the part of it the door's speed leaves, and is in
    // state 4; else it waits in state 6.
    internal void EnterHut(int slot, Settler settler)
    {
        if (settler.Activity is not EntersBuilding)
        {
            movement.Become(settler, new EntersBuilding());
        }

        var here = Map.Index(settler.X, settler.Y);
        var (x, y, node) = movement.Neighbour(settler, 4);
        if (movement.Occupant(node) is not null)
        {
            settler.Frame = 0x55;
            settler.Timer = 0;
            RecordWork(slot, EventType.EnterHut);

            return;
        }

        var shape = 0x28 + movement.Height(node) - movement.Height(here);
        movement.Move(slot, settler, x, y, node);
        settler.Frame = (byte)shape;
        var time = movement.Tables.StepTime(shape);
        settler.Timer = time;
        settler.Stamp = movement.Clock;
        var storage = ((EntersBuilding)settler.Activity).Storage;
        movement.Become(
            settler,
            new Door
            {
                TimeLeft = (ushort)(time * movement.Tables.DoorSpeed(movement.BuildingAt(node))) >> 5,
                EnteringStorage = storage,
            }
        );
        RecordWork(slot, EventType.EnterHut);
    }

    /// <summary>
    /// The map's object pass (0x428d10, called by the main loop's 0x4286d8 each pass), run once each pass of the main loop by
    /// <see cref="MainPass"/>, before the job modules' pass hooks. Each 20 clock units it takes the next nodes of a cursor that moves 23 columns on and a row down
    /// where it wraps: on a lake node with detail it may move the detail (the draws of the original), a node with an object code of 0x53
    /// or more takes its handler: the cut tree codes 0x5d to 0x66 become 0x53, and 0x53 vanishes when the draw's low two bits are 0; the
    /// saplings 0x67 and 0x68 grow into trees (GrowSapling), so a felled tree turns into nothing in the time the original takes.
    /// The fields grow and decay (<see cref="MapObject.AfterObjectPass"/>), and the object codes 0x70 to 0x78 vanish while the decay
    /// counter, which each visited node counts down, is 0 (<c>docs/rules/farming.md</c>).
    /// </summary>
    public void ObjectPass()
    {
        var delta = ClockUnits.Since(movement.Clock, _objectStamp);
        _objectStamp = movement.Clock;
        var timer = _objectTimer;
        _objectTimer = (ushort)(timer - delta);
        if (delta <= timer)
        {
            return;
        }

        var count = 0;
        ushort due;
        do
        {
            count += (Map.Size.Width >> 5) * (Map.Size.Height >> 5);
            due = _objectTimer;
            _objectTimer = (ushort)(due + 20);
        } while (due < 0xffec);

        for (; count > 0; count--)
        {
            _objectX += 23;
            if (_objectX >= Map.Size.Width)
            {
                _objectX -= Map.Size.Width;
                _objectY = (_objectY + 1) & (Map.Size.Height - 1);
            }

            if (_objectDecay-- == 0)
            {
                _objectDecay = 0x10;
            }

            var node = Map.Index(_objectX, _objectY);
            ref var at = ref Map.At(node);
            if (at.WaterTriangle && at.LakeMark && at.LakeDetail != 0)
            {
                MoveLakeDetail(node);
            }

            var kind = at.Object.Kind;
            if (kind == MapObjectKind.Stump)
            {
                if ((draws.Draw() & 3) == 0)
                {
                    at.Object = MapObject.None;
                }
            }
            else if (kind == MapObjectKind.FallingTree)
            {
                at.Object = MapObject.Stump;
            }
            else if (kind == MapObjectKind.Sapling)
            {
                GrowSapling(ref at);
            }
            else if (at.Object.AfterObjectPass is { } field)
            {
                at.Object = field;
            }
            else if (
                at.Object.Code is >= MapObject.FirstDecayingCode and < MapObject.EndDecayingCode
                && _objectDecay == 0
            )
            {
                at.Object = MapObject.None;
            }
        }
    }

    // The object pass's handler of the saplings (0x4290d5, 0x42910f): one draw; where its bits 8 and 9 are clear the sapling is
    // a tree of its own range, picked by the draw's low three bits, and keeps the node's water mark.
    void GrowSapling(ref Node node)
    {
        var draw = draws.Draw();
        if ((draw & 0x300) == 0)
        {
            node.Object = MapObject.Grown(node.Object, draw);
        }
    }

    // The lake detail of a node (0x428e1c): one draw. The cap gates only the growth (0x428e21 compares the detail with 10 as a
    // signed byte, so a detail of 138 or more counts as below it): below the cap the detail grows by one when the draw's bits 8
    // to 13 are 0. The move (0x428e3f) runs for every detail: one goes to the neighbour the draw's bits 2 and 3 pick (south-east,
    // south, north-west, or north) when that is a lake node too. The detail is a byte and wraps from 255 to 0.
    void MoveLakeDetail(int node)
    {
        var draw = draws.Draw();
        ref var at = ref Map.At(node);
        if ((sbyte)(at.LakeDetail - 10) < 0 && (draw & 0x3f00) == 0)
        {
            at.LakeDetail++;
        }

        var direction = (draw & 0xc) switch
        {
            0 => 1,
            4 => 2,
            8 => 4,
            _ => 5,
        };
        var (dx, dy) = Direction.Steps[direction];
        ref var neighbour = ref Map.At(node % Map.Size.Width + dx, node / Map.Size.Width + dy);
        if (neighbour.LakeMark)
        {
            at.LakeDetail--;
            neighbour.LakeDetail++;
        }
    }
}
