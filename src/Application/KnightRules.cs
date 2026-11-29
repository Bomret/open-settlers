using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The knights' start routine at the door of a military building (<c>0x43d6e9</c>, entries 22 to 26 of the table at <c>0x43ca54</c>,
/// <c>docs/rules/military-buildings.md</c>). A knight that a building asked for has walked to its flag and stepped through its door
/// (<see cref="WalkBehavior.Enter"/>, <see cref="HutWork"/>): it clears its node, goes into the building's list of knights, takes
/// the state of the building's type (<see cref="KnightInside"/>) with the timer 6000, and the building counts it inside instead of
/// on the way. The first knight sets the building occupied and runs the territory update for it. **Not ported:** the message the
/// original posts to the player, the flag's request bytes the first entry sets (<c>0x42</c>, <c>0x44</c>, <c>0x45</c>), the player
/// statistics the entry copies and compares (<c>0x43dc87</c>), and the knight entering the first castle (state <c>0x4b</c>).
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class KnightRules(JobParts parts) : JobRules<Knight>(parts)
{
    // The timer of a knight inside a building (0x43d6e9 stores 6000 in the word at 2 of the item).
    const ushort InsideTimer = 6000;

    /// <summary>
    /// The state of a knight inside a building of the type: 0x46 for the guard hut, 0x47 for the watchtower, 0x48 for the other
    /// military type, by the facts of the type's entry (the room), as <c>0x43d6e9</c> picks by the type byte.
    /// </summary>
    internal static int StateOf(BuildingType type) =>
        type == BuildingType.Watchtower ? 0x47
        : type == BuildingType.LargeCastle ? 0x48
        : 0x46;

    /// <inheritdoc />
    public override void Start(int slot, Settler settler, Building building)
    {
        var movement = Parts.Movement;
        if ((movement.Tables.Catalog.EntryOf(building.Type)?.KnightRoom ?? 0) == 0)
        {
            movement.Become(settler, new SearchesHome());
            settler.Timer = 0;

            return;
        }

        var node = movement.Map.Index(building.X, building.Y);
        movement.Release(node);
        var first = !building.Occupied;
        var previous = building.Knights.Count > 0 ? building.Knights[^1] : 0;
        building.Knights.Add(slot);
        building.KnightsComing = System.Math.Max(0, building.KnightsComing - 1);
        movement.Become(settler, new KnightInside { StateCode = StateOf(building.Type), Previous = previous });
        settler.Timer = InsideTimer;
        var history = Parts.History;
        var buildingSlot = Parts.Buildings.SlotOf(building);
        Parts.Hut.RecordWork(slot, EventType.KnightEntered, history.BuildingId(buildingSlot).ToString());
        history.RecordBuilding(buildingSlot, EventType.KnightEntered, Cause, history.SettlerId(slot).ToString());
        if (first)
        {
            (Parts.Territory ?? throw new System.InvalidOperationException("the knights' rules need the territory")).Update(
                building.X,
                building.Y
            );
            history.RecordBuilding(buildingSlot, EventType.Occupied, Cause, history.SettlerId(slot).ToString());
        }
    }
}
