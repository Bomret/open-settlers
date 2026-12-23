using System;
using System.Collections.Generic;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Military;

/// <summary>
/// What the attack window offers against an enemy building (<c>0x443cf0</c>, <c>0x444780</c>): the knights the player's buildings can send,
/// in four groups by distance (the rings 0 to 7, 8 to 15, 16 to 23, and 24 to 31 around the target), the total, and the count the window
/// opens with.
/// </summary>
public sealed record AttackOffer
{
    /// <summary>The knights above each building's kept minimum, all four groups together.</summary>
    public required int Total { get; init; }

    /// <summary>The count the window opens with: <see cref="Total"/>, at most the target type's offer.</summary>
    public required int Offered { get; init; }
}

/// <summary>
/// The attack (<c>docs/rules/military-attack.md</c>): the count of knights the window offers against an enemy military building, and the
/// launch that sends the player's pick of them to the building's flag. The count walks the rings of nodes around the target and lists the
/// player's military buildings in the order it finds them (<c>0x444780</c> with <c>0x444954</c>); the launch visits that list and takes
/// knights one at a time (<c>0x44ad82</c>).
/// </summary>
/// <param name="movement">The settlers' movement: the map, the building on a node, and who stands on a node.</param>
/// <param name="settlers">The settlers.</param>
/// <param name="buildings">The building table.</param>
/// <param name="flags">The flag table: a building's flag stands on its node.</param>
/// <param name="catalog">The content catalog: a type's attack and its room table.</param>
/// <param name="players">The players' settings: the kept minimums and the attackers setting.</param>
/// <param name="history">The history.</param>
/// <param name="causes">The causes of the history's events.</param>
public sealed class AttackLaunch(
    SettlerMovement movement,
    SettlerTable settlers,
    BuildingTable buildings,
    FlagTable flags,
    ContentCatalog catalog,
    PlayerBlocks players,
    GameHistory history,
    Causes causes
)
{
    // The enemy distance a target must have: another player's land is in the first group around it (<c>0x443cf0</c>).
    const int TargetDistance = 3;

    // The sides of a ring in the order the count walks them (0x444780), by the repository's direction numbers: 2 south, 3 west,
    // 4 north-west, 5 north, 0 east, 1 south-east.
    static readonly int[] SideDirections = [2, 3, 4, 5, 0, 1];

    /// <summary>
    /// What the window offers the player against the building on the node, or null where the node is no target: a finished, occupied
    /// military building of another player whose type states an attack, at the enemy distance 3 (<c>0x443cf0</c>).
    /// </summary>
    public AttackOffer? OfferAt(int player, int x, int y)
    {
        if (TargetAt(player, x, y) is not { } target)
        {
            return null;
        }

        var total = 0;
        foreach (var source in Sources(player, target.Building, target.Rule))
        {
            total += Math.Max(0, Available(source, player));
        }

        return new AttackOffer { Total = total, Offered = Math.Min(total, target.Rule.Offer) };
    }

    /// <summary>
    /// Sends the player's pick of <paramref name="count"/> knights against the building on the node (<c>0x44ad2b</c> into <c>0x44ad82</c>).
    /// Returns false, with no change, where the node is no target, the count is none, or no knight stands above a kept minimum. A count
    /// above the knights the buildings can send sends all of them.
    /// </summary>
    public bool Launch(int player, int x, int y, int count)
    {
        if (count <= 0 || TargetAt(player, x, y) is not { } target)
        {
            return false;
        }

        var map = movement.Map;
        var strong = players.Military[player].StrongAttackers;
        var first = -1;
        foreach (var source in Sources(player, target.Building, target.Rule))
        {
            if (count == 0)
            {
                break;
            }

            // Another player's settler on the building's flag keeps its knights inside; the player's own does not.
            var flag = flags[source.Flag];
            if (
                movement.Occupant(map.Index(flag.X, flag.Y)) is var standing and not 0
                && settlers[standing].Player != player
            )
            {
                continue;
            }

            var available = Available(source, player);
            while (available > 0 && count > 0)
            {
                var slot = Pick(source, strong);
                source.Knights.Remove(slot);
                var knight = settlers[slot];
                movement.Become(
                    knight,
                    new LeavesToAttack
                    {
                        Then = new KnightWalks
                        {
                            Trip = new Trip
                            {
                                Remaining = new Vector(
                                    Short(target.Building.X - source.X, map.Size.Width),
                                    Short(target.Building.Y - source.Y, map.Size.Height)
                                ),
                                Purpose = new Attacks(),
                            },
                        },
                    }
                );
                target.Building.UnderAttack = true;
                first = first < 0 ? slot : first;
                Record(slot, source, target.Building);
                available--;
                count--;
            }
        }

        if (first < 0)
        {
            return false;
        }

        var targetSlot = buildings.SlotOf(target.Building);
        history.RecordBuilding(
            targetSlot,
            EventType.AttackLaunched,
            causes.Command(history.BuildingId(targetSlot)),
            history.SettlerId(first).ToString()
        );

        return true;
    }

    /// <summary>
    /// The attack of a building the player can attack, or null: a finished, occupied military building of another player whose type states
    /// an attack, at the enemy distance 3 (<c>0x443cf0</c>). The occupied bit is status bit 4, read as <see cref="Building.Occupied"/> or <see cref="Building.AtWork"/> as the computer player's review of attack targets and the storehouse review read it. The launch and the view's cross both judge a target by it, so the cross is drawn
    /// exactly where the click offers knights.
    /// </summary>
    public static AttackRule? RuleOf(Building building, int player, ContentCatalog catalog) =>
        building.Player == player
        || building.Constructing
        || building.Site is not null
        || building.IsDemolishing
        || !(building.Occupied || building.AtWork)
        || building.EnemyDistance != TargetDistance
            ? null
            : catalog.EntryOf(building.Type)?.Attack;

    // The target at the node and its attack, or null where the node is none (0x443cf0 and the check at the start of 0x44ad82).
    (Building Building, AttackRule Rule)? TargetAt(int player, int x, int y) =>
        movement.BuildingAt(movement.Map.Index(x, y)) is { } building && RuleOf(building, player, catalog) is { } rule
            ? (building, rule)
            : null;

    // The player's military buildings in the order the count of the rings finds them: the six sides of ring r hold r + 1 nodes each, from the
    // node r + 1 east of the target, counted before the step.
    List<Building> Sources(int player, Building target, AttackRule rule)
    {
        var map = movement.Map;
        var found = new List<Building>();
        for (var ring = 0; ring < rule.Reach; ring++)
        {
            var (x, y) = (target.X + ring + 1, target.Y);
            foreach (var side in SideDirections)
            {
                var (dx, dy) = Direction.Steps[side];
                for (var step = 0; step <= ring; step++)
                {
                    Visit(player, map.Index(x, y), found);
                    (x, y) = (x + dx, y + dy);
                }
            }
        }

        return found;
    }

    // A node the count looks at (0x444954): the player's own, with a finished military building of the player's on it that is a source and
    // not listed yet.
    void Visit(int player, int index, List<Building> found)
    {
        if (
            movement.Map.At(index).Owner != Owner.Player(player)
            || movement.BuildingAt(index) is not { } building
            || building.Player != player
            || building.Site is not null
            || building.IsDemolishing
            || catalog.EntryOf(building.Type) is not { OccupationRoom.IsDefaultOrEmpty: false }
            || found.Contains(building)
        )
        {
            return;
        }

        found.Add(building);
    }

    // The knights a building can send: those inside above the kept minimum of its line (the room table at the kept step).
    int Available(Building building, int player) =>
        building.Knights.Count
        - catalog.EntryOf(building.Type)!.OccupationRoom[players.Military[player].KeptOf(building.EnemyDistance)];

    // The knight the launch takes (0x44ad82): from the head of the list (the newest) a knight of a strictly lower level than the best so
    // far for the weak attackers, strictly higher for the strong, so a tie goes to the first found.
    int Pick(Building building, bool strong)
    {
        var best = building.Knights[^1];
        for (var at = building.Knights.Count - 1; at >= 0; at--)
        {
            var level = LevelOf(settlers[building.Knights[at]]);
            var bestLevel = LevelOf(settlers[best]);
            if (strong ? level > bestLevel : level < bestLevel)
            {
                best = building.Knights[at];
            }
        }

        return best;
    }

    static int LevelOf(Settler settler) => settler.Job is Knight knight ? knight.Level : 0;

    // A signed distance the short way round a map of the width (a power of two): the wrap of the vector bytes (0x44ad82).
    static int Short(int distance, int size)
    {
        var wrapped = distance & (size - 1);

        return wrapped >= size / 2 ? wrapped - size : wrapped;
    }

    void Record(int slot, Building source, Building target)
    {
        var sourceSlot = buildings.SlotOf(source);
        var targetSlot = buildings.SlotOf(target);
        var cause = causes.Command(history.BuildingId(targetSlot));
        history.RecordSettler(slot, EventType.KnightSentToAttack, cause, history.BuildingId(targetSlot).ToString());
        history.RecordBuilding(sourceSlot, EventType.KnightSentToAttack, cause, history.SettlerId(slot).ToString());
    }
}
