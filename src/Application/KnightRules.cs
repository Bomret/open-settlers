using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The knights' start routine at the door of a military building (<c>0x43d6e9</c>, entries 22 to 26 of the table at <c>0x43ca54</c>,
/// <c>docs/rules/military-buildings.md</c>). A knight that a building asked for has walked to its flag and stepped through its door
/// (<see cref="WalkBehavior.Enter"/>, <see cref="HutWork"/>): it clears its node, goes into the building's list of knights, takes
/// the post of the building's type (<see cref="KnightInside"/>) with the timer 6000, and the building counts it inside instead of
/// on the way. The first knight sets the building occupied, writes the request words of its flag (<see cref="AskForGold"/>), and runs the
/// territory update for it. A knight that steps into the first castle (a defender that won at its flag) becomes a defender again
/// (<see cref="EnterCastle"/>). **Not ported:** the message the original posts to the player and the player statistics the entry copies and
/// compares (<c>0x43dc87</c>).
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class KnightRules(JobParts parts) : JobRules<Knight>(parts)
{
    // The timer of a knight inside a building (0x43d6e9 stores 6000 in the word at 2 of the item).
    const ushort InsideTimer = 6000;

    /// <summary>
    /// The post of a knight inside a building of the type: the watchtower's and the large castle's own, and the guard hut's for every
    /// other type. It branches on the stable names of the two types (INV-0014), as <c>0x43d6e9</c> branches on the type byte, and reads no
    /// catalog fact. **Stand-in:** the program gives the large castle's state 0x48 to every type but the guard hut (0x2c) and the
    /// watchtower (0x54); the engine gives every such type the guard hut's post, and a military type the catalog adds keeps it until it is named here.
    /// </summary>
    internal static KnightPost StateOf(BuildingType type) =>
        type switch
        {
            _ when type == BuildingType.Watchtower => KnightPost.Watchtower,
            _ when type == BuildingType.LargeCastle => KnightPost.LargeCastle,
            _ => KnightPost.GuardHut,
        };

    // The limits of the draws, the dwords at 0x439569: a knight of the level L at a post draws against the entry
    // LimitStart(post) + L (the stubs of 0x43949a, 0x4394cd, and 0x439500 start at the fifth, third, and second dword).
    static readonly int[] Limits = [4000, 2000, 1000, 500, 250, 125, 62, 31, 0];

    // The first dword of the limits of each post: the guard hut the fifth, the watchtower the third, the large castle the second.
    static int LimitStart(KnightPost post) =>
        post switch
        {
            KnightPost.GuardHut => 4,
            KnightPost.Watchtower => 2,
            _ => 1,
        };

    // The time a knight's timer is set to after a promotion and grows by for each draw that does not promote it.
    const ushort TimerStep = 6000;

    /// <summary>Registers the behaviour of a knight inside a military building, and of the knights' fights (<see cref="FightBehavior"/>).</summary>
    public override void Register(ActivityRegistry registry)
    {
        registry.Register<KnightInside>((slot, settler, _) => Inside(slot, settler));
        new FightBehavior(Parts).Register(registry);
    }

    // The turn of a knight inside (0x439635 and its four siblings by level): its timer runs down by the clock units since its last turn and,
    // where that wraps it, it draws until a draw is below the limit of its level and building, which promotes it (job plus one, timer 6000,
    // the player's counts of knights and strength move, PlayerBlocks.KnightPromoted), adding 6000 to the timer for each draw above it until that wraps. The last
    // level only waits (the routine at 0x4398e9 returns at once).
    void Inside(int slot, Settler settler)
    {
        var inside = (KnightInside)settler.Activity;
        if (settler.Job is not Knight { CanBePromoted: true } knight)
        {
            return;
        }

        var clock = Parts.Movement.Clock;
        var delta = ClockUnits.Since(clock, settler.Stamp);
        settler.Stamp = (ushort)clock;
        var old = settler.Timer;
        settler.Timer = (ushort)(old - delta);
        if (delta > old)
        {
            // The stub of a knight inside the first castle (0x439533) doubles the level's offset: it takes every second dword.
            var limit = Limits[
                inside.Post == KnightPost.CastleDefender ? 2 * knight.Level : LimitStart(inside.Post) + knight.Level
            ];
            while (true)
            {
                if (Parts.Draws.Draw() < limit)
                {
                    Parts.Players?.KnightPromoted(settler.Player, knight.Level);
                    settler.TakeUp(knight.Promoted);
                    settler.Timer = TimerStep;
                    break;
                }

                var timer = settler.Timer;
                settler.Timer = (ushort)(timer + TimerStep);
                if (timer >= 0x10000 - TimerStep)
                {
                    break;
                }
            }
        }

        Parts.History.RecordSettler(slot, EventType.KnightIdled, Cause);
    }

    // The first castle (byte 8 0xff, 0x43d788 to 0x43d7c9): the knight clears its node, goes to the head of the castle's list, takes the
    // defender's state 0x4b with the timer 6000, and the player's count of defenders rises by one. The castle is no first entry.
    void EnterCastle(int slot, Settler settler, Building building)
    {
        var movement = Parts.Movement;
        movement.Release(movement.Map.Index(building.X, building.Y));
        var previous = building.Knights.Count > 0 ? building.Knights[^1] : 0;
        building.Knights.Add(slot);
        movement.Become(settler, new KnightInside { Post = KnightPost.CastleDefender, Previous = previous });
        settler.Timer = InsideTimer;
        if (Parts.Players is { } players)
        {
            players.Defenders[building.Player]++;
        }

        var history = Parts.History;
        var buildingSlot = Parts.Buildings.SlotOf(building);
        Parts.Hut.RecordWork(slot, EventType.KnightEntered, history.BuildingId(buildingSlot).ToString());
        history.RecordBuilding(buildingSlot, EventType.KnightEntered, Cause, history.SettlerId(slot).ToString());
    }

    // The first entry writes the request words of the building's flag (0x43d916 to 0x43d926): the first asks for no class, the second for
    // the class of gold, both with rank 0, which the building's handler raises as it holds less than its room (docs/rules/military-gold.md).
    // A set whose catalog gives gold no request class asks for none.
    void AskForGold(Building building)
    {
        var flag = Parts.Flags[building.Flag];
        flag.ClearAsk(RequestWord.First);
        flag.RankRequest(RequestWord.First, 0);
        flag.ClearAsk(RequestWord.Second);
        flag.RankRequest(RequestWord.Second, 0);
        if (Parts.Movement.Tables.ClassOfGood(Good.Gold) is { } asks)
        {
            flag.AskFor(asks.Word, asks);
        }
    }

    /// <inheritdoc />
    public override void Start(int slot, Settler settler, Building building)
    {
        var movement = Parts.Movement;
        if (building.Type == BuildingType.Castle)
        {
            EnterCastle(slot, settler, building);

            return;
        }

        if ((movement.Tables.Catalog.EntryOf(building.Type)?.KnightRoom ?? 0) == 0)
        {
            movement.Become(settler, new SearchesHome());
            settler.Timer = 0;

            return;
        }

        var node = movement.Map.Index(building.X, building.Y);
        movement.Release(node);
        // The bit stays set while a building's knights are out (the sortie only moves byte 8), so a defender that won is no first entry.
        var first = !building.Occupied;
        building.Occupied = true;
        var previous = building.Knights.Count > 0 ? building.Knights[^1] : 0;
        building.Knights.Add(slot);
        building.KnightsComing = System.Math.Max(0, building.KnightsComing - 1);
        movement.Become(settler, new KnightInside { Post = StateOf(building.Type), Previous = previous });
        settler.Timer = InsideTimer;
        var history = Parts.History;
        var buildingSlot = Parts.Buildings.SlotOf(building);
        Parts.Hut.RecordWork(slot, EventType.KnightEntered, history.BuildingId(buildingSlot).ToString());
        history.RecordBuilding(buildingSlot, EventType.KnightEntered, Cause, history.SettlerId(slot).ToString());
        if (first)
        {
            AskForGold(building);
            (
                Parts.Territory ?? throw new System.InvalidOperationException("the knights' rules need the territory")
            ).Update(building.X, building.Y);
            history.RecordBuilding(buildingSlot, EventType.Occupied, Cause, history.SettlerId(slot).ToString());
        }
    }
}
