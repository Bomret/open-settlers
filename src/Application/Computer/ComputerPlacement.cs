using System;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The build task's placement (<c>0x46d832</c>, <c>docs/rules/computer-build.md</c>, "The placement"): for the goal the entry chose it takes the best site of
/// the goal's list that still suits, weighs it again against the counters of its surroundings, and places the goal's building, flag, or geologist there
/// through the player's commands (ADR 0024), then joins it to the roads with the road search. The original's calls into the game (<c>0x449a63</c>,
/// <c>0x4422c5</c>, <c>0x42bdab</c>, <c>0x462153</c>, <c>0x4617fd</c>) are commands here, and the road search is <paramref name="roadSearch"/>.
/// </summary>
/// <param name="players">The player blocks: the goal lists and the opponent fields.</param>
/// <param name="map">The map.</param>
/// <param name="buildings">The building table.</param>
/// <param name="tables">The rule tables: the evaluator's and the ring searches' classes and the catalog.</param>
/// <param name="hasCastle">Whether the player's castle bit (byte 2 bit 0 of its block) is set.</param>
/// <param name="ownedNodes">The nodes the player owns (the dword <c>+0x112</c>).</param>
/// <param name="send">Sends a command of the player and tells whether the rules applied it (<see cref="CommandSink.Send"/>).</param>
/// <param name="roadSearch">Runs the road search from a node with the settings and returns its word <c>+0x19e</c>.</param>
/// <param name="numbering">The numbers the ring searches count the building types by; the game's own where null.</param>
public sealed class ComputerPlacement(
    PlayerBlocks players,
    Map map,
    BuildingTable buildings,
    RuleTables tables,
    Func<int, bool> hasCastle,
    Func<int, int> ownedNodes,
    Func<Command, string, bool> send,
    Func<int, int, int, RoadSearchSettings, int> roadSearch,
    OpponentNumbering? numbering = null
)
{
    // The goals whose placement takes a large site (and the goals the first test of 0x46d85c lets through): 10, 12 to 14, and 16 to 25 (the bits of 0x3ff7400).
    const uint LargeGoals = 0x3ff7400;

    // The cause the commands of the task carry in the history.
    const string Cause = "build task";

    // A flag whose score reaches this one takes the road search of the flag mode; a lower one (the flag condition's 0x88b8) the free-site mode (0x46db2a).
    const int FreeSiteScore = 0x9470;

    const int MineMask = 4;
    const int FlagMask = 2;
    const int LargeMask = 0x10;
    const int SmallMask = 0x18;

    // The flag's goal (25), the geologist's list (25), and the castle's goal (24), as 0x46d85c to 0x46d8e2 tell them apart.
    const int FlagGoal = 0x19;
    const int GeologistList = 0x19;
    const int CastleGoal = 0x18;

    readonly RingSearches _searches = new(map, buildings, tables, numbering);

    /// <summary>
    /// The follow-up the original runs after the flag of a building or a geologist's flag (<c>0x4655d4</c>): it tells whether it found a neighbor road to
    /// repair. <b>Stand-in:</b> the routine is not recovered, and the engine's flag and building placement split a road themselves, so the engine finds
    /// none. Called with the player and the flag's node.
    /// </summary>
    public Func<int, int, int, bool> AfterFlagHit { get; init; } = (_, _, _) => false;

    /// <summary>
    /// Whether the road search the placement is given joins a flag in the free-site mode (byte 3 bit 4). <b>Stand-in:</b> the engine's search has no such
    /// mode (<see cref="ComputerRoads"/>), so the game builds the placement with false and a flag that would take that mode is not placed.
    /// </summary>
    public bool FreeSiteRoads { get; init; } = true;

    /// <summary>Places the goal's building, flag, or geologist (the build task's goal 1 to 25: 24 is the geologist, 25 the flag).</summary>
    public void Place(int player, int goal)
    {
        var fields = players.FieldsOf(player)!;
        var lists = players.GoalsOf(player)!;

        // 0x46d832 to 0x46d8e2: the mode (the object code of a building, 0 for the geologist, -1 for the flag), the site classes that fit, and the goal's list.
        var mode = 2;
        var mask = SmallMask;
        var list = goal;
        if ((LargeGoals & (1u << goal)) != 0)
        {
            if (goal < CastleGoal)
            {
                mode = 3;
                mask = LargeMask;
            }
            else if (goal == FlagGoal)
            {
                list = 0;
                mode = -1;
                mask = FlagMask;
            }
            else if (hasCastle(player))
            {
                list = GeologistList;
                mode = 0;
                mask = MineMask;
            }
            else
            {
                mode = 3;
                mask = LargeMask;
            }
        }
        else if (goal is >= 5 and < 9)
        {
            mask = MineMask;
        }

        while (true)
        {
            // 0x46d8fc: the entry with the greatest score, the first of equals.
            var best = 0;
            var pick = -1;
            for (var entry = 0; entry < GoalLists.Entries; entry++)
            {
                if (lists[list, entry].Score > best)
                {
                    best = lists[list, entry].Score;
                    pick = entry;
                }
            }

            if (pick < 0)
            {
                return;
            }

            var (x, y) = (lists[list, pick].X, lists[list, pick].Y);
            lists.Clear(list, pick);
            var site = BuildSite.Evaluate(tables, map, x, y, player, hasCastle(player), buildings, fields);
            if (!site.Node.IsOffRoad() || (mask & site.Site.MaskBit()) == 0)
            {
                continue;
            }

            // 0x46da07: where a military building stands near, the guard hut, the watchtower, and the large castle are out.
            if ((fields.SiteBits & SiteBits.Military) != 0 && list is 11 or 21 or 22)
            {
                continue;
            }

            _searches.Run(fields.Counters, player, x, y, site.Site);
            // The rescore reads the condition of the list's goal; a condition that records nothing leaves the score 0. The original compares it with the
            // entry's score, which was cleared above, so the comparison never turns the site down (0x46da86).
            var rescore = new GoalConditions(fields.Counters, fields).Evaluate(list) ?? 0;
            if (rescore == 0)
            {
                return;
            }

            if (mode < 0)
            {
                PlaceFlag(player, fields, x, y, rescore);
            }
            else if (mode == 0)
            {
                SendGeologist(player, fields, x, y, site.Node);
            }
            else
            {
                PlaceBuilding(player, fields, list, x, y, site.Node);
            }

            return;
        }
    }

    // 0x46daff to 0x46dbf3: the flag; a score below 0x9470 takes the free-site mode.
    void PlaceFlag(int player, OpponentFields fields, int x, int y, int rescore)
    {
        // The engine's road search has no free-site mode, so the flag would stay with no road; it is not placed (stand-in, FreeSiteRoads).
        if (rescore < FreeSiteScore && !FreeSiteRoads)
        {
            return;
        }

        if (!send(Flag(player, x, y), Cause))
        {
            return;
        }

        var road = fields.Road;
        if (rescore < FreeSiteScore)
        {
            AfterFlagHit(player, x, y);
            fields.SiteBits |= SiteBits.FreeSites;
            road.Mode = 0;
        }
        else
        {
            fields.SiteBits &= unchecked((byte)~SiteBits.FreeSites);
            road.Mode = 6;
        }

        road.Threshold = 0;
        road.Limit = 0;
        road.Result = 0xffff;
        road.Refill = 0;
        Search(player, fields, x, y);
    }

    // 0x46dbf8 to 0x46dced: the words of the road search a building or a geologist's flag starts from, by the node state the evaluator gave.
    void StartRoadWords(OpponentFields fields, int x, int y, NodeStanding state)
    {
        var road = fields.Road;
        road.Threshold = 0;
        road.Limit = 0;
        road.Result = 0xffff;
        road.Refill = 12;
        if (state == NodeStanding.Free)
        {
            return;
        }

        // 0x46dc3e: state 5 (a flag stands south-east) takes the next words only where that flag's node holds a road.
        if (
            state == NodeStanding.FlagSouthEast
            && map.At(Wrap(x + 1, map.Size.Width), Wrap(y + 1, map.Size.Height)).Roads.IsEmpty
        )
        {
            return;
        }

        road.Result = 0;
        road.Threshold = 30;
        road.Limit = 12;
    }

    // 0x46debc to 0x46dff8: the building; its flag stands south-east of it.
    void PlaceBuilding(int player, OpponentFields fields, int goal, int x, int y, NodeStanding state)
    {
        if (BuildingTypeOf(goal) is not { } type)
        {
            return;
        }

        StartRoadWords(fields, x, y, state);
        // 0x46debc: the threshold rises by 0x3000 less twice the nodes the player owns (at most 0xfff), saturating.
        var owned = Math.Min(ownedNodes(player), 0xfff);
        fields.BuildThreshold = (ushort)Math.Min(fields.BuildThreshold + 0x3000 - (2 * owned), ushort.MaxValue);
        var placed = send(
            new Command
            {
                Tick = 0,
                Player = player,
                Kind = CommandKind.PlaceBuilding,
                X = x,
                Y = y,
                Building = type,
            },
            Cause
        );
        if (!placed)
        {
            // Where the game refuses the site the building is not there, so no road is searched from its flag's node. The raise above
            // stays: the original keeps it.
            return;
        }

        var (flagX, flagY) = (Wrap(x + 1, map.Size.Width), Wrap(y + 1, map.Size.Height));
        if (AfterFlagHit(player, flagX, flagY))
        {
            fields.Road.Threshold = 0x46;
            fields.Road.Limit = 12;
            fields.Road.Result = 0;
        }

        fields.Road.Mode = 0;
        fields.SiteBits &= unchecked((byte)~SiteBits.FreeSites);
        if (Search(player, fields, flagX, flagY) >= 0x8000)
        {
            // 0x46dfb8: no road, so the building goes back down.
            send(
                new Command
                {
                    Tick = 0,
                    Player = player,
                    Kind = CommandKind.RemoveBuilding,
                    X = x,
                    Y = y,
                },
                Cause
            );
        }
    }

    // 0x46dd04 to 0x46de28: the geologist is sent to the flag south-east of the site; a flag that is not there yet is placed and joined first.
    void SendGeologist(int player, OpponentFields fields, int x, int y, NodeStanding state)
    {
        var (flagX, flagY) = (Wrap(x + 1, map.Size.Width), Wrap(y + 1, map.Size.Height));
        StartRoadWords(fields, x, y, state);
        if (state.NeedsFlagSouthEast())
        {
            if (!send(Flag(player, flagX, flagY), Cause))
            {
                return;
            }

            var road = fields.Road;
            if (AfterFlagHit(player, flagX, flagY))
            {
                road.Threshold = 0x32;
                road.Limit = 8;
                road.Result = 0;
            }

            road.Mode = 0;
            if (road.Limit != 0)
            {
                road.Limit = 8;
            }
            else
            {
                road.Refill = 8;
            }

            fields.SiteBits &= unchecked((byte)~SiteBits.FreeSites);
            if (Search(player, fields, flagX, flagY) >= 0x8000)
            {
                send(
                    new Command
                    {
                        Tick = 0,
                        Player = player,
                        Kind = CommandKind.RemoveFlag,
                        X = flagX,
                        Y = flagY,
                    },
                    Cause
                );

                return;
            }
        }

        send(
            new Command
            {
                Tick = 0,
                Player = player,
                Kind = CommandKind.SendGeologist,
                X = flagX,
                Y = flagY,
            },
            Cause
        );
    }

    // The road search with the words of the player: bit 4 of byte 3 is the free-site mode. Returns the word +0x19e.
    int Search(int player, OpponentFields fields, int x, int y)
    {
        fields.Road.FreeSites = (fields.SiteBits & SiteBits.FreeSites) != 0;
        fields.Road.Result = roadSearch(player, x, y, fields.Road);

        return fields.Road.Result;
    }

    static Command Flag(int player, int x, int y) =>
        new()
        {
            Tick = 0,
            Player = player,
            Kind = CommandKind.PlaceFlag,
            X = x,
            Y = y,
        };

    // The content set's building type the goal builds, or null: a goal whose type the set lacks builds nothing.
    BuildingType? BuildingTypeOf(int goal) =>
        BuildGoals.TypeOf(goal) is { } type && tables.Catalog.EntryOf(type) is not null ? type : null;

    static int Wrap(int value, int size) => value & (size - 1);
}
