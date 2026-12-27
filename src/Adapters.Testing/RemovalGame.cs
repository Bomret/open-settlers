using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Storage;
using OpenSettlers.Application.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Import.HistoryEdition.Testing;

namespace OpenSettlers.Adapters.Testing;

/// <summary>
/// The game and the map a command of the emulator verb remove names, on the install's tables, and the bytes of the original's
/// building items that the engine's buildings are compared with.
/// </summary>
public static class RemovalGame
{
    static List<int[]> Points(string list) =>
        list.Length == 0 ? [] : [.. list.Split(';').Select(point => point.Split(',').Select(int.Parse).ToArray())];

    /// <summary>The game before the first pass of <c>remove:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS[:PUTS]</c>.</summary>
    public static Game Started(
        string[] parts,
        Map map,
        bool handsOutGoods = false,
        ConverterParity? converter = null,
        GameStart? setup = null,
        bool settlerDummy = false,
        IReadOnlyList<string>? settings = null
    )
    {
        var game = GameFactory.Create(
            converter?.Tables(TestProgram.Tables()) ?? TestProgram.Tables(),
            map,
            int.Parse(parts[3], CultureInfo.InvariantCulture),
            handsOutGoods: handsOutGoods,
            withoutModulesOf: converter?.WithoutModules,
            // The emulator verbs run without the settler supply leave player 0 out of the game, so the original's player check never runs.
            setup: setup is null
                ? GameStart.Replay with
                {
                    WithoutSettlerDummy = !settlerDummy,
                }
                : setup with
                {
                    Players =
                    [
                        .. setup.Players.Select(entry => entry.Player == 0 ? entry with { OutOfGame = true } : entry),
                    ],
                    WithoutSettlerDummy = !settlerDummy,
                }
        );
        if (settlerDummy)
        {
            // The scenario setting dummy=settler: a settler in state 0 has the slot 0, so the castle's settlers have the slots of a real game.
            ((SettlerTable)game.Settlers).Add(new Settler(new Jobless(), 0, 0, 0, 0, new RawState { StateCode = 0 }));
        }

        var castle = Points(parts[4]).Single();
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = castle[0],
                Y = castle[1],
            }
        );
        // The flags take their slots in the order the verb lists them, which the order of the commands of one tick (by node) would
        // change: each is applied at once.
        game.ApplyCommands();
        converter?.TakeUp(game);
        // The harness writes the castle's storage, then the terrain, the flags (a storage's added where the list lacks it), and the storages, and
        // the verb draws the roads after that. It writes a building without judging its site, which the engine's placement does, and a
        // building's flag beside written water is no site: the storages and huts stand here before the terrain.
        WriteCastle(game, Setting(settings, "castle"));
        var terrain = Setting(settings, "tr");
        var flags = Points(parts[5]);
        foreach (var entry in Stores(Setting(settings, "stores")))
        {
            var head = entry[0].Split(',').Select(int.Parse).ToArray();
            if (!flags.Any(flag => flag[0] == head[0] && flag[1] == head[1]))
            {
                flags.Add([head[0], head[1]]);
            }
        }

        foreach (var flag in flags)
        {
            game.Enqueue(
                new Command
                {
                    Tick = 0,
                    Player = 0,
                    Kind = CommandKind.PlaceFlag,
                    X = flag[0],
                    Y = flag[1],
                }
            );
            game.ApplyCommands();
        }

        StandStores(game, Setting(settings, "stores"));
        if (terrain is not null)
        {
            game.ApplyCommands();
            StandHuts(game, parts[7]);
            WriteTerrain(game.Map, terrain);
        }

        foreach (var road in parts[6].Split(';').Where(text => text.Length > 0).Select(text => text.Split(',')))
        {
            game.Enqueue(
                new Command
                {
                    Tick = 0,
                    Player = 0,
                    Kind = CommandKind.BuildRoad,
                    X = int.Parse(road[0], CultureInfo.InvariantCulture),
                    Y = int.Parse(road[1], CultureInfo.InvariantCulture),
                    Directions = [.. road[2].Select(c => c - '0')],
                }
            );
        }

        if (Setting(settings, "boatmen") == "coming")
        {
            game.ApplyCommands();
            ExpectBoatmen(game);
        }

        // The finished huts stand as a layout's finished-building entry leaves them, after the roads.
        game.ApplyCommands();
        if (terrain is null)
        {
            StandHuts(game, parts[7]);
        }

        return game;
    }

    /// <summary>The value of the scenario setting <paramref name="name"/> among the command's "#" settings, or null.</summary>
    public static string? Setting(IReadOnlyList<string>? settings, string name) =>
        settings
            ?.FirstOrDefault(setting => setting.StartsWith(name + "=", StringComparison.Ordinal))
            ?[(name.Length + 1)..];

    /// <summary>
    /// The entries of the scenario setting <c>stores=HEAD/STOCK/WAITING/SWITCHES;...</c> as their four fields.
    /// </summary>
    public static List<string[]> Stores(string? entries) =>
        entries is null
            ? []
            : [.. entries.Split(';').Select(entry => entry.Split('/').Concat(["", "", "", ""]).Take(4).ToArray())];

    /// <summary>
    /// The scenario setting <c>stores=</c>: a storehouse at the flag of the entry with its item, its flag's storage mark, and a keeper inside,
    /// as the harness stands one (EmulateMapStart.standStore), then the stock (the entry plus one is the good's code) and the waiting settlers.
    /// </summary>
    public static void StandStores(Game game, string? stores)
    {
        foreach (var entry in Stores(stores))
        {
            var head = entry[0].Split(',').Select(int.Parse).ToArray();
            Stand(game, head[0] - 1, head[1] - 1, BuildingType.Storehouse).Should().BeTrue();
            var building = game.Buildings.Single(candidate => candidate.X == head[0] - 1 && candidate.Y == head[1] - 1);
            var buildingSlot = Enumerable
                .Range(0, game.Buildings.Count)
                .Single(slot => game.Buildings[slot] == building);
            var item = game.Storages.Allocate(0);
            item.Anchor(buildingSlot, building.Flag);
            building.AtWork = true;
            building.FillLow = 0xff;
            building.FillHigh = 0xff;
            // The switches' first field is the flag's byte +0x42; without its bit 6 the flag is no storage's.
            game.Flags[building.Flag].IsStorage =
                entry[3].Length == 0 || (Convert.ToByte(entry[3].Split('.')[0], 16) & 0x40) != 0;
            var keeper = ((SettlerTable)game.Settlers).Add(
                new Settler(new CastleSettler(), 0, building.X, building.Y, 0, new BuiltCastle())
            );
            building.Worker = keeper;
            building.WorkerInside = true;
            Fill(game, item, building.X, building.Y, entry[1], entry[2]);
        }
    }

    // The command's HUTS: the finished building of type T north-west of each flag x,y.
    static void StandHuts(Game game, string huts)
    {
        foreach (var hut in Points(huts))
        {
            Stand(game, hut[0] - 1, hut[1] - 1, TestCatalog.BuildingOf(hut[2]))
                .Should()
                .BeTrue(because: "the fixture's hut has its site");
        }
    }

    /// <summary>
    /// A finished building as the harness stands one, which writes it without judging its site. A building beside the water of a
    /// generated lake is no site for the engine's placement, so the ground around it is flat land while it is placed and as before
    /// after.
    /// </summary>
    public static bool Stand(Game game, int x, int y, BuildingType type)
    {
        if (Huts.Place(game, x, y, type))
        {
            return true;
        }

        const int Grass = 5;
        const int Reach = 3;
        var level = game.Map.At(x, y).Height;
        var saved = new List<(int X, int Y, Terrain Upper, Terrain Lower, int Height)>();
        for (var dy = -Reach; dy <= Reach; dy++)
        {
            for (var dx = -Reach; dx <= Reach; dx++)
            {
                var column = (x + dx) & (game.Map.Size.Width - 1);
                var row = (y + dy) & (game.Map.Size.Height - 1);
                ref var node = ref game.Map.At(column, row);
                saved.Add((column, row, node.Upper, node.Lower, node.Height));
                node.Height = level;
                node.Upper = new Terrain { Code = Grass };
                node.Lower = new Terrain { Code = Grass };
            }
        }

        var placed = Huts.Place(game, x, y, type);
        foreach (var (column, row, upper, lower, height) in saved)
        {
            ref var node = ref game.Map.At(column, row);
            node.Upper = upper;
            node.Lower = lower;
            node.Height = height;
        }

        return placed;
    }

    // The scenario setting castle=STOCK/WAITING: the stock and the waiting settlers of player 0's castle, as a stores entry names them.
    static void WriteCastle(Game game, string? castle)
    {
        if (castle is null)
        {
            return;
        }

        var fields = castle.Split('/');
        var item = game.Storages.Of(0);
        var building = game.Buildings[item.BuildingSlot];
        // The setting names the stock of each good it lists, whatever the castle of the size starts with.
        foreach (var good in fields[0].Split('+', StringSplitOptions.RemoveEmptyEntries))
        {
            var code = TestCatalog.GoodOf(int.Parse(good.Split('=')[0], CultureInfo.InvariantCulture) + 1);
            while (item.Take(code)) { }
        }

        Fill(game, item, building.X, building.Y, fields[0], fields[1]);
    }

    // STOCK is ENTRY=COUNT+... and WAITING is JOB=COUNT+...: a waiting settler takes its turn in state 1 and enters the list; the count of
    // settlers without a job is the item's own (the entry through the door counts it, 0x43cc5f).
    static void Fill(Game game, StorageItem item, int x, int y, string stock, string waiting)
    {
        foreach (var good in stock.Split('+', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = good.Split('=').Select(int.Parse).ToArray();
            item.Add(TestCatalog.GoodOf(pair[0] + 1), pair[1]);
        }

        foreach (var group in waiting.Split('+', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = group.Split('=').Select(int.Parse).ToArray();
            for (var n = 0; n < pair[1]; n++)
            {
                ((SettlerTable)game.Settlers).Add(
                    new Settler(JobOf(pair[0]), 0, x, y, 0, new WaitsInCastle { Storage = item.Slot })
                );
                if (pair[0] == 21)
                {
                    item.JoblessCount++;
                }
            }
        }
    }

    /// <summary>The job of an original job number.</summary>
    public static Job JobOf(int code) =>
        code >= 22 ? new Knight(code - 22) : Job.Ported.Single(job => job.OriginalCode == code);

    // The scenario setting boatmen=coming: both ends of every water road expect their boatman, so that no flag asks for one.
    static void ExpectBoatmen(Game game)
    {
        for (var slot = 0; slot < game.Flags.Count; slot++)
        {
            for (var direction = 0; direction < 6; direction++)
            {
                if (game.Network.RoadAt(slot, direction) is { Water: true })
                {
                    game.Flags[slot].Side(direction).ExpectCarrier();
                }
            }
        }
    }

    /// <summary>
    /// The scenario setting <c>tr=X0,Y0,X1,Y1,VALUE;...</c> of an emulator command: the terrain byte of every node of each rectangle, the
    /// lower triangle in the low nibble, which the harness writes after the castle and before the flags and the roads.
    /// </summary>
    public static void WriteTerrain(Map map, string rectangles)
    {
        foreach (var rectangle in Points(rectangles))
        {
            for (var y = rectangle[1]; y <= rectangle[3]; y++)
            {
                for (var x = rectangle[0]; x <= rectangle[2]; x++)
                {
                    ref var node = ref map.At(x, y);
                    node.Upper = new Terrain { Code = rectangle[4] >> 4 };
                    node.Lower = new Terrain { Code = rectangle[4] & 15 };
                }
            }
        }
    }

    /// <summary>The map the command names: its size and seed, generated on the install's tables.</summary>
    public static Map MapOf(string[] parts)
    {
        MapSize.TryFromValue(int.Parse(parts[1], CultureInfo.InvariantCulture), out var size, out _);
        var seed = parts[2].Split(',').Select(word => Convert.ToUInt16(word, 16)).ToArray();

        return MapGenerator.Generate(
            TestProgram.Tables(),
            new MapSeed
            {
                W0 = seed[0],
                W1 = seed[1],
                W2 = seed[2],
            },
            size!
        );
    }

    /// <summary>
    /// The building's bytes as the item holds them: the node's offset, the type byte, the status, the flag's slot (one more than
    /// the engine's), the two bytes of the fill, the worker, the progress, and the word at 14 that a building taken down keeps its
    /// clock in (a building site holds its target height there, and its needs at 16 and 17). The castle's bytes from 14 hold a
    /// pointer to its storage, which the engine does not keep.
    /// </summary>
    public static string BuildingBytes(Building building, int width)
    {
        var bytes = new List<byte>();
        bytes.AddRange(BitConverter.GetBytes((building.Y * 2 * width + building.X) * 4));
        bytes.AddRange([
            (byte)(BuildingEncoder.TypeIndex(building, TestCatalog.Default) << 2 | building.Player),
            (byte)BuildingEncoder.Status(building),
        ]);
        bytes.AddRange(BitConverter.GetBytes((ushort)(building.Flag + 1)));
        bytes.AddRange(BitConverter.GetBytes((ushort)BuildingEncoder.Fill(building)));
        bytes.AddRange(BitConverter.GetBytes((ushort)BuildingEncoder.Worker(building)));
        // A building that is under attack holds bit 0 of byte 12, which a launch sets (0x44b279).
        var progress = BuildingEncoder.ProgressWord(building);
        bytes.AddRange(BitConverter.GetBytes((ushort)(building.UnderAttack ? progress | 1 : progress)));
        if (building.Site is { } site)
        {
            // A building site holds its target height at 14 and the planks and stones it needs at 16 and 17 (0x449a63); taken down it
            // holds the clock there (0x4617fd).
            bytes.AddRange(BitConverter.GetBytes(building.IsDemolishing ? building.Stamp : (ushort)site.TargetHeight));
            bytes.AddRange([(byte)site.Planks, (byte)site.Stones]);
        }
        else
        {
            bytes.AddRange(BitConverter.GetBytes(building.Stamp));
            bytes.AddRange([0, 0]);
        }

        return Convert.ToHexString([.. bytes]);
    }
}
