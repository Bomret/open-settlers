using System;
using System.Collections.Generic;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Transport;

// The goods part of the flag table's pass (0x46414d, docs/rules/goods.md). A good that lies on a flag gets a storage's flag
// as its destination and then the direction of the first road toward it. The carrier who waits next to the flag on that
// road is told to fetch it (state 0x42, 0x42ff81, the carrier behaviour's).

/// <summary>
/// What the turn of a flag's goods hands the road loop (0x46414d): the roads that three or more goods head along (the set the
/// thermometer at 0x46427c writes to +0x219), and whether seven or more places held a good on a turn that routed them (the
/// count at +0x24e, which a turn that routes nothing leaves 0).
/// </summary>
public readonly record struct GoodsLoad
{
    /// <summary>The directions three or more of the flag's goods head.</summary>
    public required RoadSet Busy { get; init; }

    /// <summary>Whether seven or more places held a good on a turn that routed them.</summary>
    public required bool Crowded { get; init; }
}

/// <summary>
/// The goods on the flags: the put of a good on a place, the turn of a flag's goods that gives each good a destination and the
/// direction of the road toward it, the transport priority that decides which good a road takes first, and the exchange of
/// goods between a carrier and the flag it stands on.
/// </summary>
/// <param name="movement">The settlers' ground: the change of a carrier's activity and the rule tables (the transport priorities).</param>
/// <param name="flags">The flag table: the places of each flag and the sides of its roads. The search for a storage reads the storage mark (<see cref="Flag.IsStorage"/>) of the flags.</param>
/// <param name="roads">The roads between the flags.</param>
/// <param name="history">The history the behaviour records its changes in (no rule reads it).</param>
/// <param name="buildings">The building table: the building a request's flag belongs to counts the goods on their way to it.</param>
public sealed class GoodsTransport(
    SettlerMovement movement,
    FlagTable flags,
    RoadNetwork roads,
    GameHistory history,
    BuildingTable? buildings = null
) : ITransportPriorities
{
    /// <summary>
    /// A good put on a place of a flag (0x436b46): the place's destination is cleared (or set to a given one, for a test that
    /// lays a good with a destination, and a way, for a test that lays a good with a direction) and the flag's turn is due.
    /// <c>GameSetup.LayGood</c> in <c>src/Adapters.Testing/GameSetup.cs</c> repeats these writes for the adapters' tests; a
    /// change to one changes the other.
    /// </summary>
    public void LayGood(int flag, int place, Good good, int? destination = null, int? way = null)
    {
        var laid = flags[flag].Places[place];
        laid.Lay(good, destination, way);
        flags[flag].MarkGoodsTurnDue();
    }

    /// <summary>
    /// Puts a good on a place of the flag on the node as the settler's put does (0x436b46, <see cref="LayGood(int, int, Good, int?, int?)"/>). The
    /// original's put takes the first empty place and checks nothing: this refuses a node that holds no flag and a place
    /// that holds a good. The place is 0 to 7, as the layout's read checks. It returns why it refused, or null.
    /// </summary>
    public string? PlaceGood(int x, int y, int place, Good good)
    {
        var flag = flags.SlotAt(x, y);
        if (flag < 0)
        {
            return "no flag stands on the node";
        }

        if (!flags[flag].Places[place].IsEmpty)
        {
            return "the place holds a good already";
        }

        LayGood(flag, place, good);
        history.RecordFlag(flag, EventType.LayoutGood, Cause.Layout);

        return null;
    }

    /// <summary>The good on a place waits for the road that leaves the flag in a direction.</summary>
    public void WaitForRoad(int flag, int way, int place) => flags[flag].Side(way).Wait(place);

    /// <summary>
    /// The transport priority of a good (a byte of the table in the player's block, +good - 0x55 from the pointer +0x64 + 4 *
    /// player, read at 0x43b054): the rank the player's setup at a new game writes for each of the original's goods
    /// (0x42055e calls 0x445570), read from the program into the good's catalog entry. No good has none, and a good the catalog
    /// lacks is an error.
    /// </summary>
    public int TransportPriority(Good good) => movement.Tables.TransportPriority(good);

    /// <summary>
    /// The turn of a flag's goods (0x46414d, from the thermometer at 0x46427c to the places' loop ending at 0x4650b9). The
    /// goods that head each direction are counted at every turn; the rest runs when the flag's bit is set: the bit goes out,
    /// the places that hold a good are counted, and each place from the last to the first that holds a good without a
    /// direction gets a destination, or, with one, a direction. The turn hands the road loop what it counted.
    /// </summary>
    public GoodsLoad Turn(int flag)
    {
        var load = Load(flag);
        if (!flags[flag].NeedsGoodsTurn)
        {
            return new GoodsLoad { Busy = load[2], Crowded = false };
        }

        flags[flag].ClearGoodsTurn();
        var places = flags[flag].Places;
        var held = 0;

        // roadStart, the value the road choice of a good that reaches no storage starts from (0x464539, the register [EDI+8]): the
        // count of the load (0x46427c) leaves the direction of the good on place 0, or 0xffff (low bits 7) where it has none, and
        // the routing of each place changes it as Destine and Direct return.
        var roadStart = places[0].Way is { } first ? (int)first : 7;
        for (var place = 7; place >= 0; place--)
        {
            if (places[place].IsEmpty)
            {
                continue;
            }

            held++;
            if (places[place].Way is not null)
            {
                continue;
            }

            roadStart = places[place].Destination is null
                ? Destine(flag, place, roadStart)
                : Direct(flag, place, load, roadStart);
        }

        return new GoodsLoad { Busy = load[2], Crowded = held >= 7 };
    }

    // The goods that head each direction, as the four sets the original builds (0x46427c): set k holds the directions that more
    // than k goods have been given. Index k of the result is that set.
    RoadSet[] Load(int flag)
    {
        var count = new int[Direction.Count];
        foreach (var place in flags[flag].Places)
        {
            if (place.Way is { } way)
            {
                count[way]++;
            }
        }

        var sets = new RoadSet[4];
        for (var direction = 0; direction < Direction.Count; direction++)
        {
            for (var k = 0; k < sets.Length && k < count[direction]; k++)
            {
                sets[k] = sets[k].With(direction);
            }
        }

        return sets;
    }

    // The destination of a good with none (0x464364 to 0x46444c, 0x45d3ea). The table at 0x464117 gives a good a class and the
    // request word it is looked for in, or sends it to storage at once. A good with a class looks first for the flag whose request
    // asks for it (the request search). Where none does, the storage search follows: over the roads that hold a carrier, to a
    // storage's flag, or none. It returns the roadStart the next road choice starts from. That is the found request's flag word (0x4649e0),
    // or 0 after the request search found none or after a road choice. Where a good of no class finds a storage or no road, it is the one it was
    // given (the storage search keeps it).
    int Destine(int flag, int place, int roadStart)
    {
        var good = flags[flag].Places[place].Good;
        var goodClass = movement.Tables.ClassOfGood(good);
        if (
            goodClass is { } asked
            && FlagRequestSearch.Find(flags, roads, flag, asked, floor: 0) is >= 0 and var asking
        )
        {
            Serve(asking, asked.Word, good);
            flags[flag].Places[place].SendTo(asking);
            flags[flag].MarkGoodsTurnDue();

            // The original numbers its flags from 1: the word it writes is the slot plus one.
            return asking + 1;
        }

        // The request search leaves the register's low bits at 0: the last thing it writes there is a flag's status shifted up by 7.
        roadStart = goodClass is null ? roadStart : 0;
        var found = FlagStorageSearch(flag);
        if (found >= 0)
        {
            flags[flag].MarkGoodsTurnDue();
            flags[flag].Places[place].SendTo(found);

            return roadStart;
        }

        // No storage is reached over the roads that hold a carrier. With no such road the good waits and the flag is asked again
        // at its next turn. With one, the good takes a direction at once (0x464539) and keeps no destination; where the road has
        // no good waiting, the good waits for it.
        var roadsWithCarrier = CarrierRoads(flag);
        if (roadsWithCarrier.IsEmpty)
        {
            flags[flag].MarkGoodsTurnDue();

            return roadStart;
        }

        var way = CarrierRoadFrom(roadsWithCarrier, roadStart);
        if (flags[flag].Side(way).WaitingPlace is null)
        {
            WaitForRoad(flag, way, place);
        }

        flags[flag].Places[place].Direct(way);

        // The good's byte takes the direction plus one in its top three bits, built in the register: its low bits are 0.
        return 0;
    }

    // 0x464561 to 0x46459a: the road a good that reaches no storage takes. The low three bits of roadStart (the register
    // [EDI+8]) are the first direction tried, 6 read as 0 and 7 as 3; the count runs down from there, from 0 round to 5, to the
    // first road that holds a carrier.
    static int CarrierRoadFrom(RoadSet roadsWithCarrier, int roadStart)
    {
        var way = (roadStart & 7) switch
        {
            6 => 0,
            7 => 3,
            var d => d,
        };

        while (!roadsWithCarrier.Has(way))
        {
            way = way == 0 ? 5 : way - 1;
        }

        return way;
    }

    // 0x464999 to 0x4649e0: the flag that was found is served: its rank, shifted right by one where bit 0 is set, else 0, and the
    // building of the flag counts one more good on the way, in the fill byte of the good's kind (RuleTables.FillCounterOf), the byte
    // the good is counted back from where it is lost (ReleaseRequest, Removal) and the byte its delivery counts in (the carrier's handover).
    void Serve(int asking, RequestWord word, Good good)
    {
        flags[asking].ServeRequest(word);
        var counter = movement.Tables.FillCounterOf(good);
        if (counter != FillCounter.None && buildings?.OfFlag(asking) is { } building)
        {
            building.SetFill(counter, building.FillOf(counter) + 1);
        }
    }

    /// <summary>
    /// A good that was on its way to a request and loses its destination (0x462ca4, <c>docs/rules/construction-materials.md</c>): the
    /// building at the destination flag counts one good less on the way, in the fill byte the good's kind names, unless it is a
    /// storage's building. A good of no kind, or with no destination, changes nothing.
    /// </summary>
    public void ReleaseRequest(Good good, int? destination)
    {
        if (destination is { } flag)
        {
            buildings?.CountOneLess(flag, movement.Tables.FillCounterOf(good), movement.Tables);
        }
    }

    // 0x45d3ea: the search from a flag over the roads that hold a carrier (from north to east) for the flag of a storage, level by
    // level. It answers the first flag whose byte +0x44 has bit 7 set (Flag.AcceptsGoods). The castle's placement and a storehouse's keeper set it,
    // and a storage's goods switch clears it for a refusing or emptying storage.
    // It answers none at once where the flag it starts at is itself marked, so a good that lies on a storage's own flag takes the
    // direction of a road at once (Destine) and looks again at the next flag. The search tests no owner. A road joins the flags of one player
    // only, so the storage it reaches belongs to the player of the start flag.
    internal int FlagStorageSearch(int start)
    {
        if (flags[start].AcceptsGoods)
        {
            return -1;
        }

        var marked = new bool[flags.Count];
        marked[start] = true;
        var queue = new Queue<int>([start]);
        while (queue.Count > 0)
        {
            var flag = queue.Dequeue();
            for (var direction = 5; direction >= 0; direction--)
            {
                if (
                    !flags[flag].Side(direction).HoldsCarrier
                    || roads.FlagNeighbour(flag, direction) is not (>= 0 and var next)
                    || marked[next]
                )
                {
                    continue;
                }

                if (flags[next].AcceptsGoods)
                {
                    return next;
                }

                marked[next] = true;
                queue.Enqueue(next);
            }
        }

        return -1;
    }

    // The directions of a flag's roads that hold a carrier.
    RoadSet CarrierRoads(int flag)
    {
        var held = RoadSet.Empty;
        for (var direction = 0; direction < Direction.Count; direction++)
        {
            held = flags[flag].Side(direction).HoldsCarrier ? held.With(direction) : held;
        }

        return held;
    }

    // A good with a destination gets the direction of the first road toward it (0x464aa8, 0x464c36 to 0x4650b9). The search
    // runs from the flag's roads that hold a carrier, the ones with the fewest goods heading that way first (0x464bb2 seeds
    // one load after the other), and spreads each seed's direction over the roads that hold a carrier, level by level; the
    // direction that reaches the destination first is the good's. It returns the roadStart the next road choice starts from: the
    // one it was given where no road was seeded, the good's push-out residue where a good waits for the road it takes (0x46505a
    // writes the good's code there), else 0 (the level search writes a flag's status shifted up by 7 last).
    int Direct(int flag, int place, RoadSet[] load, int roadStart)
    {
        var good = flags[flag].Places[place];
        var destination = good.Destination!.Value;
        // The original marks its flags in a table of all slots, so a destination no flag was ever put on (the hand-out's direct path names one,
        // docs/rules/storehouse.md, "The keeper") is one the search does not reach.
        var slots = Math.Max(flags.Count, destination + 1);
        var marked = new bool[slots];
        var label = new int[slots];
        marked[flag] = true;
        label[flag] = 6;
        var queue = new List<int>();
        var carried = CarrierRoads(flag);
        void Seed(RoadSet seeds)
        {
            for (var direction = 5; direction >= 0; direction--)
            {
                if (!seeds.Has(direction))
                {
                    continue;
                }

                carried = carried.Without(direction);
                if (roads.FlagNeighbour(flag, direction) is >= 0 and var next && !marked[next])
                {
                    marked[next] = true;
                    label[next] = direction;
                    queue.Add(next);
                }
            }
        }

        // Each set of the load holds the next one (more than k goods heading a way include more than k + 1), so the
        // directions that gain one good from set k - 1 to set k are the ones in set k - 1 and not in set k.
        Seed(carried.Except(load[0]));
        for (var k = 1; k < 4 && !carried.IsEmpty; k++)
        {
            Seed(load[k - 1].Except(load[k]));
        }

        if (!carried.IsEmpty)
        {
            Seed(load[3]);
        }

        if (queue.Count == 0)
        {
            flags[flag].MarkGoodsTurnDue();

            return roadStart;
        }

        var level = queue;
        while (true)
        {
            var next = new List<int>();
            foreach (var current in level)
            {
                for (var direction = 5; direction >= 0; direction--)
                {
                    if (
                        flags[current].Side(direction).HoldsCarrier
                        && roads.FlagNeighbour(current, direction) is >= 0 and var other
                        && !marked[other]
                    )
                    {
                        marked[other] = true;
                        label[other] = label[current];
                        next.Add(other);
                    }
                }
            }

            level = next;
            if (marked[destination] || level.Count == 0)
            {
                break;
            }
        }

        if (!marked[destination] || label[destination] == 6)
        {
            // The destination cannot be reached: the good gives it up (0x462ca4 releases a request, and a storage counts none).
            ReleaseRequest(good.Good, good.Destination);
            good.SendTo(null);
            flags[flag].MarkGoodsTurnDue();

            return 0;
        }

        // Where no good waits for the road the good takes the road. Where one waits, the good takes its place only with a
        // higher transport priority (0x46501a): the road is waited for by the new place, and the good that loses the place
        // keeps its direction and waits until the exchange lines it up again.
        var way = label[destination];
        var side = flags[flag].Side(way);
        roadStart = 0;
        if (side.WaitingPlace is not { } waiting)
        {
            WaitForRoad(flag, way, place);
        }
        else
        {
            roadStart = movement.Tables.PushOutResidue(good.Good);
            if (TransportPriority(flags[flag].Places[waiting].Good) < TransportPriority(good.Good))
            {
                side.Wait(place);
            }
        }

        good.Direct(way);

        return roadStart;
    }

    /// <summary>
    /// A carrier on a flag (state 3, 0x43af07 to 0x43b410): with the heading it came in, the road it works, it swaps goods with
    /// the flag. Where a good waits for that road the carrier takes it, and leaves the good it carries in the same place,
    /// destination and all; where none waits and the carrier carries one, the good goes on the first empty place. A flag where
    /// something was laid has its goods turn again. The road's waiting place is then made again: the good of the greatest
    /// transport priority that was given the road's direction waits for it next.
    /// </summary>
    public void Exchange(int slot, Settler settler, WalksRoad walks, int flag)
    {
        var way = walks.Heading.Direction;
        var places = flags[flag].Places;
        var side = flags[flag].Side(way);
        var left = walks.Load?.Good ?? Good.None;
        var took = Good.None;
        var changed = false;
        if (side.WaitingPlace is { } waiting)
        {
            var place = places[waiting];
            changed = true;
            if (walks.Load is { } carried)
            {
                flags[flag].MarkGoodsTurnDue();
                var good = place.Good;
                var destination = place.Destination;
                place.Replace(carried.Good, carried.Destination);
                walks = walks with
                {
                    Load = new Load { Good = good, Destination = destination },
                    Waits = 0,
                    Marked = false,
                };
            }
            else
            {
                walks = walks with
                {
                    Load = new Load { Good = place.Good, Destination = place.Destination },
                    Waits = 0,
                    Marked = false,
                };
                place.Clear();
            }

            took = walks.Load?.Good ?? Good.None;
            side.Wait(null);
            var best = 0;
            var found = -1;
            for (var i = 0; i < places.Count; i++)
            {
                if (!places[i].IsEmpty && places[i].Way == way && TransportPriority(places[i].Good) > best)
                {
                    best = TransportPriority(places[i].Good);
                    found = i;
                }
            }

            if (found >= 0)
            {
                WaitForRoad(flag, way, found);
            }
        }
        else if (walks.Load is { } carried)
        {
            var empty = flags[flag].FirstEmptyPlace();
            if (empty >= 0)
            {
                flags[flag].MarkGoodsTurnDue();
                places[empty].Replace(carried.Good, carried.Destination);
                walks = walks with { Load = null };
                changed = true;
            }
        }

        // A carrier with no good keeps the destination of the last one in its item: the residue holds it.
        movement.Become(settler, walks);
        if (changed)
        {
            var detail = $"took {history.GoodText(took)} left {history.GoodText(left)}";
            history.RecordSettler(slot, EventType.Exchange, Cause.Goods, $"{history.FlagId(flag)} {detail}");
            history.RecordFlag(flag, EventType.Exchange, Cause.Goods, $"{history.SettlerId(slot)} {detail}");
        }
    }
}
