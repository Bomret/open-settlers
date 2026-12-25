using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Military;

/// <summary>
/// The knights a layout stands inside a finished military building, as the mission start leaves an occupied one (<c>0x41f2d2</c>,
/// <c>docs/rules/territory.md</c>): each knight stands in the building in the state of its type, the building holds them in a list and is
/// occupied, and the territory is updated for the building. The knights are the castle's own (INV-0005): they leave the castle's waiting
/// settlers.
/// </summary>
/// <param name="movement">The settlers' ground, which finds the building on a node.</param>
/// <param name="settlers">The settler table.</param>
/// <param name="buildings">The building table.</param>
/// <param name="roster">The castle's settlers, whose waiting knights go in.</param>
/// <param name="territory">The territory, updated for the building.</param>
/// <param name="history">The history.</param>
/// <param name="catalog">The content catalog, which gives a type its room for knights.</param>
/// <param name="players">The players' counts of knights, which a second party's new knights raise.</param>
public sealed class Garrison(
    SettlerMovement movement,
    SettlerTable settlers,
    BuildingTable buildings,
    CastleRoster roster,
    Territory territory,
    GameHistory history,
    ContentCatalog catalog,
    PlayerBlocks players
)
{
    // The timer of a settler the mission start creates inside a building (0x41f2d2 stores 6000 in the word at 2 of the item).
    const ushort EntryTimer = 6000;

    /// <summary>
    /// Takes the castle's waiting knights of the given jobs, one for each entry, inside the finished military building on the node, and
    /// updates the territory for it. Returns why it refused, with no change, or null: no finished building on the node, a type that holds
    /// no knights, more knights than the building has room for, or fewer knights of a job waiting in the castle than asked.
    /// </summary>
    public string? StandKnights(int x, int y, IReadOnlyList<Job>? knights)
    {
        var node = movement.Map.Index(x, y);
        if (movement.BuildingAt(node) is not { IsDemolishing: false, Site: null } building)
        {
            return "no finished building stands on the node";
        }

        var name = building.Type.Name;
        var room = catalog.EntryOf(building.Type)?.KnightRoom ?? 0;
        if (room == 0)
        {
            return $"the {name} has room for no knights: only a military building takes knights";
        }

        // A second party has no castle to take knights from: the setup's mark decides (the mission start, 0x41eeeb).
        if (players.IsSecondParty(building.Player))
        {
            return StandNewKnights(
                building,
                knights ?? [.. Enumerable.Repeat<Job>(new Knight(0), room - building.Knights.Count)]
            );
        }

        if (knights is null)
        {
            return "a building of player 0 takes the castle's knights: name them";
        }

        if (building.Knights.Count + knights.Count > room)
        {
            return $"{building.Knights.Count + knights.Count} knights are more than the {room} that the {name} has room for";
        }

        var taken = new List<int>();
        foreach (var job in knights)
        {
            var slot = Enumerable
                .Range(1, settlers.Count - 1)
                .FirstOrDefault(
                    s =>
                        settlers[s].Player == building.Player
                        && settlers[s].Job == job
                        && settlers[s].Activity is WaitsInCastle
                        && !taken.Contains(s),
                    -1
                );
            if (slot < 0)
            {
                var asked = knights.Count(other => other == job);
                var held = Enumerable
                    .Range(1, settlers.Count - 1)
                    .Count(s =>
                        settlers[s].Player == building.Player
                        && settlers[s].Job == job
                        && settlers[s].Activity is WaitsInCastle
                    );

                return $"{asked} {job.Name} are more than the {held} that the castle holds";
            }

            taken.Add(slot);
        }

        var buildingSlot = buildings.SlotOf(building);
        foreach (var slot in taken)
        {
            var settler = settlers[slot];
            roster.Take(building.Player, settler.Job, slot);
            movement.Become(
                settler,
                new KnightInside
                {
                    // The mission start picks the knight's state by the type as the entry at the door does (0x41f2d2).
                    Post = KnightRules.StateOf(building.Type),
                    Previous = building.Knights.Count > 0 ? building.Knights[^1] : null,
                }
            );
            (settler.X, settler.Y) = (building.X, building.Y);
            settler.Timer = EntryTimer;
            building.Knights.Add(slot);
            building.Occupied = true;
            history.RecordSettler(
                slot,
                EventType.LayoutInHut,
                Cause.Layout,
                history.BuildingId(buildingSlot).ToString()
            );
            history.RecordBuilding(
                buildingSlot,
                EventType.LayoutInHut,
                Cause.Layout,
                history.SettlerId(slot).ToString()
            );
        }

        territory.Update(building.X, building.Y);

        return null;
    }

    // A second party's building (INV-0005, as amended): the knights are created inside it as 0x41f2d2 creates them, one settler of the
    // building's player for each, in the state of the building's type with the timer 6000, the stamp 0 the routine leaves, on the
    // building's node, each pointing to the one that went in before it. The routine raises the player's knight strength (+0x11a) and
    // its count of level 0 (-0xe) for each, and runs the territory update for the building last.
    string? StandNewKnights(Building building, IReadOnlyList<Job> knights)
    {
        var name = building.Type.Name;
        var room = catalog.EntryOf(building.Type)!.KnightRoom;
        if (building.Knights.Count + knights.Count > room)
        {
            return $"{building.Knights.Count + knights.Count} knights are more than the {room} that the {name} has room for";
        }

        if (settlers.Count + knights.Count > settlers.Capacity - 1)
        {
            return $"{knights.Count} knights are more than the settler table has room for";
        }

        var buildingSlot = buildings.SlotOf(building);
        foreach (var job in knights)
        {
            var settler = new Settler(
                job,
                building.Player,
                building.X,
                building.Y,
                0,
                new KnightInside
                {
                    Post = KnightRules.StateOf(building.Type),
                    Previous = building.Knights.Count > 0 ? building.Knights[^1] : null,
                }
            )
            {
                Timer = EntryTimer,
            };
            var slot = settlers.Add(settler);
            history.FillSettler(slot);
            building.Knights.Add(slot);
            building.Occupied = true;
            players.KnightMade(building.Player, job is Knight made ? made.Level : 0);
            history.RecordSettler(
                slot,
                EventType.LayoutInHut,
                Cause.Layout,
                history.BuildingId(buildingSlot).ToString()
            );
            history.RecordBuilding(
                buildingSlot,
                EventType.LayoutInHut,
                Cause.Layout,
                history.SettlerId(slot).ToString()
            );
        }

        territory.Update(building.X, building.Y);

        return null;
    }
}
