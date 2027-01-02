using System;
using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Buildings;

// Taking down a flag, a road, or a building (docs/rules/removal.md). This covers the click routines of the original and
// the check 0x44b6e6 that says what a node is. It covers the flag's removal 0x462153, the road's take-down 0x462e1d
// with 0x463204, and the building's 0x4617fd with the release of its goods 0x4312ed. It covers the states the settlers
// take: 0x19 and 0x1c walk home, 0x1a for a boatman on the water, 0x44 and 0x45 for a carrier or boatman that waited.
// It also covers the split of a road by a flag put on one of its nodes (docs/rules/roads.md#a-flag-on-a-road). The
// split is Road_SplitAtFlag 0x4662e2 with the walk Road_GatherSettlers 0x463a40 (Gather) and the join of the flag to
// each end flag, Road_LinkHalf 0x466719. The split is the inverse of the join of a flag
// taken down (JoinRoads). **Not ported:** what the player's own block holds (the per-player request words, the counts
// of the buildings), and the click on the castle (the check gives it class 0, so the click is refused). A military
// building (types 0xb, 0x15, 0x16) takes its knights home and runs the territory update (0x4617fd), and the update's
// pass 0x45ed5f takes down what stands on a node that loses its owner (TakeDownLostNode); docs/rules/removal.md.

