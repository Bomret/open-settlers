using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Tests.Transport;

namespace OpenSettlers.Tests.Storage;

// The lines of keeper-carry-out.txt are the output of the emulator verb construct (tools/GhidraDump/emulate.py, ADR 0008): the hand-outs of a castle and of a
// storehouse, and the keeper's way out with each good and back in (docs/rules/storehouse.md, "The outstanding slots" and "The keeper"). The engine runs the
// same passes and must hold the same bytes after each: the keeper's settler, the item's slots, and the goods of the storage's flag. The rules on made-up tables
// are in StorageDistributionTests and StorageKeeperTests.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class KeeperCarryOutRecordingTests
{
    [TestMethod]
    [DataRow("castle")]
    [DataRow("castle-full-flag")]
    [DataRow("castle-settler-leaves")]
    [DataRow("storehouse")]
    [DataRow("direct-path")]
    public void TheSlotsTheKeeperAndTheLaidGoodsHoldTheBytesOfTheOriginalAfterEachPass(string name)
    {
        var scenario = EmulatorFixture.Load("keeper-carry-out.txt").Single(candidate => candidate.Name == name);
        var command = scenario.Command.Split('#');
        // construct:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS[:PUTS]
        var parts = command[0].Split(':');
        var game = RemovalGame.Started(
            parts,
            RemovalGame.MapOf(parts),
            handsOutGoods: true,
            settlerDummy: command.Contains("dummy=settler")
        );
        var stores = command.SingleOrDefault(setting => setting.StartsWith("stores=", StringComparison.Ordinal));
        var storage = stores is null ? game.CastleStock : Storehouses.Stand(game, stores);
        var clicks = parts[10]
            .Split(';')
            .Select(text => text.Split('='))
            .Select(click => (Pass: click.Length > 1 ? click[0] : parts[8], Click: click[^1]))
            .ToLookup(click => int.Parse(click.Pass, CultureInfo.InvariantCulture), click => click.Click);
        var puts = (parts.Length > 11 ? parts[11].Split(';').Select(Numbers) : []).ToLookup(put => put[0]);
        var lines = scenario.Lines.ToDictionary(line => int.Parse(line["pass"], CultureInfo.InvariantCulture));
        var known = new Dictionary<string, string>();

        for (var pass = 0; pass < int.Parse(parts[9], CultureInfo.InvariantCulture); pass++)
        {
            foreach (var click in clicks[pass])
            {
                Click(game, click[0], Numbers(click[2..]));
            }

            foreach (var put in puts[pass])
            {
                Put(game, put);
            }

            game.Tick();
            foreach (var (key, value) in lines.GetValueOrDefault(pass) ?? [])
            {
                known[key] = key[0] == 'f' ? FlagGoodsTests.Expected(value) : value;
            }

            foreach (var (key, value) in known.Where(pair => pair.Key != "pass"))
            {
                Bytes(game, storage, key).Should().Be(value, because: $"{name}: {key} after pass {pass}");
            }
        }
    }

    static int[] Numbers(string list) =>
        [.. list.Split(',').Select(number => int.Parse(number, CultureInfo.InvariantCulture))];

    // The bytes of a field of the recording: out the item's slots, left its count of settlers leaving, s<slot> a settler, c<slot> a settler's first 12
    // bytes, f<slot> a flag, numbered one higher than the engine's.
    static string Bytes(Game game, StorageItem storage, string key) =>
        key switch
        {
            "out" => Storehouses.OutstandingBytes(storage),
            "left" => Convert.ToHexString(BitConverter.GetBytes((ushort)storage.LeavingCount)),
            ['s', .. var slot] => SettlerBytes(game, slot),
            ['c', .. var slot] => SettlerBytes(game, slot)[..24],
            _ => FlagGoodsTests.Fields(game, int.Parse(key[1..], CultureInfo.InvariantCulture) - 1),
        };

    static string SettlerBytes(Game game, string slot) =>
        WorkerBytes.Hex(game.Settlers[int.Parse(slot, CultureInfo.InvariantCulture)], game.Map.Size.Width);

    // PASS,FLAG,PLACE,GOOD,DEST lays the good on the place of the flag, bound for the flag DEST; the flags are numbered one higher than the engine's.
    static void Put(Game game, int[] put)
    {
        var flag = game.Flags[put[1] - 1];
        game.PlaceGood(flag.X, flag.Y, put[2], TestCatalog.GoodOf(put[3])).Should().BeNull();
        flag.Places[put[2]].SendTo(put[4] - 1);
    }

    // b@x,y,T places the site of the type T; g@x,y sends a geologist to the flag; k@G,N writes the castle's stock of the good G to N; y@x,y,S writes
    // the settler slot S into the worker's word of the building on the node, 0 for none.
    static void Click(Game game, char kind, int[] numbers)
    {
        switch (kind)
        {
            case 'k':
                StorageSearchTests.SetStock(game, numbers[0], numbers[1]);
                break;
            case 'y':
                game.Buildings.Single(building => (building.X, building.Y) == (numbers[0], numbers[1])).Worker =
                    numbers[2];
                break;
            default:
                game.Enqueue(
                    new Command
                    {
                        Tick = game.TickCount,
                        Player = 0,
                        Kind = kind == 'g' ? CommandKind.SendGeologist : CommandKind.PlaceBuilding,
                        X = numbers[0],
                        Y = numbers[1],
                        Building = kind == 'g' ? null : TestCatalog.BuildingOf(numbers[2]),
                    }
                );
                game.ApplyCommands();
                break;
        }
    }
}
