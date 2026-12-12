using System;
using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The computer opponent's building review task (<c>0x46aaca</c>, <c>docs/rules/computer-building-review.md</c>): from the slot its cursor
/// (<see cref="OpponentFields.ReviewCursor"/>) names it walks the player's finished buildings that do not burn, each type's handler judging
/// the building, until the budget of 500 is spent or the table ends. A building with nothing left to work on is taken down by a
/// <see cref="CommandKind.RemoveBuilding"/> command of the player through the sink, and a take-down ends the pass.
/// </summary>
/// <param name="players">The player blocks: the cursor.</param>
/// <param name="buildings">The building table.</param>
/// <param name="map">The map the handlers search round a building.</param>
/// <param name="catalog">The content catalog: the original's code of each building type.</param>
/// <param name="sink">The game's command sink, which exists once the game is built.</param>
public sealed class BuildingReview(
    PlayerBlocks players,
    IReadOnlyList<Building> buildings,
    Map map,
    ContentCatalog catalog,
    Func<CommandSink> sink
)
{
    /// <summary>The name the take-downs carry as their cause in the history.</summary>
    public const string Name = "building-review";

    // The budget of one run (0x46aaca) and what a handler's search costs: the original counts 1 for each slot it passes.
    const int Budget = 500;
    const int CutterCost = 0x14;
    const int FisherCost = 0xa;
    const int MineCost = 5;
    const int StorehouseCost = 0xa;
    const int FarmType = 12;
    const int FarmFloor = 500;
    const int FarmLevels = 8;
    const int FisherEntries = 64;

    // The stock sums that step the number of farms the stock feeds down from 8 (below 600) to 1 (2000 and above).
    static readonly int[] FarmLimits = [600, 700, 800, 900, 1000, 1500, 2000];
    const int MineEntries = 32;

    // The resource type bits of the granite, coal, iron, and gold mine (the types 5 to 8).
    static readonly int[] MineDeposit = [0x80, 0x60, 0x40, 0x20];

    // The first spiral entry a handler's search reads is 1: the building's own node is not searched.
    const int CutterEntries = 128;

    /// <summary>Runs the review for a computer player and returns the budget left (the original leaves it in its register).</summary>
    public int Run(int player)
    {
        var fields = players.FieldsOf(player)!;
        var budget = Budget;
        var slot = (int)fields.ReviewCursor;
        while (true)
        {
            if (
                slot < buildings.Count
                && buildings[slot] is { IsFree: false, Constructing: false, IsDemolishing: false } building
                && building.Player == player
                && catalog.EntryOf(building.Type)?.OriginalCode is { } code
            )
            {
                Review(player, building, code & 0x1f, ref budget);
            }

            slot++;
            budget--;
            if (budget < 0)
            {
                break;
            }

            // The original goes on while the slot is not past the table's count, so the slot at the count (never a building) is passed too.
            if (slot > buildings.Count)
            {
                slot = 0;
                break;
            }
        }

        fields.ReviewCursor = (ushort)slot;

        return (ushort)budget;
    }

    void Review(int player, Building building, int type, ref int budget)
    {
        switch (type)
        {
            case 2:
                Work(
                    player,
                    building,
                    CutterEntries,
                    CutterCost,
                    ref budget,
                    node => IsInRange(ObjectCode(node), 8, 0x18)
                );
                break;
            case 4:
                Work(
                    player,
                    building,
                    CutterEntries,
                    CutterCost,
                    ref budget,
                    node => IsInRange(ObjectCode(node), 0x48, 0x50)
                );
                break;
            case 1:
                // 0x46ad7c: a node of the lake's middle (flag bit 6) that holds an object byte and a lake detail.
                Work(
                    player,
                    building,
                    FisherEntries,
                    FisherCost,
                    ref budget,
                    node => ObjectByte(node) != 0 && node.LakeMark && LayerB(node) != 0
                );
                break;
            case 5:
            case 6:
            case 7:
            case 8:
                // 0x46af50 to 0x46b0f7: a deposit of the mine's resource type (the top three bits of record B's byte 0).
                Work(
                    player,
                    building,
                    MineEntries,
                    MineCost,
                    ref budget,
                    node => (LayerB(node) & 0xe0) == MineDeposit[type - 5]
                );
                break;
            case 12:
                ReviewFarm(player, building);
                break;
            case 10:
                // 0x46b231: a storehouse with its worker inside costs a search's price (see the rule note: its storage bits are not ported).
                if (building.WorkerInside)
                {
                    budget -= StorehouseCost;
                }

                break;
            case 9:
                // 0x46b184: a free node of lowland: no road, no lake mark, no object, and the terrain byte 0x55.
                Work(
                    player,
                    building,
                    CutterEntries,
                    CutterCost,
                    ref budget,
                    node => (FlagByte(node) & 0x7f) == 0 && ObjectCode(node) == 0 && TerrainByte(node) == 0x55
                );
                break;
        }
    }

    // A handler that looks for work round the building: it costs the search's price where it finds some; where it finds none the building is taken
    // down and the budget is spent at once, so the pass ends.
    void Work(int player, Building building, int entries, int cost, ref int budget, Func<Node, bool> hasWork)
    {
        var found = false;
        for (var entry = 1; entry <= entries && !found; entry++)
        {
            var (dx, dy) = Spiral.Offsets[entry];
            found = hasWork(map.At(building.X + dx, building.Y + dy));
        }

        if (!found)
        {
            TakeDown(player, building);
            budget = -1;
        }

        budget -= cost;
    }

    // 0x46b910: the farm is taken down where the player's finished farms outnumber what the stock of the first six goods feeds. The sum of the six
    // stock words (saturating at 0xffff) picks a level from 8 down to 1 by the limits 500, 600, 700, 800, 900, 1000, 1500, and 2000; below 500 the
    // handler judges nothing. The farm count is the original's word +0x1a, which each take-down lowers (the engine counts the table).
    void ReviewFarm(int player, Building building)
    {
        var stock = Math.Min(players.FieldsOf(player)!.Stock.Take(6).Sum(word => (int)word), ushort.MaxValue);
        if (stock < FarmFloor)
        {
            return;
        }

        var step = Array.FindIndex(FarmLimits, limit => stock < limit);
        var fed = FarmLevels - (step < 0 ? FarmLimits.Length : step);
        var farms = 0;
        foreach (var other in buildings)
        {
            farms +=
                other is { IsFree: false, Constructing: false, IsDemolishing: false }
                && other.Player == player
                && catalog.EntryOf(other.Type)?.OriginalCode is { } code
                && (code & 0x1f) == FarmType
                    ? 1
                    : 0;
        }

        if (fed < farms)
        {
            TakeDown(player, building);
        }
    }

    void TakeDown(int player, Building building) =>
        sink()
            .Send(
                new Command
                {
                    Tick = 0,
                    Player = player,
                    Kind = CommandKind.RemoveBuilding,
                    X = building.X,
                    Y = building.Y,
                },
                Name
            );

    // The node's bytes as the original's handlers read them: the object byte with the water mark in bit 7.
    static int ObjectByte(in Node node) => node.Object.Code | (node.WaterTriangle ? 0x80 : 0);

    static int ObjectCode(in Node node) => ObjectByte(node) & 0x7f;

    // The flag byte: the road bits, the lake mark in bit 6, and the flag mark in bit 7.
    static int FlagByte(in Node node) => node.Roads.Bits | (node.LakeMark ? 0x40 : 0) | (node.FlagMark ? 0x80 : 0);

    static int TerrainByte(in Node node) => (node.Upper.Code << 4) | node.Lower.Code;

    // Byte 0 of record B: the slot of the node's link where it has one, else the deposit or lake detail.
    static int LayerB(in Node node) => (node.Link ?? node.LakeDetail) & 0xff;

    static bool IsInRange(int value, int first, int end) => value >= first && value < end;
}
