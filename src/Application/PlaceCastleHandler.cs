namespace OpenSettlers.Simulation;

/// <summary>
/// Puts the player's first castle on the node where the original allows it, and once (<see cref="CommandKind.PlaceCastle"/>):
/// the castle with its stock, its flag, its territory, and its 20 first settlers, or the stock and settlers the command names.
/// </summary>
/// <param name="tables">The rule tables.</param>
/// <param name="map">The map the castle is written into: the castle, its flag, the heights, and the territory.</param>
/// <param name="castle">The castle and its stock.</param>
/// <param name="startStock">The stock the castle holds when it is placed, unless the command names its own (<see cref="Command.Stock"/>).</param>
/// <param name="flags">The flag table.</param>
/// <param name="buildings">The building table: the castle takes its next free slot.</param>
/// <param name="settlers">The settler table.</param>
/// <param name="roster">The castle's settlers.</param>
/// <param name="history">The history.</param>
/// <param name="causes">The causes.</param>
/// <param name="territory">The territory update, which gives the castle its start territory once the castle stands in the building table.</param>
/// <param name="players">The players' blocks, whose castle bit the placement sets.</param>
/// <param name="supply">The settler supply, which counts from the placement; null in a game without it.</param>
public sealed class PlaceCastleHandler(
    RuleTables tables,
    Map map,
    CastleStock castle,
    System.Collections.Generic.IReadOnlyDictionary<Good, int> startStock,
    FlagTable flags,
    BuildingTable buildings,
    SettlerTable settlers,
    CastleRoster roster,
    GameHistory history,
    Causes causes,
    Territory territory,
    PlayerBlocks players,
    SettlerSupply? supply = null
) : ICommandHandler
{
    /// <inheritdoc/>
    public int Kind => CommandKind.PlaceCastle;

    /// <inheritdoc/>
    public bool Handle(Command command)
    {
        var (x, y) = (command.X, command.Y);
        if (castle.Castle is not null)
        {
            return false;
        }

        var site = BuildSite.Evaluate(tables, map, x, y, 0, hasCastle: false);
        if (!site.IsCastleSite)
        {
            return false;
        }

        castle.Place(
            new Castle
            {
                X = x,
                Y = y,
                Height = site.Height,
            },
            command.Stock ?? startStock
        );
        // The castle and its flag take the next free slots of their tables (the first ones, where no other building or flag stands).
        var buildingSlot = buildings.NextSlot;
        var flagSlot = flags.NextSlot;
        CastlePlacement.Apply(map, x, y, site.Height, buildingSlot, flagSlot);
        // The castle's flag stands south-east of it.
        FlagSlots.Add(flags, history, (x + 1) & (map.Size.Width - 1), (y + 1) & (map.Size.Height - 1), command.Player);
        roster.CreateCastleSettlers(x, y, flagSlot, command.Settlers);
        castle.Anchor(buildingSlot, flagSlot);
        players.CastlePlaced(command.Player);
        territory.Update(x, y);
        supply?.Start();
        var cause = causes.Command(history.BuildingId(buildingSlot));
        history.RecordBuilding(buildingSlot, EventType.PlaceCastle, cause, history.FlagId(flagSlot).ToString());
        history.RecordFlag(flagSlot, EventType.PlaceCastle, cause);
        for (var slot = 0; slot < settlers.Count; slot++)
        {
            history.RecordSettler(slot, EventType.PlaceCastle, cause);
        }

        return true;
    }
}
