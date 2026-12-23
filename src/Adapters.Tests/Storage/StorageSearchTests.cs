using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Tests.Transport;

namespace OpenSettlers.Tests.Storage;

// The lines of storage-searches.txt are the output of the emulator verbs goods and construct (tools/GhidraDump/emulate.py, ADR 0008) in a game with
// the castle and a finished storehouse at the setting's flag, whose keeper's mark stands on its flag from the first pass (docs/rules/storehouse.md, "The
// searches"). The engine stands the storehouse as the setting does: an item of the storage table with its stock, anchored at the flag, and the flag
// marked. It then runs the same passes and must hold the same fields. The scenario surplus-storehouse checks where a good with no request goes
// (the nearest storage's flag, none from a storage's own flag); the surplus-nearer-storehouse scenarios stand the storehouse at 15,9, and the refused
// ones press its "refuse goods" button (the setting switch) while a good is on its way to it; site-tie and site-storehouse check which storage serves
// a building site. The rules on made-up tables are in GoodsTransportTests and StorageDistributionTests.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class StorageSearchTests
{
    const string Fixture = "storage-searches.txt";

    static EmulatorFixture.Scenario Scenario(string name) =>
        EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == name);

    static List<int[]> Points(string list) =>
        list.Length == 0 ? [] : [.. list.Split(';').Select(point => point.Split(',').Select(int.Parse).ToArray())];

    // The storehouse the setting "stores" stands: HEAD X,Y,PLAYER / STOCK ENTRY=COUNT+... (the word at 6 plus twice the entry: the good entry + 1).
    static StorageItem StandStorehouse(Game game, string setting)
    {
        var entry = setting["stores=".Length..].Split('/');
        var head = entry[0].Split(',').Select(int.Parse).ToArray();
        var flag = game.Flags.SlotAt(head[0], head[1]);
        flag.Should().BeGreaterThanOrEqualTo(0, because: "the command's flags include the storehouse's");
        var stock = new Dictionary<Good, int>();
        foreach (var pair in entry.Length > 1 ? entry[1].Split('+', StringSplitOptions.RemoveEmptyEntries) : [])
        {
            var parts = pair.Split('=');
            stock[TestCatalog.GoodOf(int.Parse(parts[0], CultureInfo.InvariantCulture) + 1)] = int.Parse(
                parts[1],
                CultureInfo.InvariantCulture
            );
        }

        var item = game.Storages.Allocate(head[2]);
        item.Place(stock);
        item.Anchor(-1, flag);
        game.Flags[flag].IsStorage = true;

        return item;
    }

    [TestMethod]
    [DataRow("surplus-storehouse")]
    [DataRow("surplus-nearer-storehouse")]
    [DataRow("surplus-nearer-storehouse-refused")]
    [DataRow("surplus-nearer-storehouse-refused-carried")]
    public void AGoodWithNoRequestGoesToTheNearestStorageAndFromAStoragesOwnFlagFindsAnotherAsTheOriginalDoes(
        string name
    )
    {
        var scenario = Scenario(name);
        var settings = scenario.Command.Split('#');
        // goods:N:SEED:L:cx,cy:FLAGS:ROADS:fx,fy,T:PASSES[:WARM[:LATEROADS:AT[:PUTS]]]
        var parts = settings[0].Split(':');
        var map = RemovalGame.MapOf(parts);
        var game = RemovalGame.Started(parts, map);
        var storehouse = StandStorehouse(game, settings[1]);
        if (settings.Length > 2)
        {
            // A press of a panel button names the storage by its building's node, so the storehouse's building stands too.
            var head = game.Flags[storehouse.FlagSlot];
            Huts.Place(game, head.X - 1, head.Y - 1, BuildingType.Storehouse).Should().BeTrue();
            storehouse.Anchor(game.Buildings.Count - 1, storehouse.FlagSlot);
        }

        var passes = int.Parse(parts[8], CultureInfo.InvariantCulture);
        // Each put is PASS,PLACE,GOOD,SLOT, the slot in the emulator's numbering.
        var puts = parts[12]
            .Split(';')
            .Select(text => text.Split(',').Select(int.Parse).ToArray())
            .Select(put => (Pass: put[0], Place: put[1], Good: put[2], Flag: put[3] - 1))
            .ToList();
        var lines = scenario.Lines.ToDictionary(line => int.Parse(line["pass"], CultureInfo.InvariantCulture));
        var known = new Dictionary<int, string>();

        for (var pass = 0; pass < passes; pass++)
        {
            foreach (var put in puts.Where(put => put.Pass == pass))
            {
                game.LayGood(put.Flag, put.Place, TestCatalog.GoodOf(put.Good));
            }

            StorageSwitchRecordingTests.PressRecorded(game, scenario.Command, pass);
            game.Tick();
            if (lines.TryGetValue(pass, out var line))
            {
                foreach (var (key, value) in line.Where(pair => pair.Key[0] == 'f'))
                {
                    known[int.Parse(key[1..], CultureInfo.InvariantCulture) - 1] = value;
                }
            }

            foreach (var (flag, value) in known)
            {
                FlagGoodsTests
                    .Fields(game, flag)
                    .Should()
                    .Be(FlagGoodsTests.Expected(value), because: $"flag {flag} after pass {pass}");
            }
        }
    }

    [TestMethod]
    [DataRow("site-tie")]
    [DataRow("site-storehouse")]
    public void ABuildingSiteIsServedFromTheStoragesAsTheOriginalsHandOutRacesThem(string name) =>
        SitesAreServedAsRecorded(name, [("f2", "b3", 18, 6)]);

    [TestMethod]
    public void EachStorageServesTheSiteItsOwnSearchReachedFirstAsTheOriginalsHandOutDoes() =>
        SitesAreServedAsRecorded("sites-both", [("f2", "b3", 18, 6), ("f4", "b4", 21, 8)]);

    // Each site is the emulator's tokens for its flag (the request words) and its building (the goods on the way and on site), and the
    // flag's node. The emulator numbers the flags and the buildings one higher than the engine.
    static void SitesAreServedAsRecorded(string name, (string FlagToken, string BuildingToken, int X, int Y)[] sites)
    {
        var scenario = Scenario(name);
        var settings = scenario.Command.Split('#');
        // construct:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS
        var parts = settings[0].Split(':');
        var map = RemovalGame.MapOf(parts);
        var game = RemovalGame.Started(parts, map, handsOutGoods: true);
        var storehouse = StandStorehouse(game, settings[1]);
        var at = int.Parse(parts[8], CultureInfo.InvariantCulture);
        var passes = int.Parse(parts[9], CultureInfo.InvariantCulture);
        var lines = scenario.Lines.ToDictionary(line => int.Parse(line["pass"], CultureInfo.InvariantCulture));
        var tokens = new Dictionary<string, string>();

        for (var pass = 0; pass < passes; pass++)
        {
            if (pass == at)
            {
                game.ApplyCommands();
                foreach (var click in parts[10].Split(';'))
                {
                    var node = click[2..].Split(',').Select(number => int.Parse(number, CultureInfo.InvariantCulture));
                    Click(game, click[0], [.. node]);
                }
            }

            game.Tick();
            if (lines.TryGetValue(pass, out var line))
            {
                foreach (var (key, value) in line.Where(pair => pair.Key != "pass"))
                {
                    tokens[key] = value;
                }
            }

            // The storehouse's building is not stood, so a site's building is the one at its flag.
            foreach (var (flagToken, buildingToken, x, y) in sites)
            {
                if (!tokens.TryGetValue(flagToken, out var request))
                {
                    continue;
                }

                var slot = game.Flags.SlotAt(x, y);
                var flag = game.Flags[slot];
                Convert
                    .ToHexString([
                        ClassByte(flag.RequestOf(RequestWord.First)),
                        flag.RequestOf(RequestWord.First).Rank,
                        ClassByte(flag.RequestOf(RequestWord.Second)),
                        flag.RequestOf(RequestWord.Second).Rank,
                    ])
                    .Should()
                    .Be(request, because: $"{name}: the request words of the site at {x},{y} after pass {pass}");
                if (
                    tokens.TryGetValue(buildingToken, out var fill)
                    && game.Buildings.FirstOrDefault(building => !building.IsFree && building.Flag == slot) is { } site
                )
                {
                    (site.FillLow, site.FillHigh)
                        .Should()
                        .Be(
                            (Convert.ToInt32(fill[..2], 16), Convert.ToInt32(fill[2..], 16)),
                            because: $"{name}: the goods on the way and on site at {x},{y} after pass {pass}"
                        );
                }
            }

            if (!tokens.ContainsKey("st"))
            {
                continue;
            }

            Stock(game.CastleStock)
                .Should()
                .Be(tokens["st"], because: $"{name}: the castle's planks and stones after pass {pass}");
            Stock(storehouse)
                .Should()
                .Be(
                    tokens.GetValueOrDefault("st1", "3,3"),
                    because: $"{name}: the storehouse's planks and stones after pass {pass}"
                );
        }
    }

    static string Stock(StorageItem item) =>
        $"{item.Count(TestCatalog.GoodOf(8))},{item.Count(TestCatalog.GoodOf(10))}";

    // b@x,y,T places the site of the type T; k@G,N writes the castle's stock of the good G to N.
    static void Click(Game game, char kind, int[] node)
    {
        if (kind == 'k')
        {
            var good = TestCatalog.GoodOf(node[0]);
            while (game.CastleStock.Take(good)) { }

            for (var i = 0; i < node[1]; i++)
            {
                game.CastleStock.Add(good);
            }

            return;
        }

        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceBuilding,
                X = node[0],
                Y = node[1],
                Building = TestCatalog.BuildingOf(node[2]),
            }
        );
        game.ApplyCommands();
    }

    // The emulator's class byte of a request word: bit k set asks for the class k.
    static byte ClassByte(Request request) => request.Asks is { } asked ? (byte)(1 << asked.Class) : (byte)0;
}
