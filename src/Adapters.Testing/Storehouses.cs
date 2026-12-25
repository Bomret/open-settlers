using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenSettlers.Application.Storage;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;

namespace OpenSettlers.Adapters.Testing;

/// <summary>
/// The storehouse the scenario setting <c>stores</c> of the emulator stands (EmulateMapStart.standStore), and the bytes of a storage item's
/// outstanding slots.
/// </summary>
public static class Storehouses
{
    /// <summary>
    /// Stands the storehouse of <c>stores=X,Y,PLAYER/ENTRY=COUNT+...</c>: the finished building north-west of the flag at X,Y, its keeper inside in state 12, and its
    /// storage item with the stock (the entry plus one is the good's code), the flag marked. It stands without the placement's check of the site, as the
    /// harness stands it, and answers the item.
    /// </summary>
    public static StorageItem Stand(Game game, string setting)
    {
        var entry = setting["stores=".Length..].Split('/');
        var head = Numbers(entry[0], ',');
        var flag = game.Flags.SlotAt(head[0], head[1]);
        if (flag < 0)
        {
            throw new InvalidOperationException($"no flag at {head[0]},{head[1]}");
        }

        var (x, y) = (head[0] - 1, head[1] - 1);
        var keeper = ((SettlerTable)game.Settlers).Add(
            new Settler(new CastleSettler(), head[2], x, y, 0, new BuiltCastle())
            {
                // The keeper's start gives him the timer of a keeper who came in (0x43cbac).
                Timer = 0x3f,
            }
        );
        var slot = ((BuildingTable)game.Buildings).Add(
            new Building(BuildingType.Storehouse, x, y, flag, constructing: false)
            {
                Player = head[2],
                AtWork = true,
                FillLow = 0xff,
                FillHigh = 0xff,
                Worker = keeper,
                WorkerInside = true,
            }
        );
        ref var node = ref game.Map.At(x, y);
        node.Roads = node.Roads.With(1);
        node.Object = MapObject.LargeHut;
        node.LinkTo(slot);
        ref var flagNode = ref game.Map.At(head[0], head[1]);
        flagNode.Roads = flagNode.Roads.With(4);

        var stock = new Dictionary<Good, int>();
        foreach (var pair in entry.Length > 1 ? entry[1].Split('+', StringSplitOptions.RemoveEmptyEntries) : [])
        {
            var parts = Numbers(pair, '=');
            stock[TestCatalog.GoodOf(parts[0] + 1)] = parts[1];
        }

        var item = game.Storages.Allocate(head[2]);
        item.Place(stock);
        item.Anchor(slot, flag);
        game.Flags[flag].IsStorage = true;

        return item;
    }

    /// <summary>
    /// The bytes <c>+0x3a</c> to <c>+0x3f</c> of the item: the goods of the two outstanding slots and their destination words, the flag's slot plus one.
    /// </summary>
    public static string OutstandingBytes(StorageItem item)
    {
        var slots = new[] { item.FirstOutstanding, item.SecondOutstanding };

        return Convert.ToHexString([
            .. slots.Select(slot => slot.IsFree ? (byte)0 : (byte)TestCatalog.CodeOf(slot.Good)),
            .. slots.SelectMany(slot => BitConverter.GetBytes((ushort)(slot.Destination is { } flag ? flag + 1 : 0))),
        ]);
    }

    static int[] Numbers(string text, char separator) =>
        [.. text.Split(separator).Select(number => int.Parse(number, CultureInfo.InvariantCulture))];
}