/// <summary>
/// The removal: the click class of a node (the remove tool's command for it is the game's), the take-down of a flag, a building, or a road, the dismissal and the rejoining of the
/// settlers on a road that goes, the count of the goods that are lost, the burning of a building taken down, and the split of a
/// road by a flag. It handles the activities <see cref="WaitsToGoHome"/> and <see cref="WaitsToRejoin"/>.
/// </summary>
/// <param name="movement">The settlers' ground: the node of each settler, the timer, the change of activity.</param>
/// <param name="settlers">The settler table.</param>
/// <param name="buildings">The building table.</param>
/// <param name="flags">The flag table.</param>
/// <param name="roads">The roads between the flags.</param>
/// <param name="history">The history the removal records its changes in (no rule reads it).</param>
/// <param name="carriers">The carriers' side of a road that goes or is split.</param>
/// <param name="goods">The rank of a good among those that wait for a road.</param>
/// <param name="beginWalkHome">The settler in the slot is on the walk home.</param>
/// <param name="hasCastle">Whether the player's castle is placed: the player's click on a node is refused before.</param>
/// <param name="forgetPlacement">The building's thing no longer carries the cause of the command that placed it.</param>
/// <param name="territory">The territory a military building taken down gives up (null where the game keeps none).</param>
/// <param name="players">The players' blocks: a building taken down is forgotten as its player's first site (null where the game keeps none).</param>
/// <param name="sender">The goal or task of the computer opponent whose command is applied now (<see cref="Causes.Sender"/>), recorded in the raze causes; null where the game has none.</param>
/// <param name="storages">The storage items: a storehouse taken down loses its item and the settlers inside it (null where the game keeps none).</param>
public sealed class Removal(
    SettlerMovement movement,
    SettlerTable settlers,
    BuildingTable buildings,
    FlagTable flags,
    RoadNetwork roads,
    GameHistory history,
    IRoadCarriers carriers,
    ITransportPriorities goods,
    Action<int> beginWalkHome,
    Func<int, bool> hasCastle,
    Action<ThingId> forgetPlacement,
    Territory? territory = null,
    PlayerBlocks? players = null,
    Func<string?>? sender = null,
    StorageTable? storages = null
)
{
    // The command being applied that takes things down, joins roads, or splits one, for the cause of the events its changes record
    // (ADR 0011): the raze command, or the flag placement that splits a road (a layout's entry has the layout cause); null between
    // commands. Never read to decide a change (INV-0007).
    Cause? _raze;

    // The raze cause of each building taken down, for its burn and free events ticks later.
    readonly Dictionary<ThingId, Cause> _razedBuildings = [];

    Map Map => movement.Map;

    Cause RazeCause => _raze ?? Cause.Removal;

    /// <summary>Registers the behaviour of the activities of the carriers that a road taken down or joined leaves waiting.</summary>
    public void Register(ActivityRegistry registry)
    {
        registry.Register<WaitsToGoHome>((slot, settler, _) => Dismissed(slot, settler));
        registry.Register<WaitsToRejoin>((slot, settler, _) => Rejoined(slot, settler));
    }

    /// <summary>
    /// What the original's check <c>0x44b6e6</c> says a click on the node is, for the classes the removal acts on: 1 a flag the
    /// click refuses, 2 a flag it takes down, 3 a building, 4 a node of a road that is no flag; 0 for every other node (the check
    /// gives 5 to 7 for nodes where something may be built). The click is the player's: a node another player owns is class 0.
    /// </summary>
    public int ClickClass(int x, int y, int player = 0) => ClickClass(Map.Index(x, y), player);

    /// <summary>
    /// The command a click of the remove tool on the node asks for: <see cref="CommandKind.RemoveFlag"/> for a flag the original
    /// takes down, <see cref="CommandKind.RemoveBuilding"/> for a building that stands, <see cref="CommandKind.RemoveRoad"/>
    /// for a node of a road, and null where the original's check refuses the click.
    /// </summary>
    public int? CommandAt(int x, int y, int player = 0) =>
        ClickClass(x, y, player) switch
        {
            2 => CommandKind.RemoveFlag,
            3 => CommandKind.RemoveBuilding,
            4 => CommandKind.RemoveRoad,
            _ => null,
        };

    int ClickClass(int index, int player)
    {
        if (!hasCastle(player) || Map.At(index).Owner != Owner.Player(player))
        {
            return 0;
        }

        var nodeRoads = Map.At(index).Roads;
        var objectClass = movement.Tables.ClassOf(Map.At(index).Object);
        if (objectClass.IsFlag)
        {
            var (x, y) = Position(index);
            var (dx, dy) = Direction.Steps[4];
            // A flag with a building at its north-west (the road mark in direction 4) is refused; so is a flag with roads
            // unless it has two, each a road of land, to different flags.
            if (nodeRoads.Has(4) && movement.Tables.ClassOf(Map.At(x + dx, y + dy).Object).IsBuilding)
            {
                return 1;
            }

            if (!nodeRoads.IsEmpty)
            {
                var slot = Map.At(index).LinkedSlot;
                var count = 0;
                var far = -1;
                for (var direction = 5; direction >= 0; direction--)
                {
                    if (roads.RoadAt(slot, direction) is not { } road)
                    {
                        continue;
                    }

                    var other = RoadNetwork.FarEnd(road, slot, direction).Flag;
                    if (road.Water || (far >= 0 && far == other))
                    {
                        return 1;
                    }

                    count++;
                    far = other;
                }

                if (count != 2)
                {
                    return 1;
                }
            }

            return 2;
        }

        if (objectClass.IsBuilding)
        {
            return !objectClass.IsCastle && movement.BuildingAt(index) is { IsDemolishing: false } ? 3 : 0;
        }

        return !nodeRoads.IsEmpty && !nodeRoads.IsOnly(1) && !nodeRoads.IsOnly(4) ? 4 : 0;
    }

    (int X, int Y) Position(int index) => (index % Map.Size.Width, index / Map.Size.Width);

    // The node a step in a direction leads to.
    int NodeAfter(int index, int direction)
    {
        var (x, y) = Position(index);
        var (dx, dy) = Direction.Steps[direction];

        return Map.Index(x + dx, y + dy);
    }

    // The direction of a settler's heading as the walk reads it: a negative heading marks a blocked step and gives the direction
    // less 6.
    static int Back(Settler settler) => WalkingActivity.HeadingOf(settler.Activity)?.Direction ?? 0;

    // The errand of a settler whose target is a flag (the states 2, 15, and 5 or 7 on their way to state 2): 0x4312ed and
    // 0x462153 send them home when what they walk to is gone. The original also tests state 1, a settler that waits in the
    // castle; its target is 0 there, and no flag has slot 0 (the dummy of the flag table), so the test never hits. The engine's
    // flag table has no dummy, so a flag can hold slot 0 and the test is left out: a settler that waits in a storage goes on no errand.
    // A walk to a storage (ToStorage) has no flag of its own either: its target is 0 only as the encoded byte. Null for a settler that
    // goes on no errand.
    static Errand? HeadsTo(Settler settler) => settler.Activity.GoingTo;

    // Whether the settler walks to the road that leaves the flag in the direction.
    static bool HeadsToRoad(Settler settler, int flag, int direction) =>
        HeadsTo(settler) is ToRoad road && road.At == flag && road.Direction == direction;

    // The settler's walk is turned home: it goes on to a storage whatever it was walking to.
    void SendHome(int walker, Settler settler)
    {
        settler.Activity = settler.Activity.Redirected(new ToStorage());
        beginWalkHome(walker);
    }

    // The cause the building at the slot was taken down with, removal for a building no raze took down.
    Cause RazedCauseOf(int slot) => _razedBuildings.GetValueOrDefault(history.BuildingId(slot), Cause.Removal);

    // Records the settler's event: it carries the raze command's cause on until it idles (History.CarryCause); a change ticks after the
    // command takes the cause the settler already carries, else removal.
    void Touch(int slot, string type, string? other = null)
    {
        if (_raze is { IsCommand: true } command)
        {
            history.CarryCause(slot, command);
        }

        history.RecordSettler(slot, type, RazeCause, other);
    }

    void TouchFlag(int slot, string type, string? other = null) => history.RecordFlag(slot, type, RazeCause, other);

    void TouchBuilding(Building building, string type) =>
        history.RecordBuilding(buildings.SlotOf(building), type, RazeCause);

    /// <summary>The flag on the node is taken down where the click allows it; false (and nothing changed) where it does not.</summary>
    public bool RemoveFlagAt(int x, int y, int player = 0)
    {
        var index = Map.Index(x, y);
        if (ClickClass(index, player) != 2)
        {
            return false;
        }

        _raze = Cause.Razed(history.FlagId(Map.At(index).LinkedSlot)) with { Sender = sender?.Invoke() };
        TakeFlagDown(index);
        _raze = null;

        return true;
    }

    /// <summary>The building on the node is taken down where the click allows it; false (and nothing changed) where it does not.</summary>
    public bool RemoveBuildingAt(int x, int y, int player = 0)
    {
        var index = Map.Index(x, y);
        if (ClickClass(index, player) != 3 || movement.BuildingAt(index) is not { } building)
        {
            return false;
        }

        _raze = Cause.Razed(history.BuildingId(buildings.SlotOf(building))) with { Sender = sender?.Invoke() };
        TakeBuildingDown(building);
        _raze = null;

        return true;
    }

    /// <summary>The road through the node is taken down where the click allows it; false (and nothing changed) where it does not.</summary>
    public bool RemoveRoadAt(int x, int y, int player = 0)
    {
        var index = Map.Index(x, y);
        if (ClickClass(index, player) != 4)
        {
            return false;
        }

        return TakeRoadDownAt(index);
    }

    // 0x462e1d: the road through the node is taken down, from the node's first two road bits; false where the node holds no two
    // directions among 0 to 5 or no road passes it. On a flag the two bits are two roads, and both go (TakeDownFrom).
    bool TakeRoadDownAt(int index)
    {
        var nodeRoads = Map.At(index).Roads;
        if (nodeRoads.Count < 2 || RoadBits(nodeRoads) is not { } bits)
        {
            return false;
        }

        var (first, second) = bits;
        if (Map.At(index).FlagMark)
        {
            // 0x444b29 walks the first and the last direction to a flag, and where one leads to none nothing goes.
            var slot = Map.At(index).LinkedSlot;
            if (roads.RoadAt(slot, first) is null || roads.RoadAt(slot, nodeRoads.Last) is null)
            {
                return false;
            }

            TakeDownFrom(index, first);
            TakeDownFrom(index, second);

            return true;
        }

        if (RoadThrough(index) is not { } road)
        {
            return false;
        }

        Raze(
            road,
            () =>
            {
                TakeRoadDown(index, first);
                TakeRoadDown(index, second);
            }
        );

        return true;
    }

    // The road that leaves the flag on the node in the direction is taken down, both its ends included: the step along a road of one step
    // (0x463204) ends at the other flag, and this flag loses its end of the road the same way. Nothing goes where no road leaves it there.
    void TakeDownFrom(int flagNode, int direction)
    {
        if (roads.RoadAt(Map.At(flagNode).LinkedSlot, direction) is { } road)
        {
            Raze(
                road,
                () =>
                {
                    TakeRoadDown(flagNode, direction);
                    EndOfRoad(flagNode, direction);
                }
            );
        }
    }

    // A road goes: its bits and ends by takeDown, then the road itself. A road has no ID: its cause names the flag it leaves from.
    void Raze(Road road, Action takeDown)
    {
        var outer = _raze;
        _raze ??= Cause.Razed(history.FlagId(road.FromSlot)) with { Sender = sender?.Invoke() };
        takeDown();
        roads.Remove(road);
        _raze = outer;
        carriers.ForgetCause(road);
    }

    // The take-down and the split walk from a node along its first two road bits (0x462e1d, 0x4662e2); a second bit found at 4
    // with bit 5 set is taken for 5. Null where the node holds no two directions among 0 to 5.
    static (int First, int Second)? RoadBits(RoadSet nodeRoads)
    {
        var first = nodeRoads.First;
        if (first > 5)
        {
            return null;
        }

        for (var second = first + 1; second <= 5; second++)
        {
            if (nodeRoads.Has(second))
            {
                return (first, second == 4 && nodeRoads.Has(5) ? 5 : second);
            }
        }

        return null;
    }

    /// <summary>
    /// Throws the <see cref="InvalidOperationException"/> of <see cref="SplitRoad"/> where a road passes the node and its bits
    /// hold no two directions among 0 to 5; changes nothing.
    /// </summary>
    public void CheckSplit(int index)
    {
        if (RoadThrough(index) is not null)
        {
            _ = SplitBits(index);
        }
    }

    (int First, int Second) SplitBits(int index) =>
        RoadBits(Map.At(index).Roads)
        ?? throw new InvalidOperationException($"the node {index} holds no two road directions to split along");

    // The road that passes a node that holds no flag.
    Road? RoadThrough(int index)
    {
        foreach (var road in roads.Roads)
        {
            var node = Map.Index(flags[road.FromSlot].X, flags[road.FromSlot].Y);
            for (var step = 0; step < road.Directions.Count - 1; step++)
            {
                node = NodeAfter(node, road.Directions[step]);
                if (node == index)
                {
                    return road;
                }
            }
        }

        return null;
    }

    // 0x463204: the road's bits are taken from the node on in one direction until the flag at its end; the settlers on the way
    // are dismissed, and the flag at the end loses its road (EndOfRoad).
    void TakeRoadDown(int index, int direction)
    {
        DismissWaiting(index);
        if (
            movement.Occupant(index) is { } standing
            && settlers[standing].Activity is Walks or WalksRoad
            && Back(settlers[standing]) == direction
        )
        {
            Dismiss(standing);
        }

        Map.At(index).Roads = Map.At(index).Roads.Without(direction);
        while (true)
        {
            index = NodeAfter(index, direction);
            var back = (direction + 3) % 6;
            Map.At(index).Roads = Map.At(index).Roads.Without(back);
            var rest = Map.At(index).Roads;
            if (Map.At(index).FlagMark)
            {
                EndOfRoad(index, back);

                return;
            }

            if (rest.IsEmpty)
            {
                return;
            }

            direction = rest.First;
            Map.At(index).Roads = rest.Without(direction);
            DismissWaiting(index);
            if (movement.Occupant(index) is { } onRoad && settlers[onRoad].Activity is Walks or WalksRoad)
            {
                Dismiss(onRoad);
            }
        }
    }

    // The flag at the end of a road that was taken down (0x463204 from 0x46358c): a settler on the flag that came along the road
    // is dismissed; the flag's item loses the road's carrier bits, the settlers on their way to the road's end go home, and the
    // goods that were to go along the road lose that direction.
    void EndOfRoad(int index, int back)
    {
        var slot = Map.At(index).LinkedSlot;
        if (
            movement.Occupant(index) is { } standing
            && settlers[standing].Activity is HandsOver or WalksRoad or Walks
            && Back(settlers[standing]) == back
        )
        {
            Dismiss(standing);
        }

        var side = flags[slot].Side(back);
        var carrierOnTheWay = side.CarrierOnTheWay;
        side.EndRoad();
        if (carrierOnTheWay)
        {
            for (var walker = 0; walker < settlers.Count; walker++)
            {
                if (HeadsToRoad(settlers[walker], slot, back))
                {
                    SendHome(walker, settlers[walker]);
                    Touch(walker, EventType.EndOfRoad, history.FlagId(slot).ToString());
                }
            }
        }

        side.Wait(null);
        for (var place = Flag.PlaceCount - 1; place >= 0; place--)
        {
            var good = flags[slot].Places[place];
            if (!good.IsEmpty && good.Way == back)
            {
                good.Direct(null);
                flags[slot].MarkGoodsTurnDue();
            }
        }

        TouchFlag(slot, EventType.EndOfRoad);
    }

    // 0x46385b: a settler on a road that goes is dismissed. One on its way to a building
    // at a flag frees the building's wait for a worker; one on its way to a road frees the road's carrier-on-the-way bits; one
    // that carries a good counts it lost. It then looks for the nearest flag on the way home (state 0x19, a boatman
    // who is not walking to the road 0x1a).
    // The lost good and the walk to the road are emulated with a boatman (boatman-removals.txt, click-carrying and
    // castle-coming), a knight on his way to a building with a knight (military-removals.txt, knight-road-gone), and a
    // worker on its way to a building with a worker (land-road-walks.txt, worker-on-road).
    void Dismiss(int slot)
    {
        var settler = settlers[slot];
        if (settler.Activity is Walks walks)
        {
            if (walks.Errand is ToBuilding toBuilding)
            {
                if (buildings.OfFlag(toBuilding.At) is { } building)
                {
                    // The original counts the knights on their way and the low fill counter in one byte (byte 8), which it
                    // lowers where no worker is on the way; the engine holds them apart.
                    if (building.WorkerOnTheWay)
                    {
                        building.WorkerOnTheWay = false;
                    }
                    else if (building.KnightsComing > 0)
                    {
                        building.KnightsComing--;
                    }
                    else if (building.FillLow != 0xff)
                    {
                        building.SetFill(FillCounter.Low, building.FillLow - 1);
                    }

                    TouchBuilding(building, EventType.Dismiss);
                }
            }
            else if (walks.Errand is ToRoad toRoad)
            {
                flags[toRoad.At].Side(toRoad.Direction).ForgetExpectedCarrier();
                TouchFlag(toRoad.At, EventType.Dismiss);
                if (roads.RoadAt(toRoad.At, toRoad.Direction) is { } road)
                {
                    var (far, farDirection) = RoadNetwork.FarEnd(road, toRoad.At, toRoad.Direction);
                    flags[far].Side(farDirection).ForgetExpectedCarrier();
                    TouchFlag(far, EventType.Dismiss);
                }
            }
        }
        else if (WalkingActivity.LoadOf(settler.Activity) is { } load)
        {
            CountLost(load.Good, load.Destination);
        }

        // A boatman who is not on a walk rows ashore from where he is (state 0x1a); one still on his way walks home.
        movement.Become(
            settler,
            settler is { Job: Boatman, Activity: not Walks } ? new SeeksShore() : new SearchesHome()
        );
        beginWalkHome(slot);
        Touch(slot, EventType.Dismiss);
    }

    // 0x463ef9: the carriers that wait at a node next to a flag (the states 0x42, 0x43, 0x45) are told to go home (state 0x44).
    void DismissWaiting(int index)
    {
        for (var slot = 0; slot < settlers.Count; slot++)
        {
            var settler = settlers[slot];
            if (Map.Index(settler.X, settler.Y) != index)
            {
                continue;
            }

            if (settler.Activity is WaitsToGoHome)
            {
                return;
            }

            if (settler.Activity is WaitsOffRoad waiting)
            {
                movement.Become(settler, new WaitsToGoHome { Approach = waiting.Approach });
                Touch(slot, EventType.DismissWaiting);

                return;
            }
        }
    }

    // 0x464008: a carrier that waits at a node next to a flag is taken with the settlers on the road (state 0x45); its slot, or -1.
    int TakeWaiting(int index)
    {
        for (var slot = 0; slot < settlers.Count; slot++)
        {
            var settler = settlers[slot];
            if (Map.Index(settler.X, settler.Y) != index)
            {
                continue;
            }

            switch (settler.Activity)
            {
                case WaitsAtFlag or ClaimsNode:
                    movement.Become(
                        settler,
                        new WaitsToRejoin { Approach = ((WaitsOffRoad)settler.Activity).Approach }
                    );
                    Touch(slot, EventType.TakeWaiting);

                    return slot;
                case WaitsToRejoin:
                    return slot;
                case WaitsToGoHome:
                    return -1;
            }
        }

        return -1;
    }

    // State 0x44 (0x43007b): a dismissed carrier that waited takes the node it stands on where no settler stands and goes
    // home (state 0x19, a boatman 0x1a); else it tries again at its next turn.
    void Dismissed(int slot, Settler settler)
    {
        var node = Map.Index(settler.X, settler.Y);
        if (movement.Occupant(node) is not null)
        {
            return;
        }

        movement.Occupy(node, slot);
        settler.Stamp = movement.Clock;
        settler.Timer = 0;
        movement.Become(settler, settler.Job is Boatman ? new SeeksShore() : new SearchesHome());
        beginWalkHome(slot);
        Touch(slot, EventType.Dismissed);
    }

    // State 0x45 (0x4300f1): a carrier that waited at the end of a road that was joined takes state 0x43 with the highest road
    // direction of its node as its heading, and runs that state at once.
    void Rejoined(int slot, Settler settler)
    {
        var approach = ((WaitsToRejoin)settler.Activity).Approach;
        movement.Become(
            settler,
            new ClaimsNode { Heading = Heading.Facing(Map.At(settler.X, settler.Y).Roads.Last), Approach = approach }
        );
        Touch(slot, EventType.Rejoined);
        carriers.Claim(slot, settler);
    }

    // 0x462c8d: a good that is lost (carried by a settler who is dismissed, lying on a flag that is taken down, or held in an outstanding
    // slot of a storage that is taken down) is counted back.
    // The goods 14 and 15 count against the total of resource 1; a good that has a kind counts against the byte of the fill of
    // the building at its destination flag, except the buildings with a storage. **Not ported:** a destination flag with no
    // building, where the original reads a null pointer.
    void CountLost(Good good, int? destination)
    {
        if (movement.Tables.CountsAgainstResource1(good))
        {
            Map.Resource1Total--;
        }

        if (
            destination is { } flag
            && buildings.CountOneLess(flag, movement.Tables.FillCounterOf(good), movement.Tables) is { } building
        )
        {
            TouchBuilding(building, EventType.CountLost);
        }
    }

    sealed record Walked
    {
        public required int Steps { get; init; }

        public required List<int> Settlers { get; init; }

        public required int Far { get; init; }

        public required int FarDirection { get; init; }
    }

    // 0x463a40: the walk along the road that leaves the flag in a direction, to the flag at its end. It counts the steps, takes
    // the settlers on the road (a carrier in state 3 that is not marked to go, at the first flag and at the far flag only when
    // it came along the road; a carrier that waits next to a flag takes state 0x45), and gives the far flag and the direction
    // the road leaves it in.
    Walked Gather(int index, int direction)
    {
        var gathered = new List<int>();
        DismissWaiting(index);
        if (
            movement.Occupant(index) is { } standing
            && settlers[standing] is { Activity: WalksRoad { Marked: false } } first
            && Back(first) == direction
        )
        {
            first.Activity = WalkingActivity.Cleared(first.Activity);
            Touch(standing, EventType.Gather);
            gathered.Add(standing);
        }

        var steps = 0;
        while (true)
        {
            steps++;
            index = NodeAfter(index, direction);
            var back = (direction + 3) % 6;
            var rest = Map.At(index).Roads.Without(back);
            if (Map.At(index).FlagMark)
            {
                if (
                    movement.Occupant(index) is { } atEnd
                    && settlers[atEnd] is { Activity: HandsOver or WalksRoad { Marked: false } } last
                    && Back(last) == back
                )
                {
                    last.Activity = WalkingActivity.Cleared(last.Activity);
                    Touch(atEnd, EventType.Gather);
                    gathered.Add(atEnd);
                }

                return new Walked
                {
                    Steps = steps,
                    Settlers = gathered,
                    Far = Map.At(index).LinkedSlot,
                    FarDirection = back,
                };
            }

            direction = rest.First;
            if (TakeWaiting(index) is var waiting and >= 0)
            {
                gathered.Add(waiting);
            }

            if (
                movement.Occupant(index) is { } onRoad
                && settlers[onRoad] is { Activity: WalksRoad { Marked: false } } passing
            )
            {
                passing.Activity = WalkingActivity.Cleared(passing.Activity);
                Touch(onRoad, EventType.Gather);
                gathered.Add(onRoad);
            }
        }
    }

    // The directions of a road walked from one of its flags, the road leaving that flag in a direction.
    static List<Direction> PathFrom(Road road, int flag, int direction) =>
        road.FromSlot == flag && road.FromDirection == direction
            ? [.. road.Directions]
            : [.. road.Directions.Reverse().Select(step => step.Opposite)];

    /// <summary>
    /// 0x462153: the flag on the node is taken down with no check of the click (public for the test of the join of two water
    /// roads, whose flag the original's click refuses). A flag with two roads (the check allows no other number) joins them into one
    /// between the flags at their far ends; the flag then goes as a flag with no road does: the node loses its flag mark, object,
    /// and link, the settlers on their way to it go home, the goods that lie on it are counted lost, and its slot is free.
    /// </summary>
    public void TakeFlagDown(int index)
    {
        var slot = Map.At(index).LinkedSlot;
        if (movement.Occupant(index) is { } standing)
        {
            var settler = settlers[standing];
            if (settler.Activity is WaitsOutStep or StepsOntoFlag)
            {
                // The step's wait ends in the search for a flag home instead of the activity it was for.
                settler.Activity = settler.Activity switch
                {
                    WaitsOutStep wait => wait with { Then = movement.HomeSearchAfterStep(wait.Then) },
                    StepsOntoFlag step => step with { Then = movement.HomeSearchAfterStep(step.Then) },
                    var other => other,
                };
                Touch(standing, EventType.TookFlagDown);
            }
            else if (settler.Activity is Walks && Map.At(index).Roads.IsEmpty)
            {
                movement.Become(settler, movement.HomeSearchFrom(settler.Activity));
                beginWalkHome(standing);
                Touch(standing, EventType.TookFlagDown);
            }
        }

        if (!Map.At(index).Roads.IsEmpty)
        {
            JoinRoads(index, slot);
        }

        Map.At(index).FlagMark = false;
        for (var walker = 0; walker < settlers.Count; walker++)
        {
            if (HeadsTo(settlers[walker]) is { } errand and not ToStorage && errand.Flag == slot)
            {
                SendHome(walker, settlers[walker]);
                Touch(walker, EventType.TookFlagDown, history.FlagId(slot).ToString());
            }
        }

        Map.At(index).Object = MapObject.None;
        Map.At(index).ClearLink();
        for (var place = 7; place >= 0; place--)
        {
            var good = flags[slot].Places[place];
            if (!good.IsEmpty)
            {
                CountLost(good.Good, good.Destination);
            }
        }

        // The event that ends the flag, recorded while the slot still holds it. Both events carry the same state: the spec records
        // one event per rule change, and the second one is the end of the slot.
        TouchFlag(slot, EventType.TookFlagDown);
        TouchFlag(slot, EventType.FreeFlagSlot);
        // Frees the flag's slot (0x45d974): the item keeps its values until a new flag takes the slot; the table's count falls
        // past the free slots at its end.
        flags.Free(slot);
    }

    // The settlers on a road count on it up to the capacity of its length class (the table 0x462acd, less one for a road that
    // a carrier is on its way to, in the split): the status bit is set at both ends and the number goes into the low nibble of
    // both road bytes; a capacity below 0 counts as 0 (the all-zero table RuleTables falls back to with no install, less
    // one; the original's table has no 0); the settlers beyond the capacity, taken from the start of the list, are marked to
    // go (the next state 0xff, a waiting carrier takes state 0x44) and a good they carry is lost. A road with no
    // settler keeps its bytes.
    void CountCarriers(List<int> onRoad, (int Flag, int Direction) a, (int Flag, int Direction) b, int capacity)
    {
        if (onRoad.Count == 0)
        {
            return;
        }

        flags[a.Flag].Side(a.Direction).HoldCarrier();
        flags[b.Flag].Side(b.Direction).HoldCarrier();
        var kept = onRoad.Count;
        if (capacity < onRoad.Count)
        {
            kept = Math.Max(capacity, 0);
            var excess = onRoad.Count - kept;
            foreach (var carrierSlot in onRoad)
            {
                var carrier = settlers[carrierSlot];
                if (carrier.Activity is WaitsToRejoin rejoining)
                {
                    movement.Become(carrier, new WaitsToGoHome { Approach = rejoining.Approach });
                }
                else
                {
                    // The carrier is marked to go and drops its good; its item keeps the good's destination (the residue).
                    var load = WalkingActivity.LoadOf(carrier.Activity);
                    movement.Become(
                        carrier,
                        carrier.Activity switch
                        {
                            WalksRoad road => road with { Marked = true, Waits = 0, Load = null },
                            HandsOver hands => hands with { Marked = true, Load = null },
                            var other => other,
                        }
                    );
                    if (load is { } lost)
                    {
                        CountLost(lost.Good, lost.Destination);
                    }
                }

                if (--excess == 0)
                {
                    break;
                }
            }
        }

        flags[a.Flag].Side(a.Direction).KeepCarriers(kept);
        flags[b.Flag].Side(b.Direction).KeepCarriers(kept);
    }

    // The join of the two roads of a flag (0x462153): one road of the summed length between the flags at the far ends. The
    // settlers on the old roads count on the new one (CountCarriers). The new road is a water road where both old roads are
    // (the take-down writes no land bit at the far flags, so each far flag keeps the bit of its own road, and the original's
    // click only takes down a flag whose roads are land; the engine keeps one kind for the road).
    // **Inferred:** the case of more settlers than the length class holds (the mark 0xff) is read from the code; no emulator or
    // debugger run reaches it. Open lead in docs/milestones/m3-first-loop.md (more settlers on a joined road than its class holds).
    void JoinRoads(int index, int slot)
    {
        // **Inferred:** a bit with no road there is the mark of a hut standing at the flag (PlaceBuilding), no road bit. Nothing
        // shows that the original (0x462153) masks it so: its click refuses a flag with a hut (ClickClass) and a hut's removal
        // clears the mark first, so only a direct TakeFlagDown reaches this. A guard for a state the original's input never reaches.
        var ways = Enumerable.Range(0, 6).Where(direction => roads.RoadAt(slot, direction) is not null).ToList();

        // **Stand-in** (ADR 0026; docs/rules/removal.md, "A road of one step at a lost flag"): the original joins the first road and the last
        // whatever their number. With one road it joins the road with itself, and with more than two it leaves the others with no end. Here
        // the roads between the first and the last go, and so does a road that is both.
        foreach (var between in ways.Skip(1).SkipLast(1))
        {
            TakeDownFrom(index, between);
        }

        if (
            ways.Count == 0
            || roads.RoadAt(slot, ways[0]) is not { } roadA
            || roads.RoadAt(slot, ways[^1]) is not { } roadB
        )
        {
            return;
        }

        var (first, last) = (ways[0], ways[^1]);
        if (roadA == roadB)
        {
            TakeDownFrom(index, first);

            return;
        }

        var a = Gather(index, first);
        var b = Gather(index, last);
        var path = PathFrom(roadA, slot, first).AsEnumerable().Reverse().Select(step => step.Opposite).ToList();
        path.AddRange(PathFrom(roadB, slot, last));
        roads.Remove(roadA);
        roads.Remove(roadB);
        carriers.ForgetCause(roadA);
        carriers.ForgetCause(roadB);
        roads.Add(
            new Road
            {
                FromSlot = a.Far,
                FromDirection = a.FarDirection,
                ToSlot = b.Far,
                ToDirection = b.FarDirection,
                Directions = path,
                Water = roadA.Water && roadB.Water,
            }
        );

        var sideA = flags[a.Far].Side(a.FarDirection);
        var sideB = flags[b.Far].Side(b.FarDirection);
        sideA.Reroute(b.FarDirection);
        sideB.Reroute(a.FarDirection);
        var length = LengthClass.OfSteps(path.Count);
        sideA.SetLength(length, carrierOnTheWay: false);
        sideB.SetLength(length, carrierOnTheWay: false);
        var onRoad = a.Settlers.Concat(b.Settlers).ToList();
        CountCarriers(
            onRoad,
            (a.Far, a.FarDirection),
            (b.Far, b.FarDirection),
            movement.Tables.RoadCapacity(length.Value)
        );

        // The flags at the ends of the new road, naming each other, and the carriers now on it, naming its two flags.
        TouchFlag(a.Far, EventType.JoinRoads, history.FlagId(b.Far).ToString());
        TouchFlag(b.Far, EventType.JoinRoads, history.FlagId(a.Far).ToString());
        foreach (var carrierSlot in onRoad)
        {
            Touch(carrierSlot, EventType.JoinRoads, $"{history.FlagId(a.Far)} {history.FlagId(b.Far)}");
        }

        for (var walker = 0; walker < settlers.Count; walker++)
        {
            var settler = settlers[walker];
            if (HeadsToRoad(settler, a.Far, a.FarDirection) || HeadsToRoad(settler, b.Far, b.FarDirection))
            {
                SendHome(walker, settler);
                Touch(walker, EventType.JoinRoads);
            }
        }
    }

    /// <summary>
    /// Takes the building down as the game's own pass does (a computer player's take-down of a site or of an empty mine), with no click: the
    /// effects of the click's take-down without its checks. The capture of a castle takes it down here too (<c>0x430515</c> to <c>0x430595</c> calls
    /// <c>0x4617fd</c> for the castle): the storage branch frees the castle's item and its settlers, the castle burns, its owner's land is updated,
    /// and where its worker is inside the castle-only steps run.
    /// </summary>
    public void TakeDown(Building building) => TakeBuildingDown(building);

    // 0x4617fd (the castle's too, by the capture): the building is marked taken down (it burns for 0x7ff clock units, Burn), its
    // node and its flag lose the marks of the building, its worker walks home, the goods that wait for it lose their destination
    // (ReleaseGoodsFor), and its flag goes where no road leaves it. A military building first gives its territory up where a knight
    // stands inside (the update runs with the building marked, so it claims nothing), and it sends its knights home where its
    // status bit 6 is set (they stay inside where it is not: a layout's garrison, 0x41f2d2 sets only the occupied bit). A building
    // that is marked already is left as it is (0x4617fd tests the mark first). Where the building's own node and flag lose their owner in that
    // update, the flag is taken down inside it and the steps after the update run on the freed flag as the original's do (guard-hut-chain).
    void TakeBuildingDown(Building building)
    {
        if (building.IsDemolishing)
        {
            return;
        }

        // 0x462ad5: the player's first sites that name the building's slot are forgotten (the original does it before its mark test, which
        // changes nothing: a marked building was forgotten when it was marked).
        players?.Emergency(building.Player).Forget(buildings.SlotOf(building));
        var flag = flags[building.Flag];
        var flagNode = Map.Index(flag.X, flag.Y);
        building.IsDemolishing = true;
        ref var hutNode = ref Map.At(building.X, building.Y);
        hutNode.Roads = hutNode.Roads.Without(1);
        Map.At(flagNode).Roads = Map.At(flagNode).Roads.Without(4);
        // Byte 5 bit 4 stays set where the storage branch ran: only the other types' branch clears it (0x4617fd, LAB_00461c7d).
        building.AtWork = storages?.OfBuilding(buildings.SlotOf(building)) is not null;
        // The flag's request bytes +0x42 and +0x44 are cleared (0x4617fd, docs/rules/storehouse.md, "The take-down"): the flag is no storage's any more,
        // so the searches of the settlers pass it by.
        flag.IsStorage = false;
        building.SecondOfPair = false;
        building.MinerOut = false;
        building.Occupied = false;
        var knights = building.Knights.ToList();
        var isCastle = building.Type == BuildingType.Castle;
        if (knights.Count > 0 || isCastle)
        {
            // The castle's branch runs the update whatever it holds (0x4617fd, type 0x60).
            territory?.Update(building.X, building.Y);
        }

        // The gold a military building holds (the high nibble of byte 9) is lost with it: the game's total of resource 1 falls by it
        // (0x46199c, for the finished types 11, 21, 22, and the castle, docs/rules/military-gold.md). A site keeps its type but takes no
        // part in it (it has bit 7 and is no military building yet, docs/rules/removal.md), and the high nibble of its byte 9 counts
        // the stones on site.
        var isMilitary = building.Site is null && movement.Tables.Catalog.EntryOf(building.Type) is { KnightRoom: > 0 };
        if (building.Site is null && players is not null)
        {
            // 0x4617fd: a finished building's weight leaves its player's weight counter (+0x116); a site (bit 7 of its type byte) takes none off.
            players.Weight[building.Player] -= (uint)(movement.Tables.Catalog.EntryOf(building.Type)?.Weight ?? 0);
        }

        if (isMilitary)
        {
            Map.Resource1Total -= building.FillHigh >> 4;
        }

        building.Knights.Clear();
        building.KnightsComing = 0;
        building.FillLow = 0;
        building.FillHigh = 0;
        building.BoatProgress = 0;
        if (building.Site is { } site)
        {
            // The byte of the planks a site needs (+0x10) is cleared with the fills; the stones it needs stay, and nothing reads them.
            building.Site = site with
            {
                Planks = 0,
            };
        }

        // The flag's request words lose their classes (0x4617fd clears the bytes at flag +0x42 and +0x44; the ranks stay), so no
        // search finds the flag any more.
        foreach (var word in new[] { RequestWord.First, RequestWord.Second })
        {
            flag.ClearAsk(word);
        }

        FreeStorage(building);
        var worker = building.Worker;
        building.Worker = null;
        building.BurnLeft = 0x7ff;
        building.Stamp = movement.Clock;
        var wasWorking = building.WorkerInside;
        building.WorkerInside = false;
        _razedBuildings[history.BuildingId(buildings.SlotOf(building))] = RazeCause;
        TouchBuilding(building, EventType.TookBuildingDown);
        if (wasWorking)
        {
            if (isMilitary)
            {
                // The list of knights, from the head the building held (the last to enter) along each knight's link. A knight at
                // the door is no member of it yet: the door's turn sends it home.
                foreach (var knight in Enumerable.Reverse(knights))
                {
                    SendKnightHome(knight);
                }
            }
            else if (isCastle)
            {
                // The worker branch's own countdown (0x461e51): the burn of a castle with its worker inside runs from 0x1fff.
                building.BurnLeft = 0x1fff;
                SendCastleSettlerHome(building.Player);
            }
            else if (worker is { } standing)
            {
                SendWorkerHome(standing);
            }
        }

        ReleaseGoodsFor(building.Flag);
        if (Map.At(flagNode).Roads.IsEmpty && Map.At(flagNode).Object.Kind == MapObjectKind.Flag)
        {
            TakeFlagDown(flagNode);
        }
    }

    // The storage branch of 0x4617fd for a building with a storage item (the castle's is reached by the capture, TakeDown; docs/rules/storehouse.md,
    // "The take-down"): the goods of the item's outstanding slots (+0x3a to +0x3e) count lost toward their destinations, the second one only where the first
    // slot holds one (0x461a42 to 0x461a78), the item's gold counts lost off the total of resource 1 (+0x20 and +0x22 of the item), the item is freed with its stock, and the
    // settlers of the building's node in state 1 or 15 go on in slot order: the first twelve leave (state 0x1c), each further one is freed, and a
    // freed knight takes its weight off the owner's strength and its level's count. The original also lowers the count of every other job; the
    // engine holds only the knights'. The keeper, no settler of those states, is sent home by the worker branch that follows.
    void FreeStorage(Building building)
    {
        if (storages?.OfBuilding(buildings.SlotOf(building)) is not { } item)
        {
            return;
        }

        if (!item.FirstOutstanding.IsFree)
        {
            CountLost(item.FirstOutstanding.Good, item.FirstOutstanding.Destination);
            if (!item.SecondOutstanding.IsFree)
            {
                CountLost(item.SecondOutstanding.Good, item.SecondOutstanding.Destination);
            }
        }

        foreach (var entry in item.Catalog.Goods.Where(entry => entry.CountsAgainstResource1))
        {
            Map.Resource1Total -= item.Count(new Good { Name = entry.Name });
        }

        if (building.Type == BuildingType.Castle && players is not null)
        {
            players.FreedCastleItem[building.Player] = item;
        }

        storages.Free(item.Slot);
        var leaving = 12;
        var inside = Enumerable
            .Range(0, settlers.Count)
            .Where(slot =>
                settlers[slot] is { Activity: WaitsInCastle or Leaving } settler
                && settler.X == building.X
                && settler.Y == building.Y
            )
            .ToList();
        foreach (var slot in inside)
        {
            var settler = settlers[slot];
            if (leaving-- > 0)
            {
                movement.Become(settler, new ClaimsHomeNode(), movement.ResidueOf(settler.Activity));
                Touch(slot, EventType.SendWorkerHome);
                continue;
            }

            if (settler.Job is Knight knight && players is not null)
            {
                players.Strength[building.Player] -= 1 << knight.Level;
                players.KnightsAt[building.Player][knight.Level]--;
            }

            settlers.Free(slot);
        }
    }

    // The castle-only steps of the worker branch of 0x4617fd (type 0x60, status bit 6 set): the owner's morale adjustment (+0x15e) falls by 1, and the
    // castle's own settler, the one the word +0x16e names, loses its job and walks home (state 0x19 where it holds its node, else 0x1c). Player byte 3
    // bit 3, which the castle's placement set and this clears, is read by no routine of the dump, so the engine holds no such bit. The program
    // writes the settler of the slot blindly; the engine leaves a slot alone that no longer holds the castle's settler of the owner (inferred guard: a freed slot that another player's castle settler took over).
    void SendCastleSettlerHome(int owner)
    {
        if (players is null)
        {
            return;
        }

        players.MoraleAdjustment[owner]--;
        var slot = players.CastleSettler[owner];
        if (
            slot >= 0
            && slot < settlers.Count
            && !settlers.IsFree(slot)
            && settlers[slot].Job is CastleSettler
            && settlers[slot].Player == owner
        )
        {
            SendWorkerHome(slot);
        }
    }

    // A knight inside a military building that is taken down (the loop of 0x4617fd over the building's list): it keeps its job and its
    // timer; where its node's settler word is its own slot it takes state 0x19 with mode 0, else state 0x1c.
    void SendKnightHome(int slot)
    {
        var settler = settlers[slot];
        var residue = movement.ResidueOf(settler.Activity);
        if (movement.Occupant(Map.Index(settler.X, settler.Y)) == slot)
        {
            movement.Become(settler, new SearchesHome(), residue with { Mode = 0 });
            beginWalkHome(slot);
        }
        else
        {
            movement.Become(settler, new ClaimsHomeNode(), residue);
        }

        Touch(slot, EventType.SendWorkerHome);
    }

    /// <summary>
    /// <c>0x45ed5f</c>, the pass of the territory update that takes down what a player had on a node that lost its owner
    /// (<c>docs/rules/removal.md</c>): the building on the node, the road through it where it holds no flag, then for each of its six
    /// neighbours in the order east, south-east, south, west, north-west, north the building on it and, where the node holds a flag,
    /// the road that leaves the neighbour towards the node, and last the flag on the node. Each is taken down as the click would take
    /// it down, with no check of the click (the node has no owner now).
    /// </summary>
    /// <param name="x">The column of the node.</param>
    /// <param name="y">The row of the node.</param>
    public void TakeDownLostNode(int x, int y)
    {
        var index = Map.Index(x, y);
        TakeBuildingAt(index);
        var flagNode = Map.At(index).FlagMark;
        if (!flagNode && !Map.At(index).Roads.IsEmpty)
        {
            TakeRoadDownAt(index);
        }

        // Each neighbour's road bit that points back at the node: the opposite of the direction that leads to it.
        for (var direction = 0; direction < 6; direction++)
        {
            var neighbour = NodeAfter(index, direction);
            TakeBuildingAt(neighbour);
            if (flagNode && Map.At(neighbour).Roads.Has((direction + 3) % 6))
            {
                TakeRoadDownAt(neighbour);
            }
        }

        if (Map.At(index).Object.Kind == MapObjectKind.Flag)
        {
            TakeFlagDown(index);
        }
    }

    /// <summary>
    /// The take-down half of a capture (<c>0x4312ed</c> to <c>0x430a8d</c>, <c>docs/rules/military-fight.md</c>, "The capture"): the goods
    /// that wait for the building lose their destination, every building within two nodes of it is taken down whoever it belongs to, the seven
    /// nodes of the building take the conqueror's land (<see cref="Territory.HandOver"/>), the roads that touch the building's node or its
    /// four free neighbors are taken down (and a flag on one of them), and so are the roads that leave the building's flag. The building
    /// stays, with its flag, which takes the conqueror's player (its goods, carriers, and requests belong to the new owner's economy). The
    /// caller changes the building's owner.
    /// </summary>
    /// <param name="building">The captured building.</param>
    /// <param name="player">The conqueror.</param>
    public void HandOver(Building building, int player)
    {
        var flag = flags[building.Flag];
        var flagNode = Map.Index(flag.X, flag.Y);
        ReleaseGoodsFor(building.Flag);
        var (width, height) = (Map.Size.Width, Map.Size.Height);
        for (var dy = -2; dy <= 2; dy++)
        {
            for (var dx = -2; dx <= 2; dx++)
            {
                if (TerritoryClaim.Distance(dx, dy) == 2)
                {
                    TakeBuildingAt(Map.Index((building.X + dx) & (width - 1), (building.Y + dy) & (height - 1)));
                }
            }
        }

        territory?.HandOver(building, player);
        foreach (var (dx, dy) in AroundTheBuilding)
        {
            ClearForCapture(Map.Index((building.X + dx) & (width - 1), (building.Y + dy) & (height - 1)));
        }

        flag.Player = player;

        // The roads that leave the flag, by the direction bits of its node; the bit towards the building is the building's mark.
        for (var direction = 0; direction < 6; direction++)
        {
            if (direction != 4 && Map.At(flagNode).Roads.Has(direction))
            {
                TakeRoadDownAt(NodeAfter(flagNode, direction));
            }
        }
    }

    // The neighbors of a captured building that 0x430c5b clears: south-west, west, east, north-east, north-west (not the flag, not the node).
    static readonly (int Dx, int Dy)[] AroundTheBuilding = [(0, 1), (-1, 0), (1, 0), (0, -1), (-1, -1)];

    // 0x430c5b: a road through the node is taken down; a flag on it loses the roads of its neighbors that lead to it, and is taken down.
    void ClearForCapture(int index)
    {
        if (!Map.At(index).FlagMark)
        {
            if (!Map.At(index).Roads.IsEmpty)
            {
                TakeRoadDownAt(index);
            }

            return;
        }

        for (var direction = 0; direction < 6; direction++)
        {
            var neighbour = NodeAfter(index, direction);
            if (Map.At(neighbour).Roads.Has((direction + 3) % 6))
            {
                TakeRoadDownAt(neighbour);
            }
        }

        if (Map.At(index).Object.Kind == MapObjectKind.Flag)
        {
            TakeFlagDown(index);
        }
    }

    // 0x4617fd on a node whose object is a building (the object codes 2 to 4), a storehouse included (FreeStorage); the castle's branch is not
    // reached (its node holds its own claim outright).
    void TakeBuildingAt(int index)
    {
        if (
            movement.Tables.ClassOf(Map.At(index).Object) is { IsBuilding: true, IsCastle: false }
            && movement.BuildingAt(index) is { } building
        )
        {
            TakeBuildingDown(building);
        }
    }

    // The worker inside a building that is taken down: a settler of the job 4 loses its job; it walks home from where it stands
    // (state 0x19 where it holds its node, else state 0x1c to claim it).
    void SendWorkerHome(int slot)
    {
        var settler = settlers[slot];
        var residue = movement.ResidueOf(settler.Activity);
        if (settler.Job is CastleSettler)
        {
            // The settler keeps its identity and takes the carrier's job; the mode byte of its item is cleared.
            settler.TakeUp(new Carrier());
            residue = movement.ResidueOf(settler.Activity) with { Mode = 0 };
        }

        settler.Timer = 0;
        if (movement.Occupant(Map.Index(settler.X, settler.Y)) == slot)
        {
            movement.Become(settler, new SearchesHome(), residue);
            beginWalkHome(slot);
        }
        else
        {
            movement.Become(settler, new ClaimsHomeNode(), residue);
        }

        Touch(slot, EventType.SendWorkerHome);
    }

    // 0x4312ed: what waits for the building at a flag is released. A settler on its way to the flag (the mode below 0: a worker to the building, a settler
    // that walks to the storage picked at that flag) goes home, and picks a storage again.
    // A carrier that carries a good there loses the destination, and so does a keeper who takes a good out of his storage. A good on any flag that was to go to the flag loses its
    // destination and its direction, and the flag gets its turn again. The loop over the storage items (0x431882 to 0x431924) empties
    // each outstanding slot that names the flag, the second one first. The second slot moves up into an emptied first one. The good is gone: it does not return
    // to the stock, and nothing counts it lost. The loop reads the destination alone, so a free slot that still names the flag counts as well.
    void ReleaseGoodsFor(int flag, bool walkersToo = true)
    {
        for (var walker = 0; walker < settlers.Count; walker++)
        {
            var settler = settlers[walker];
            if (
                walkersToo
                && HeadsTo(settler) is { } errand and (ToBuilding or ToStorage { Target: not null })
                && errand.Flag == flag
            )
            {
                SendHome(walker, settler);
                Touch(walker, EventType.ReleaseGoodsFor, history.FlagId(flag).ToString());
            }
            else if (WithoutDestination(settler.Activity, flag) is { } unbound)
            {
                settler.Activity = unbound;
                Touch(walker, EventType.ReleaseGoodsFor, history.FlagId(flag).ToString());
            }
        }

        for (var holder = 0; holder < flags.Count; holder++)
        {
            var released = false;
            for (var place = 7; place >= 0; place--)
            {
                var good = flags[holder].Places[place];
                if (good.IsEmpty || good.Destination != flag)
                {
                    continue;
                }

                released = true;
                good.SendTo(null);
                flags[holder].MarkGoodsTurnDue();
                if (good.Way is not { } way)
                {
                    continue;
                }

                good.Direct(null);
                var best = 0;
                var bestPlace = -1;
                for (var other = 0; other < Flag.PlaceCount; other++)
                {
                    var candidate = flags[holder].Places[other];
                    if (!candidate.IsEmpty && candidate.Way == way && best < goods.TransportPriority(candidate.Good))
                    {
                        best = goods.TransportPriority(candidate.Good);
                        bestPlace = other;
                    }
                }

                flags[holder].Side(way).Wait(bestPlace >= 0 ? bestPlace : null);
            }

            if (released)
            {
                TouchFlag(holder, EventType.ReleaseGoodsFor, history.FlagId(flag).ToString());
            }
        }

        foreach (var item in storages?.All ?? [])
        {
            if (item.SecondOutstanding.Destination == flag)
            {
                item.SecondOutstanding = item.SecondOutstanding with { Good = Good.None };
            }

            if (item.FirstOutstanding.Destination == flag)
            {
                item.TakeOutstanding();
            }
        }
    }

    // The activity of a settler whose good is bound for the flag, without that destination: a carrier on his road, and a keeper with a good at his door
    // (state 0xb), on the step (state 5 before 0xd), or on the flag (state 0xd). Null for any other settler.
    static Activity? WithoutDestination(Activity activity, int flag) =>
        activity switch
        {
            WalksRoad { Load: { } load } road when load.Destination == flag => road with
            {
                Load = load with { Destination = null },
            },
            StepsOutWithGood steps when steps.Destination == flag => steps with { Destination = null },
            WaitsOutStep { Then: PutsDownGood lays } wait when lays.Destination == flag => wait with
            {
                Then = lays with { Destination = null },
            },
            PutsDownGood lays when lays.Destination == flag => lays with { Destination = null },
            _ => null,
        };

    /// <summary>
    /// The goods part of the release (<c>0x4311e6</c>), which a storage's refusing or emptying goods switch runs: a carrier's good, a keeper's good, and each good on
    /// a flag that was to go to the flag lose it, the flags get their turn again, and the outstanding slots of the storages that name the flag are emptied. The events take the command's <paramref name="cause"/>.
    /// </summary>
    public void ReleaseCarrierGoods(int flag, Cause cause)
    {
        _raze = cause;
        try
        {
            ReleaseGoodsFor(flag, walkersToo: false);
        }
        finally
        {
            _raze = null;
        }
    }

    /// <summary>
    /// The building pass for a building that burns (0x42cb2d): the time since its last turn comes off the countdown of 0x7ff in
    /// its worker word, and when that wraps the building is gone.
    /// </summary>
    public void Burn(int slot, Building building)
    {
        var elapsed = ClockUnits.Since(movement.Clock, building.Stamp);
        building.Stamp = movement.Clock;
        var left = building.BurnLeft;
        building.BurnLeft = (ushort)(left - elapsed);
        history.RecordBuilding(slot, EventType.Burn, RazedCauseOf(slot));
        if (left < elapsed)
        {
            FreeBuilding(slot);
        }
    }

    // 0x42cf9d for a building without a territory: the node loses its lake mark, object, and link, and the slot is free; the
    // table's count falls past the free slots at its end.
    void FreeBuilding(int slot)
    {
        var building = buildings[slot];
        var node = Map.Index(building.X, building.Y);
        ref var freed = ref Map.At(node);
        freed.LakeMark = false;
        freed.Object = MapObject.None;
        freed.ClearLink();
        // The event that ends the building, recorded while the slot still holds it.
        history.RecordBuilding(slot, EventType.FreeBuilding, RazedCauseOf(slot));
        _razedBuildings.Remove(history.BuildingId(slot));
        forgetPlacement(history.BuildingId(slot));
        buildings.Free(slot);
    }

    /// <summary>
    /// The flag in the slot has just been put on the node of a road: the road becomes two roads that meet at the flag, and the
    /// settlers on it go to the half they stand on or walk to (Gather and the carrier on its way). The half that holds no
    /// carrier or boatman asks the storages for one at the next flag pass of its flags. The request takes the
    /// cause. A node that holds no road changes nothing. A node of a road whose bits hold no two directions among 0 to
    /// 5 throws <see cref="InvalidOperationException"/> naming the node; a caller runs <see cref="CheckSplit"/> before
    /// it puts the flag down, so the failure leaves no flag behind.
    /// </summary>
    public void SplitRoad(int index, int slot, Cause cause)
    {
        if (RoadThrough(index) is { } road)
        {
            Split(road, index, slot, SplitBits(index), cause);
        }
    }

    /// <summary>
    /// The roads that pass around the flag in the slot are led through it (<c>0x4655d4</c>, which the computer player runs after a flag it placed,
    /// <c>docs/rules/computer-roads.md</c>, "The follow-up of a placed flag"): for each direction and the next one in which the flag has no road,
    /// a road that runs between those two neighbors of the player goes by the flag instead (<c>0x465d55</c>) and is split there as
    /// <see cref="SplitRoad"/> splits it. A road that leads from the flag back to it afterwards is taken down. Returns false, and changes nothing,
    /// where no road passes around the flag.
    /// </summary>
    /// <param name="index">The flag's node.</param>
    /// <param name="slot">The flag's slot.</param>
    /// <param name="cause">The cause of the command.</param>
    public bool TakeInPassingRoads(int index, int slot, Cause cause)
    {
        var taken = false;
        for (var direction = 0; direction < Direction.Count; direction++)
        {
            var next = (direction + 1) % Direction.Count;
            var around = Map.At(index).Roads;
            if (around.Has(direction) || around.Has(next))
            {
                continue;
            }

            // The two neighbors lie one step apart, two directions on from the one that leads to the first.
            var first = NodeAfter(index, direction);
            var second = NodeAfter(index, next);
            var along = (direction + 2) % Direction.Count;
            if (
                !Map.At(first).Roads.Has(along)
                || Map.At(first).Owner != Map.At(index).Owner
                || Bend(index, first, second, direction) is not { } bent
            )
            {
                continue;
            }

            Turn(first, along, (direction + 3) % Direction.Count);
            Turn(second, (direction + 5) % Direction.Count, (direction + 4) % Direction.Count);
            Map.At(index).Roads = around.With(direction).With(next);
            Split(bent, index, slot, (direction, next), cause);
            taken = true;
        }

        if (taken)
        {
            _raze = cause;
            for (var direction = Direction.Count - 1; direction >= 0; direction--)
            {
                if (roads.RoadAt(slot, direction) is { } loop && loop.FromSlot == loop.ToSlot)
                {
                    TakeRoadDownAt(NodeAfter(index, direction));
                }
            }

            _raze = null;
        }

        return taken;
    }

    // The road with the step between the two neighbors of the flag node replaced by the two steps through the flag, in the network in place of
    // the old one; null where no road takes that step.
    Road? Bend(int flagNode, int first, int second, int direction)
    {
        foreach (var road in roads.Roads)
        {
            var node = Map.Index(flags[road.FromSlot].X, flags[road.FromSlot].Y);
            for (var step = 0; step < road.Directions.Count; step++)
            {
                var from = node;
                node = NodeAfter(node, road.Directions[step]);
                int[]? through =
                    from == first && node == second
                        ? [(direction + 3) % Direction.Count, (direction + 1) % Direction.Count]
                    : from == second && node == first ? [(direction + 4) % Direction.Count, direction]
                    : null;
                if (through is null)
                {
                    continue;
                }

                var bent = road with
                {
                    Directions =
                    [
                        .. road.Directions.Take(step),
                        .. through.Select(value => new Direction { Value = value }),
                        .. road.Directions.Skip(step + 1),
                    ],
                };
                carriers.ForgetCause(road);
                roads.Remove(road);
                roads.Add(bent);

                return bent;
            }
        }

        return null;
    }

    // The road bit of the node moves to another direction, and a settler on the node that came from the old one now came from the new one
    // (0x465d55, the settler states 2 and 3).
    void Turn(int node, int from, int to)
    {
        Map.At(node).Roads = Map.At(node).Roads.Without(from).With(to);
        if (movement.Occupant(node) is not { } slot)
        {
            return;
        }

        var settler = settlers[slot];
        if (WalkingActivity.HeadingOf(settler.Activity) is not { } heading || heading.Direction != from)
        {
            return;
        }

        var turned = Heading.Facing(new Direction { Value = to });
        turned = heading.IsRetried ? turned.Retried : turned;
        settler.Activity = settler.Activity switch
        {
            Walks walks => walks with { Heading = turned },
            WalksRoad walks => walks with { Heading = turned },
            var other => other,
        };
    }

    void Split(Road road, int index, int slot, (int First, int Second) directions, Cause cause)
    {
        var (first, second) = directions;
        _raze = cause;
        var a = Gather(index, first);
        var b = Gather(index, second);

        // A carrier on its way to the road (marked at the end reached along the second direction) keeps the half
        // at the end flag it targets; the other end loses the mark. **Inferred:** with no such settler the end reached along the
        // second direction loses it.
        if (flags[b.Far].Side(b.FarDirection).CarrierOnTheWay)
        {
            var onItsWay = settlers.FirstOrDefault(settler =>
                HeadsToRoad(settler, a.Far, a.FarDirection) || HeadsToRoad(settler, b.Far, b.FarDirection)
            );
            var loser = onItsWay is not null && HeadsToRoad(onItsWay, b.Far, b.FarDirection) ? a : b;
            flags[loser.Far].Side(loser.FarDirection).ForgetExpectedCarrier();
        }

        // The half on the side of the road's start, and the steps the road took before the node.
        var fromSide = a.Far == road.FromSlot && a.FarDirection == road.FromDirection;
        var (toStart, toEnd) = fromSide ? (a, b) : (b, a);
        var (startDirection, endDirection) = fromSide ? (first, second) : (second, first);
        var steps = toStart.Steps;
        roads.Remove(road);
        var halves = new[]
        {
            new Road
            {
                FromSlot = road.FromSlot,
                FromDirection = road.FromDirection,
                ToSlot = slot,
                ToDirection = startDirection,
                Directions = [.. road.Directions.Take(steps)],
                Water = road.Water,
            },
            new Road
            {
                FromSlot = slot,
                FromDirection = endDirection,
                ToSlot = road.ToSlot,
                ToDirection = road.ToDirection,
                Directions = [.. road.Directions.Skip(steps)],
                Water = road.Water,
            },
        };
        foreach (var half in halves)
        {
            roads.Add(half);
        }

        LinkHalf(slot, first, a);
        LinkHalf(slot, second, b);

        // A half that holds no carrier or boatman and none on its way is asked for at the next flag pass. The request
        // takes the cause of this command.
        carriers.ForgetCause(road);
        // The cause only attributes the request (INV-0007): a request is made with or without it.
        if (cause.IsCommand)
        {
            foreach (var (half, direction) in new[] { (halves[0], startDirection), (halves[1], endDirection) })
            {
                if (flags[slot].Side(direction) is { CarrierOnTheWay: false, Carriers: 0 })
                {
                    carriers.CarryCause(half, cause);
                }
            }
        }

        // The new flag, naming the far flags of the halves; each far flag, naming the new flag; the carriers on a half, naming
        // its two flags.
        TouchFlag(slot, EventType.SplitRoads, $"{history.FlagId(a.Far)} {history.FlagId(b.Far)}");
        foreach (var half in new[] { a, b })
        {
            TouchFlag(half.Far, EventType.SplitRoads, history.FlagId(slot).ToString());
            foreach (var carrierSlot in half.Settlers)
            {
                Touch(carrierSlot, EventType.SplitRoads, $"{history.FlagId(half.Far)} {history.FlagId(slot)}");
            }
        }

        _raze = null;
    }

    // 0x466719: the new flag's end of a half and the far flag's end. The new flag's end is cleared and takes the mark of a
    // carrier on its way from the far flag's end, which keeps only that mark; the half's length class goes into both; the
    // directions of the two ends name each other; the carriers on the half count on it (CountCarriers) up to the capacity of
    // its length class, one less where a carrier is on its way to it.
    void LinkHalf(int flag, int direction, Walked half)
    {
        var (far, farDirection) = (half.Far, half.FarDirection);
        var side = flags[flag].Side(direction);
        var farSide = flags[far].Side(farDirection);
        var onItsWay = farSide.CarrierOnTheWay;
        var length = LengthClass.OfSteps(half.Steps);
        side.SetLength(length, onItsWay);
        farSide.SetLength(length, onItsWay);
        side.Reroute(farDirection);
        farSide.Reroute(direction);
        CountCarriers(
            half.Settlers,
            (flag, direction),
            (far, farDirection),
            movement.Tables.RoadCapacity(length.Value) - (onItsWay ? 1 : 0)
        );
    }
}
