using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Application.Settlers;

/// <summary>
/// The walk of a settler to its errand over the roads, the wait that follows each step, and the entry into the building at the
/// end of the walk (docs/rules/settlers.md). Handles <see cref="Walks"/> and <see cref="WaitsOutStep"/>.
/// </summary>
public sealed class WalkBehavior(
    SettlerMovement movement,
    BuildingTable buildings,
    FlagTable flags,
    RoadNetwork roads,
    GameHistory history,
    Causes causes,
    GameClock clock,
    WalkHomeBehavior walkHome,
    CarrierBehavior carriers,
    RoadStep roadStep,
    CastleRoster roster,
    SettlerTable settlers,
    IReadOnlyList<JobRules> modules
)
{
    /// <summary>Registers the behaviours of the activities that walk to an errand.</summary>
    public void Register(ActivityRegistry registry)
    {
        registry.Register<WaitsOutStep>((slot, settler, _) => WaitOutStep(movement, history, causes, slot, settler));
        registry.Register<Walks>((slot, settler, _) => Walk(slot, settler));
    }

    // State 5 (0x42fc81 dispatches on the state byte through a table of 8-byte entries): when the step's time has run out the
    // settler takes up the activity it waited for.
    // Static so a behaviour's test bench registers this very handler for the wait it meets.
    internal static void WaitOutStep(
        SettlerMovement movement,
        GameHistory history,
        Causes causes,
        int slot,
        Settler settler
    )
    {
        if (movement.TimerRan(settler))
        {
            settler.Timer = 0;
            settler.Activity = ((WaitsOutStep)settler.Activity).Then;
        }

        history.RecordSettler(slot, EventType.Visited, causes.Rule);
    }

    // State 2, a settler on the road (0x4398ea with the step routines at 0x43a64c to 0x43ac8b). When its timer has run
    // out it chooses a direction (on a node of a road the one the road goes on, on a flag the first direction of the
    // route over the land roads to the flag it walks to), steps, and adds the step's time to its timer. The sum wraps while the step
    // was over already, and the settler then goes on at once; else it waits out the rest. At the flag it walks to
    // it enters the building there, or, as a carrier or a boatman, the road. A step onto a node another settler stands
    // on is tried again after the timer of 0x7f. The mode 0xfe is the walk home to a storage: the storage is picked at
    // the first flag (StorageFlag), and at its flag the settler enters it as a worker enters its hut. A step east,
    // south-east, or south onto a settler that comes the other way and is blocked passes it (RoadStep). **Not ported:**
    // the states the original reaches from here for other modes.
    void Walk(int slot, Settler settler)
    {
        // `walked` records the turn of state 2; a step or entry inside it records its own change first (`stepped`, `entered`).
        WalkTurn(slot, settler);
        history.RecordSettler(slot, EventType.Walked, causes.OfSettler(slot));
    }

    void WalkTurn(int slot, Settler settler)
    {
        var map = movement.Map;
        if (!movement.TimerRan(settler))
        {
            return;
        }

        while (true)
        {
            var walks = (Walks)settler.Activity;
            var here = map.Index(settler.X, settler.Y);
            int direction;
            if (walks.Heading.IsRetried)
            {
                // A step that was blocked: the heading holds the direction less 6, tried again. Each try counts in byte 15;
                // at 10 tries on a flag and 50 elsewhere the original follows the chain of settlers that wait for one another
                // (0x439985) and counts from 0 again. **Not ported:** that the chain, where it comes back to the settler,
                // makes the settler step against it and pass the settler there (as for the swap of Step); every other chain
                // ends with the count at 0 and the same direction tried again.
                var tries = walks.Tries + 1;
                settler.Activity = walks with { Tries = tries >= (map.At(here).FlagMark ? 10 : 50) ? 0 : tries };
                direction = walks.Heading.Direction;
            }
            else if (!map.At(here).FlagMark)
            {
                // A node of a road: the road's other direction than the one the settler came by.
                direction = SettlerMovement.RoadContinuation(map.At(here).Roads, walks.Heading.Direction);
                if (direction < 0)
                {
                    settler.Timer = 0;
                    return;
                }
            }
            else
            {
                var errand = walks.Errand;
                // The flag the walk goes to. The walk home picks the nearest storage once, at its first flag (StorageFlag), and keeps the pick as
                // its
                // target (0x45d09b). A walk to a given storage and any other errand go to their own flag.
                var target = errand is ToStorage { Target: null }
                    ? walkHome.StorageFlag(map.At(here).LinkedSlot)
                    : errand.Flag;
                if (errand is ToStorage { Target: null } && target >= 0)
                {
                    errand = new ToStorage { Target = target };
                    walks = walks with { Errand = errand };
                    settler.Activity = walks;
                }

                if (errand is ToStorage && target < 0)
                {
                    // No storage chosen yet (0x45d09b). Where a land road leads to none, the settler looks for a flag
                    // again, from the far end of the search.
                    movement.Become(settler, new SearchesHome { FarEndFirst = true });
                    settler.Timer = 0;
                    return;
                }

                if (target == map.At(here).LinkedSlot)
                {
                    // An errand to a building or a storage enters the building north-west of the flag; one to a road enters
                    // the road.
                    if (errand is ToRoad)
                    {
                        carriers.EnterRoad(slot, settler);
                    }
                    else if (errand is ToFlag)
                    {
                        // A geologist at the flag he was sent to (mode 6, 0x43b3f2): he takes the node he stands on and searches from it
                        // (state 0x2a, timer 0), with no building to enter.
                        movement.Become(settler, new LooksForDeposit());
                        settler.Timer = 0;
                    }
                    else
                    {
                        Enter(slot, settler);
                    }

                    return;
                }

                direction = roads.Route(flags.Count, map.At(here).LinkedSlot, target);
                if (direction < 0 && errand is ToStorage)
                {
                    // 0x43a24e: a settler on its way to a storage that finds no land road leads on looks for a flag
                    // again.
                    movement.Become(settler, new SearchesHome { FarEndFirst = true });
                    settler.Timer = 0;
                    return;
                }

                if (direction < 0)
                {
                    // No land road leads on (0x4398ea): the settler gives up what the walk was for and turns to go home.
                    if (errand is ToRoad toRoad)
                    {
                        GiveUpRoad(slot, toRoad);
                    }
                    else if (errand is ToBuilding)
                    {
                        GiveUpBuilding(slot, target);
                    }

                    settler.Activity = walks with { Errand = new ToStorage() };
                    settler.Timer = 0;
                    return;
                }
            }

            if (!roadStep.Step(slot, settler, direction))
            {
                return;
            }
        }
    }

    // The building takes no one it waits for any more: a worker on the way (bit 7 of byte 5) ends, else a knight on the way counts one
    // less (byte 8).
    void GiveUpBuilding(int slot, int flag)
    {
        if (buildings.FirstOrDefault(b => b.Flag == flag) is not { } building)
        {
            return;
        }

        if (building.WorkerOnTheWay)
        {
            building.WorkerOnTheWay = false;
        }
        else if (building.KnightsComing > 0)
        {
            building.KnightsComing--;
        }

        causes.RecordBuilding(building, EventType.Walked, history.SettlerId(slot).ToString());
        causes.ForgetPlacement(history.BuildingId(buildings.SlotOf(building)));
    }

    // Both ends of the road expect no carrier any more, so the road asks again.
    void GiveUpRoad(int slot, ToRoad errand)
    {
        flags[errand.At].Side(errand.Direction).ForgetExpectedCarrier();
        history.RecordFlag(errand.At, EventType.Walked, causes.OfSettler(slot), history.SettlerId(slot).ToString());
        if (roads.RoadAt(errand.At, errand.Direction) is { } road)
        {
            var (far, farDirection) = RoadNetwork.FarEnd(road, errand.At, errand.Direction);
            flags[far].Side(farDirection).ForgetExpectedCarrier();
            history.RecordFlag(far, EventType.Walked, causes.OfSettler(slot), history.SettlerId(slot).ToString());
        }
    }

    /// <summary>
    /// A settler at the flag it walks to goes on to the building north-west of the flag (0x4398ea): the building takes
    /// its worker (status bit 6, and bit 7, the worker on the way, ends), the settler steps onto the building's node,
    /// and takes state 4, the step through the door, with the time of the step and the part of it that the door's speed
    /// leaves. A busy node keeps the settler on the flag in state 6.
    /// </summary>
    public void Enter(int slot, Settler settler)
    {
        var tables = movement.Tables;
        var here = movement.Map.Index(settler.X, settler.Y);
        var (x, y, node) = movement.Neighbour(settler, 4);
        var building = movement.BuildingAt(node);
        if (building is null)
        {
            return;
        }

        var coming = building.WorkerOnTheWay;
        // A settler that walks into a storage without being the one it asked for is no worker of it. A storehouse that waits for its keeper
        // keeps asking for him, and its keeper stays on the way (docs/rules/storehouse.md).
        if (!tables.IsStorage(building.Type) || (coming && building.Asked == slot))
        {
            building.WorkerInside = true;
            building.WorkerOnTheWay = false;
            if (coming)
            {
                building.Worker = slot;
            }
        }

        var buildingId = history.BuildingId(buildings.SlotOf(building));
        causes.RecordBuilding(building, EventType.Entered, history.SettlerId(slot).ToString());
        var storage = settler.Activity.GoingTo is ToStorage;
        movement.Become(settler, new EntersBuilding { Storage = storage });
        if (movement.Occupant(node) is not null)
        {
            settler.Frame = 0x55;
            settler.Timer = 0;
            history.RecordSettler(slot, EventType.Entered, causes.OfSettler(slot), buildingId.ToString());
            return;
        }

        movement.Move(slot, settler, x, y, node);
        var shape = 0x28 + movement.Height(node) - movement.Height(here);
        settler.Frame = (byte)shape;
        var time = tables.StepTime(shape);
        settler.Timer = time;
        settler.Stamp = clock.Now;
        movement.Become(
            settler,
            new Door { TimeLeft = (ushort)(time * tables.DoorSpeed(building)) >> 5, EnteringStorage = storage }
        );
        history.RecordSettler(slot, EventType.Entered, causes.OfSettler(slot), buildingId.ToString());
        causes.ForgetPlacement(buildingId);
    }

    /// <summary>
    /// Stands the worker of a finished building of a job whose settler stands in the hut. These are the buildings of the woodcutter, stonecutter,
    /// forester, miller, fisher, farmer, butcher, baker, pig farmer, and boat builder (docs/rules/layouts.md, ADR 0009,
    /// INV-0005). The mission start (<c>0x41f2d2</c>) creates a building's settlers inside it. Here a storage's
    /// woodcutter (or stonecutter) has walked from the storage to the hut and stepped through its door. Where no
    /// storage holds a forester, a settler without a job becomes one and walks the same way. The door step is state 4,
    /// <c>0x4398ea</c> with the building's status bit 6 set and bit 7 cleared, then timer, frame, target, and stamp.
    /// The request that sent him (<c>0x42be63</c>) is made as the original makes it. The storage's list of waiting
    /// woodcutters loses him, and the hut is marked as served, so it asks for no second worker. The storage's counter
    /// of settlers sent out rises with the request and falls where he leaves it (<c>0x43dd4a</c>). So it is the same as
    /// before. The call is refused for a node that is no finished building of those jobs. It is refused for a hut that
    /// has its worker or has one on the way. It is also refused where the hut's door node is taken or no storage holds
    /// a worker of the job. Returns why it refused, or null.
    /// </summary>
    public string? StandWorkerInHut(int x, int y)
    {
        var node = movement.Map.Index(x, y);
        var hut = movement.BuildingAt(node);
        if (hut is not { IsDemolishing: false, Site: null } || !StandsWorker(hut.Type))
        {
            return NoHutRefusal(modules);
        }

        if (hut.WorkerInside || hut.WorkerOnTheWay)
        {
            return "the hut has its worker already";
        }

        var request = movement.Tables.WorkerOf(hut.Type) ?? CastleRoster.KeeperRequest;
        var asked = request.Job;
        var slot = roster.CastleSettler(hut.Player, asked);
        // No storage holds one of the job, so the request's second way (0x42be63) makes one of a settler without a job. That needs a request that
        // names no tool (the forester's, docs/rules/forestry.md), or its tool in the stock of the storage he waits in (the farmer's
        // scythe, docs/rules/farming.md). That storage then gives the tool up.
        var made = false;
        if (slot < 0 && roster.JoblessWithTools(hut.Player, request.Tool, request.SecondTool) is >= 0 and var jobless)
        {
            slot = jobless;
            made = true;
        }

        if (slot < 0)
        {
            return $"the castle holds no {NameOf(modules.First(rules => rules.JobType == asked.GetType()))} for the building";
        }

        var flag = flags[hut.Flag];
        if (movement.Occupant(node) is not null || movement.Occupant(movement.Map.Index(flag.X, flag.Y)) is not null)
        {
            return "a settler stands on the hut's door or on its flag";
        }

        var settler = settlers[slot];
        roster.Take(hut.Player, made ? new Jobless() : asked, slot);
        if (made)
        {
            settler.TakeUp(asked);
            roster.TakeTool(slot, request.Tool);
            roster.TakeTool(slot, request.SecondTool);
        }

        hut.WorkerOnTheWay = true;
        hut.Asked = slot;
        movement.Become(settler, new Leaving { Errand = new ToBuilding { At = hut.Flag } });
        settler.X = flag.X;
        settler.Y = flag.Y;
        Enter(slot, settler);
        var hutSlot = buildings.SlotOf(hut);
        history.RecordSettler(slot, EventType.LayoutInHut, Cause.Layout, history.BuildingId(hutSlot).ToString());
        history.RecordBuilding(hutSlot, EventType.LayoutInHut, Cause.Layout, history.SettlerId(slot).ToString());

        return null;
    }

    /// <summary>
    /// Whether a layout stands a worker inside a finished building of the type: the building's job has a module whose rules let its
    /// settler stand in the hut (<see cref="JobRules.CanStandInHut"/>).
    /// </summary>
    public bool StandsWorker(BuildingType type) =>
        movement.Tables.WorkerOf(type) is { } request
            ? modules.Any(rules => rules.JobType == request.Job.GetType() && rules.CanStandInHut)
            : IsStorehouse(type);

    // A storage but the castle: a layout stands a carrier in it as its keeper. The castle's keeper is its own first settler.
    bool IsStorehouse(BuildingType type) => movement.Tables.IsStorage(type) && type != BuildingType.Castle;

    // What a sentence calls a settler of the module's job: the job type's name in lower case, one word per capital ("pig farmer").
    static string NameOf(JobRules rules) =>
        System.Text.RegularExpressions.Regex.Replace(rules.JobType.Name, "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();

    // The refusal for a node with no building that stands a worker. It names the jobs whose modules let their settler
    // stand in the hut. For all of them it reads "no finished woodcutter's, stonecutter's, pig farmer's, miller's,
    // forester's, fisher's, farmer's, butcher's, boat builder's, or baker's building stands on the node". It reads "a's
    // or b's" for two and "a's" for one. It names no job for none. The names are in descending ordinal order, so three
    // names read woodcutter, stonecutter, forester.
    internal static string NoHutRefusal(IEnumerable<JobRules> modules)
    {
        var names = modules
            .Where(rules => rules.CanStandInHut)
            .Select(NameOf)
            .OrderByDescending(name => name, System.StringComparer.Ordinal)
            .Select(name => name + "'s")
            .ToList();
        var jobs = names.Count switch
        {
            0 => "",
            1 => names[0] + " ",
            2 => names[0] + " or " + names[1] + " ",
            _ => string.Join(", ", names.Take(names.Count - 1)) + ", or " + names[^1] + " ",
        };

        return $"no finished {jobs}building stands on the node";
    }
}
