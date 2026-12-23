using System;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Transport;

/// <summary>
/// The computer player's roads-and-flags task (<c>0x469db4</c>, slots 7 and 15 of the rotation, <c>docs/rules/computer-flag-roads.md</c>). It
/// takes up to eight entries of the list of captured flags; for each it looks for a flag of the player within 16 rings of the entry, and
/// runs the road search from the entry where one stands within 8 rings, or puts a flag between the entry and the far one, searches from the
/// entry, and connects the new flag. Where no entry got that far it sweeps a share of the map for the player's flags and connects each.
/// Every change goes through the command sink (ADR 0024).
/// </summary>
/// <param name="players">The player blocks: the list of captured flags and the sweep's cursor.</param>
/// <param name="map">The map.</param>
/// <param name="isStorageFlag">Tells whether the flag of a slot is a storage's (every storage of every player: the flag search ends at the first it sees).</param>
/// <param name="tables">The rule tables: the object classes.</param>
/// <param name="roads">The road search.</param>
/// <param name="sink">The game's command sink.</param>
/// <param name="survey">The survey entry, which the task runs in place of the sweep where too few settlers wait (<c>0x474da3</c>).</param>
public sealed class FlagRoads(
    PlayerBlocks players,
    Map map,
    Func<int, bool> isStorageFlag,
    RuleTables tables,
    Func<ComputerRoads> roads,
    Func<CommandSink> sink,
    Action<int> survey
)
{
    /// <summary>The cause the task's commands carry.</summary>
    public const string Name = "task-469db4";

    // The budget of the sweep and what a failed entry takes off it (0x469db4, 0x46a376).
    const int Budget = 1000;
    const int Failure = 50;
    const int SearchCost = 600;
    const int NoRoad = 0xffff;
    const int NearRings = 8;
    const int Rings = 16;
    const int Candidates = 37;

    // The job numbers whose waiting settlers the task counts before its sweep (the census words +0x366 and +0x390).
    const int FirstJob = 0;
    const int SecondJob = 21;
    const int WaitingNeeded = 2;

    /// <summary>The task as a rotation entry.</summary>
    public OpponentTask Task => new(Name, Run);

    /// <summary>Runs the task for the computer player.</summary>
    public void Run(int player)
    {
        var fields = players.FieldsOf(player)!;
        var budget = Budget;
        var connected = false;
        for (var i = 0; i < CapturedFlags.Capacity && fields.Captured[i] is { } entry; i++)
        {
            if (Entry(player, entry.X, entry.Y))
            {
                connected = true;
            }
            else
            {
                budget -= Failure;
            }

            fields.Captured.Clear(i);
        }

        if (connected)
        {
            return;
        }

        if ((ushort)(fields.Waiting[FirstJob] + fields.Waiting[SecondJob]) < WaitingNeeded)
        {
            survey(player);

            return;
        }

        Sweep(player, fields, budget);
    }

    // One entry (0x469dd2 to 0x46a43d): true where a road search ran for it.
    bool Entry(int player, int x, int y)
    {
        if (NearestFlag(player, x, y) is not { } found)
        {
            return false;
        }

        if (found.Ring < NearRings)
        {
            Search(player, x, y);

            return true;
        }

        // The flag lies far off: a flag goes near the middle between the entry and it.
        var (width, height) = (map.Size.Width, map.Size.Height);
        var middleX = (x + (Wrap(found.X - x, width) >> 1)) & (width - 1);
        var middleY = (y + (Wrap(found.Y - y, height) >> 1)) & (height - 1);
        var roadsAt = roads();
        for (var i = 0; i < Candidates; i++)
        {
            var (dx, dy) = Spiral.Offsets[i];
            var (cx, cy) = ((middleX + dx) & (width - 1), (middleY + dy) & (height - 1));
            var (state, site, bit1) = roadsAt.Judge(player, cx, cy);
            if (state == NodeStanding.NotJudged || site == SiteClass.None || bit1)
            {
                continue;
            }

            if (!Send(player, CommandKind.PlaceFlag, cx, cy))
            {
                continue;
            }

            Search(player, x, y);
            Connect(player, cx, cy);

            return true;
        }

        return false;
    }

    // The signed distance on the wrapped axis, as the original takes it: the difference below half the size stays, a larger one drops the size.
    static int Wrap(int difference, int size)
    {
        var masked = difference & (size - 1);

        return masked >= size / 2 ? masked - size : masked;
    }

    // The nearest flag of the player in the rings around the node, walked ring by ring from the south-east corner (0x469e42).
    (int X, int Y, int Ring)? NearestFlag(int player, int x, int y)
    {
        var owner = Owner.Player(player);
        int[] sides = [5, 4, 3, 2, 1, 0];
        var (cx, cy) = (x, y);
        for (var ring = 0; ring < Rings; ring++)
        {
            cx += Direction.Steps[1].Dx;
            cy += Direction.Steps[1].Dy;
            foreach (var side in sides)
            {
                for (var step = 0; step <= ring; step++)
                {
                    cx += Direction.Steps[side].Dx;
                    cy += Direction.Steps[side].Dy;
                    ref var node = ref map.At(cx, cy);
                    if (tables.ClassOf(node.Object).IsFlag && node.Owner == owner)
                    {
                        return (cx & (map.Size.Width - 1), cy & (map.Size.Height - 1), ring);
                    }
                }
            }
        }

        return null;
    }

    // The road search from a node with the settings a fresh start gives (0x469ec5 to 0x46a230).
    void Search(int player, int x, int y)
    {
        var settings = new RoadSearchSettings();
        roads().Run(player, x, y, settings, plan => Build(player, x, y, plan));
    }

    // The flag search for the flag on a node (0x46a599) with the roads it builds.
    RoadSearchSettings? Connect(int player, int x, int y)
    {
        return roads().ConnectFlag(player, x, y, isStorageFlag, plan => Build(player, x, y, plan));
    }

    // The sweep (0x46a462 to 0x46a590): the nodes from the cursor on, a row at a time, give each flag of the player to the flag search.
    void Sweep(int player, OpponentFields fields, int budget)
    {
        var owner = Owner.Player(player);
        var (width, height) = (map.Size.Width, map.Size.Height);
        var cursor = fields.ScanCursor;
        do
        {
            var (x, y) = (cursor % width, cursor / width);
            ref var node = ref map.At(x, y);
            if (tables.ClassOf(node.Object).IsFlag && node.Owner == owner && Connect(player, x, y) is { } settings)
            {
                // A flag search that found a storage, or built a road, ends the sweep; one that found none costs 600 of the budget (0x46aa64, 0x46aa2f).
                budget = settings.Result != NoRoad ? 0 : budget - SearchCost;
            }

            cursor = (cursor + 1) % (width * height);
        } while (--budget >= 0);

        fields.ScanCursor = cursor;
    }

    bool Build(int player, int x, int y, RoadPlan plan)
    {
        if (plan.EndsAtNewFlag)
        {
            Send(player, CommandKind.PlaceFlag, plan.EndX, plan.EndY);
        }

        return sink()
            .Send(
                new Command
                {
                    Tick = 0,
                    Player = player,
                    Kind = CommandKind.BuildRoad,
                    X = x,
                    Y = y,
                    Directions = [.. plan.Directions],
                },
                Name
            );
    }

    bool Send(int player, int kind, int x, int y) =>
        sink()
            .Send(
                new Command
                {
                    Tick = 0,
                    Player = player,
                    Kind = kind,
                    X = x,
                    Y = y,
                },
                Name
            );
}
