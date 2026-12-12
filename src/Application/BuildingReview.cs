using System;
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
    BuildingTable buildings,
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

    static bool IsInRange(int value, int first, int end) => value >= first && value < end;
}
