namespace OpenSettlers.Application.Storage;

/// <summary>
/// Puts the command's player's first castle on the node where the original allows it, and once for each player
/// (<see cref="CommandKind.PlaceCastle"/>): the castle with its stock, its flag, its territory, and its 20 first settlers, or the stock and
/// settlers the command names. The castle takes the first free slot of the building table and of the flag table (<c>0x442704</c>); a node
/// another player owns is no castle site, because the site is judged for a player who owns nothing yet. A castle is refused where the
/// flag table is full.
/// </summary>
/// <param name="tables">The rule tables.</param>
/// <param name="map">The map the castle is written into: the castle, its flag, the heights, and the territory.</param>
/// <param name="storages">The storage table: the castle takes its first free item.</param>
/// <param name="startStocks">
/// The stock each player's castle holds when it is placed, by the player's number, unless the command names its own
/// (<see cref="Command.Stock"/>).
/// </param>
/// <param name="flags">The flag table.</param>
/// <param name="buildings">The building table: the castle takes its next free slot.</param>
/// <param name="roster">The castle's settlers.</param>
/// <param name="history">The history.</param>
/// <param name="causes">The causes.</param>
/// <param name="territory">The territory update, which gives the castle its start territory once the castle stands in the building table.</param>
/// <param name="players">
/// The players' blocks: the castle bit and the castle's node are set, the placing player's emergency program starts where its byte 2
/// bit 6 is set (<see cref="PlayerBlocks.HasGameBit"/>), and a computer player's executor starts.
/// </param>
/// <param name="supplies">The settler supplies: the placing player's counts from the placement; null in a game without them.</param>
public sealed class PlaceCastleHandler(
    RuleTables tables,
    Map map,
    StorageTable storages,
    System.Collections.Generic.IReadOnlyList<System.Collections.Generic.IReadOnlyDictionary<Good, int>> startStocks,
    FlagTable flags,
    BuildingTable buildings,
    CastleRoster roster,
    GameHistory history,
    Causes causes,
    Territory territory,
    PlayerBlocks players,
    SettlerSupplies? supplies = null
) : ICommandHandler
{
    // The planks and stones the placement takes off the start stock (0x442704, StartStock).
    const int CastlePlanks = 7;

    const int CastleStones = 2;

    /// <inheritdoc/>
    public int Kind => CommandKind.PlaceCastle;

    /// <inheritdoc/>
    public bool Handle(Command command)
    {
        var (x, y) = (command.X, command.Y);
        // A full flag table ends the placement before it writes anything (0x442704).
        if (players.HasCastle(command.Player) || flags.IsFull)
        {
            return false;
        }

        var site = BuildSite.Evaluate(tables, map, x, y, command.Player, hasCastle: false);
        if (!site.IsCastleSite)
        {
            return false;
        }

        // The castle is one item of the storage table (0x45dd1c); the player's castle bit and the castle's node are the player's.
        var castle = storages.Allocate(command.Player);
        castle.Place(command.Stock ?? startStocks[command.Player]);
        players.PlaceCastle(
            command.Player,
            new Castle
            {
                X = x,
                Y = y,
                Height = site.Height,
            }
        );
        // The castle and its flag take the next free slots of their tables (the first ones, where no other building or flag stands).
        var buildingSlot = buildings.NextSlot;
        var flagSlot = flags.NextSlot;
        CastlePlacement.Apply(map, x, y, site.Height, buildingSlot, flagSlot);
        // The castle's flag stands south-east of it.
        FlagSlots.Add(flags, history, (x + 1) & (map.Size.Width - 1), (y + 1) & (map.Size.Height - 1), command.Player);
        // The placement (0x442704) writes the storage mark of the castle's flag, bytes +0x42 = 0xc0 and +0x44 = 0x80 (the keeper's start does for a storehouse).
        flags[flagSlot].IsStorage = true;
        System.Collections.Generic.List<int> castleSettlers = [];
        roster.CreateCastleSettlers(command.Player, x, y, flagSlot, castleSettlers, command.Settlers);
        castle.Anchor(buildingSlot, flagSlot);
        // The placement adds the weight of the castle's catalog entry to the player's weight counter (+0x116): the History Edition's is 20
        // (the immediate at 0x442704, the castle's entry in the table at 0x41e615), and the same entry rules the capture of a castle.
        players.Weight[command.Player] += (uint)(tables.Catalog.EntryOf(BuildingType.Castle)?.Weight ?? 0);
        if (players.HasGameBit(command.Player))
        {
            // The placement (0x442704) starts the player's emergency program and sets the planks and stones it took off the start stock aside;
            // a command that names its own stock takes none off.
            var takesOff = command.Stock is null;
            players.Emergency(command.Player).Arm(takesOff ? CastlePlanks : 0, takesOff ? CastleStones : 0);
        }

        if (players.IsComputer(command.Player))
        {
            // The executor's state 0 sites the castle of a computer player and, once it has placed it, sets state 1 and the count 24 (0x474d7e
            // to 0x474d9d, INV-0019: the test of the player is the computer's own).
            players.SetExecutorState(command.Player, ComputerExecutor.Counting);
            players.FieldsOf(command.Player)!.ExecutorCount = ComputerExecutor.StartCount;
        }

        territory.Update(x, y);
        supplies?.Of(command.Player).Start();

        var cause = causes.Command(history.BuildingId(buildingSlot));
        history.RecordBuilding(buildingSlot, EventType.PlaceCastle, cause, history.FlagId(flagSlot).ToString());
        history.RecordFlag(flagSlot, EventType.PlaceCastle, cause);
        foreach (var slot in castleSettlers)
        {
            history.RecordSettler(slot, EventType.PlaceCastle, cause);
        }

        return true;
    }
}
