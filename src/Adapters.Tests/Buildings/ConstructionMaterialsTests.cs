using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Buildings;

// The lines of construction-materials.txt are the output of the emulator verb construct (tools/GhidraDump/emulate.py, ADR 0008): the
// original's passes of a game with a castle, flags, roads, and building sites, with the phase routine 0x42965c at the last phase of each
// cycle, which hands the castle's goods out to the requests. The engine runs the same commands and must hold the same request words,
// the same goods on site and on the way, the same stock, and the same random generator as the lines list them
// (docs/rules/construction-materials.md), the same goods and destinations in the castle's outstanding slots, and the same bytes of its keeper. The rules on made-up tables are in SitePassTests,
// RequestSearchTests, and StorageDistributionTests.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class ConstructionMaterialsTests
{
    const string Fixture = "construction-materials.txt";

    // The castle's keeper, the first settler after the dummy of the settler table.
    const int KeeperSlot = 1;

    [TestMethod]
    [DataRow("two-sites")]
    [DataRow("two-sites-carried")]
    [DataRow("stock-empty")]
    [DataRow("two-sites-planks-setting")]
    public void TheRequestsTheGoodsOnSiteAndOnTheWayAndTheStockMatchTheEmulator(string name)
    {
        var scenario = EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == name);
        // construct:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS
        var command = scenario.Command.Split('#');
        var parts = command[0].Split(':');
        var map = RemovalGame.MapOf(parts);
        var game = RemovalGame.Started(
            parts,
            map,
            handsOutGoods: true,
            settlerDummy: command.Contains("dummy=settler")
        );
        var at = int.Parse(parts[8], CultureInfo.InvariantCulture);
        var passes = int.Parse(parts[9], CultureInfo.InvariantCulture);
        var lines = scenario
            .Lines.Where(line => line.ContainsKey("pass"))
            .ToDictionary(line => int.Parse(line["pass"], CultureInfo.InvariantCulture));
        var clickLines = scenario.Lines.Where(line => line.ContainsKey("click")).ToList();
        var flags = new Dictionary<int, string>();
        var buildings = new Dictionary<int, string>();
        string? keeper = null;
        string? stock = null;
        string? rng = null;

        void Take(Dictionary<string, string> line)
        {
            foreach (var (key, value) in line.Where(pair => pair.Key.Length > 0))
            {
                switch (key[0], key.Length > 1 && char.IsDigit(key[1]))
                {
                    case ('f', true):
                        flags[int.Parse(key[1..], CultureInfo.InvariantCulture)] = value;
                        break;
                    case ('b', true):
                        buildings[int.Parse(key[1..], CultureInfo.InvariantCulture)] = value;
                        break;
                    case ('s', true):
                        keeper = value;
                        break;
                    case ('s', false) when key == "st":
                        stock = value;
                        break;
                    case ('r', false) when key == "rng":
                        rng = value;
                        break;
                }
            }
        }

        for (var pass = 0; pass < passes; pass++)
        {
            if (pass == at)
            {
                game.ApplyCommands();
                var clicks = parts[10].Split(';');
                for (var index = 0; index < clicks.Length; index++)
                {
                    var click = clicks[index];
                    var node = click[2..].Split(',').Select(number => int.Parse(number, CultureInfo.InvariantCulture));
                    Click(game, click[0], [.. node]);
                    Take(clickLines[index]);
                    Check(game, $"{name}: after the click {click}", flags, buildings, keeper, stock, rng);
                }
            }

            game.Tick();
            Take(lines.GetValueOrDefault(pass) ?? []);
            Check(game, $"{name}: after pass {pass}", flags, buildings, keeper, stock, rng);
        }
    }

    // w@O,V writes the player word at +O to V, the panel click's store: the command that sets the setting at that offset to the slider step of V.
    // b@x,y,T places the site of the type T, l@x,y,H levels the node and its six neighbours to the height H (the digger's work).
    static void Click(Game game, char kind, int[] node)
    {
        if (kind == 'w')
        {
            (node[1] % DistributionSetting.WordsPerStep)
                .Should()
                .Be(0, because: "the click writes a word of a slider step");
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.SetSetting,
                    X = 0,
                    Y = 0,
                    Setting = DistributionSetting.AtOffset(node[0]),
                    Value = node[1] / DistributionSetting.WordsPerStep,
                }
            );
            game.ApplyCommands();

            return;
        }

        if (kind == 'b')
        {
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

            return;
        }

        for (var direction = -1; direction < Direction.Count; direction++)
        {
            var (dx, dy) = direction < 0 ? (0, 0) : Direction.Steps[direction];
            game.Map.At(node[0] + dx, node[1] + dy).Height = node[2];
        }
    }

    static void Check(
        Game game,
        string when,
        Dictionary<int, string> flags,
        Dictionary<int, string> buildings,
        string? keeper,
        string? stock,
        string? rng
    )
    {
        foreach (var (slot, expected) in flags)
        {
            if (slot - 1 >= game.Flags.Count)
            {
                continue;
            }

            var bytes = Convert.FromHexString(expected);
            var flag = game.Flags[slot - 1];
            Convert
                .ToHexString([
                    ClassByte(flag.RequestOf(RequestWord.First)),
                    flag.RequestOf(RequestWord.First).Rank,
                    ClassByte(flag.RequestOf(RequestWord.Second)),
                    flag.RequestOf(RequestWord.Second).Rank,
                ])
                .Should()
                .Be(Convert.ToHexString(bytes[0x42..0x46]), because: $"{when}: the request words of flag {slot}");
        }

        foreach (var (slot, expected) in buildings)
        {
            // Slot 0 is the dummy of the building table, slot 1 the castle.
            if (slot < 2 || slot - 1 >= game.Buildings.Count)
            {
                continue;
            }

            var bytes = Convert.FromHexString(expected);
            var building = game.Buildings[slot - 1];
            Held(building.FillLow)
                .Should()
                .Be(Held(bytes[8]), because: $"{when}: the planks of site {slot}, on site and on the way");
            Held(building.FillHigh)
                .Should()
                .Be(Held(bytes[9]), because: $"{when}: the stones of site {slot}, on site and on the way");
            ((int)building.Progress)
                .Should()
                .Be(bytes[12] | bytes[13] << 8, because: $"{when}: the progress word of site {slot}");
        }

        if (keeper is not null)
        {
            WorkerBytes
                .Hex(game.Settlers[KeeperSlot], game.Map.Size.Width)
                .Should()
                .Be(keeper, because: $"{when}: the castle's keeper");
        }

        if (stock is not null)
        {
            var bytes = Convert.FromHexString(stock);
            Storehouses
                .OutstandingBytes(game.CastleStock)
                .Should()
                .Be(Convert.ToHexString(bytes[0x3a..0x40]), because: $"{when}: the castle's outstanding slots");
            foreach (var good in new[] { Good.Log, Good.Plank, Good.Stone })
            {
                game.CastleStock.Count(good)
                    .Should()
                    .Be(
                        bytes[4 + 2 * TestCatalog.CodeOf(good)] | bytes[5 + 2 * TestCatalog.CodeOf(good)] << 8,
                        because: $"{when}: the castle's count of the good {good}"
                    );
            }
        }

        if (rng is not null)
        {
            var words = game.RandomState;
            $"{words.W0:X4},{words.W1:X4},{words.W2:X4}".Should().Be(rng, because: $"{when}: the generator");
        }
    }

    // The emulator's class byte of a request word: bit k set asks for the class k.
    static byte ClassByte(Request request) => request.Asks is { } asked ? (byte)(1 << asked.Class) : (byte)0;

    // The goods a fill byte holds: the high nibble is on site, the low nibble on the way.
    static int Held(int fill) => (fill >> 4) + (fill & 0xf);
}
