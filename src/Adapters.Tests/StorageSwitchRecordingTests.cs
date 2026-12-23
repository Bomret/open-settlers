using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The lines of storage-switches.txt are the output of the emulator verb construct with the click u@x,y,A (tools/GhidraDump/emulate.py, ADR 0008): the
// storage panel's six buttons, the handlers 0x447956 to 0x447ba6, run on the castle at 15,5 and on a finished storehouse at the flag 19,4 (its
// building at 18,3). Each line lists the item's byte 1 and the flag's bytes +0x42 and +0x44 after the click. The engine takes the command that sets
// the same switch and must hold the same bits: the item's byte 1 is the goods switch in bits 0 and 1 and the settlers switch in bits 2 and 3, the flag's
// byte +0x44 bit 7 is the goods mark, and +0x42 bit 7 the settlers mark (bit 6 stays the storage mark). The scenarios castle-goods-empty-out and
// castle-settlers-empty-out run the phase routine and the settlers' turns after the castle's emptying buttons: the engine's goods leave the stock in the
// original's order, and its settlers pass the same states and take the same walk vectors at the same passes (the goods carry-out is not ported).
[TestClass]
[TestCategory(Needs.Install)]
public sealed class StorageSwitchRecordingTests
{
    const string Fixture = "storage-switches.txt";

    // Where the engine stands the storehouse: the emulator's stands at 18,3, a node the engine's placement refuses on this map. The switches do not depend on the place.
    const int HouseX = 18;
    const int HouseY = 7;

    // The action numbers of the panel buttons.
    static (StorageSwitch Switch, SwitchMode Mode) Button(int action) =>
        action switch
        {
            195 => (StorageSwitch.Goods, SwitchMode.Accept),
            196 => (StorageSwitch.Goods, SwitchMode.Refuse),
            197 => (StorageSwitch.Goods, SwitchMode.EmptyOut),
            198 => (StorageSwitch.Settlers, SwitchMode.Accept),
            199 => (StorageSwitch.Settlers, SwitchMode.Refuse),
            _ => (StorageSwitch.Settlers, SwitchMode.EmptyOut),
        };

    static int Bits(SwitchMode mode, int low) =>
        mode switch
        {
            SwitchMode.Refuse => 1 << low,
            SwitchMode.EmptyOut => 3 << low,
            _ => 0,
        };

    [TestMethod]
    public void EachSwitchCommandLeavesTheItemAndFlagBitsTheOriginalsPanelHandlerWrites()
    {
        var scenario = EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == "panel-buttons");
        var settings = scenario.Command.Split('#');
        var parts = settings[0].Split(':');
        // The engine's storehouse stands at HouseX,HouseY, where its placement allows one on this map, with its own flag.
        parts[5] = "18,6";
        var map = RemovalGame.MapOf(parts);
        var game = RemovalGame.Started(parts, map, handsOutGoods: true);
        var castle = game.CastleStock;
        game.PlaceFinishedBuilding(BuildingType.Storehouse, HouseX, HouseY).Should().BeTrue();
        var house = game.Buildings.Single(building => building.Type == BuildingType.Storehouse);
        var storehouse = game.Storages.Allocate(0);
        storehouse.Anchor(game.Buildings.Count - 1, house.Flag);
        game.Flags[house.Flag].IsStorage = true;
        game.Flags[game.Buildings.Single(building => building.Type == BuildingType.Castle).Flag]
            .IsStorage.Should()
            .BeTrue();

        foreach (var line in scenario.Lines)
        {
            var click = line["click"]
                [2..]
                .Split(',')
                .Select(number => int.Parse(number, CultureInfo.InvariantCulture))
                .ToArray();
            var (which, mode) = Button(click[2]);
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.SetSwitch,
                    X = click[0] == 18 ? HouseX : click[0],
                    Y = click[0] == 18 ? HouseY : click[1],
                    Switch = which,
                    Mode = mode,
                }
            );
            game.ApplyCommands();

            var item = click[0] == 18 ? storehouse : castle;
            var flag = game.Flags[item.FlagSlot];
            var item1 = Bits(item.GoodsSwitch, 0) | Bits(item.SettlersSwitch, 2);
            var f42 = (flag.IsStorage ? 0x40 : 0) | (flag.AcceptsSettlers ? 0x80 : 0);
            var f44 = flag.AcceptsGoods ? 0x80 : 0;
            (item1, f42, f44)
                .Should()
                .Be(
                    (
                        int.Parse(line["item1"], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                        int.Parse(line["f42"], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                        int.Parse(line["f44"], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
                    ),
                    because: line["click"]
                );
        }
    }

    // The scenario's game before its first pass, with the castle, flags, and roads of the verb's command, and the click the command names at its pass.
    static (Game Game, int Passes, int ClickAt, StorageSwitch Switch, SwitchMode Mode) Start(
        EmulatorFixture.Scenario scenario
    )
    {
        var parts = scenario.Command.Split(':');
        var game = RemovalGame.Started(parts, RemovalGame.MapOf(parts), handsOutGoods: true);
        var click = parts[10].Split('=');
        var (which, mode) = Button(int.Parse(click[1].Split(',')[2], CultureInfo.InvariantCulture));

        return (
            game,
            int.Parse(parts[9], CultureInfo.InvariantCulture),
            int.Parse(click[0], CultureInfo.InvariantCulture),
            which,
            mode
        );
    }

    // The setting switch=PASS@X,Y,A;... of a recorded command: presses the button A on the storage at the node X,Y before the pass PASS.
    internal static void PressRecorded(Game game, string command, int pass)
    {
        foreach (var setting in command.Split('#').Where(part => part.StartsWith("switch=", StringComparison.Ordinal)))
        {
            foreach (var press in setting["switch=".Length..].Split(';').Select(text => text.Split('@', ',')))
            {
                var numbers = press.Select(number => int.Parse(number, CultureInfo.InvariantCulture)).ToArray();
                if (numbers[0] == pass)
                {
                    var (which, mode) = Button(numbers[3]);
                    Click(game, numbers[1], numbers[2], which, mode);
                }
            }
        }
    }

    static void Click(Game game, int x, int y, StorageSwitch which, SwitchMode mode)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.SetSwitch,
                X = x,
                Y = y,
                Switch = which,
                Mode = mode,
            }
        );
        game.ApplyCommands();
    }

    // The castle's count of each good of the original, by its code.
    static Dictionary<int, int> Stock(Game game) =>
        TestProgram
            .Tables()
            .Catalog.Goods.Where(entry => entry.OriginalCode is not null)
            .ToDictionary(
                entry => entry.OriginalCode!.Value,
                entry => game.CastleStock.Count(new Good { Name = entry.Name })
            );

    [TestMethod]
    public void AnEmptyingCastleSendsItsGoodsOutInTheOrderOfTheOriginalsEvacuation()
    {
        var scenario = EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == "castle-goods-empty-out");
        var (game, passes, clickAt, which, mode) = Start(scenario);
        // The goods the original's stock lost, in the order they left it: the good of the most stock words that fell at each recorded pass, the first
        // of equal ranks first (the ranks of the original's order are all different).
        var recorded = scenario.Lines.Where(line => line.ContainsKey("pass")).ToList();
        var before = Words(recorded[0]["st"]);
        var expected = new List<int>();
        foreach (var line in recorded.Skip(1))
        {
            var after = Words(line["st"]);
            foreach (var code in before.Keys.OrderByDescending(code => Rank(code)))
            {
                expected.AddRange(Enumerable.Repeat(code, Math.Max(0, before[code] - after[code])));
            }

            before = after;
        }

        var taken = new List<int>();
        var stock = Stock(game);
        for (var pass = 0; pass < passes; pass++)
        {
            if (pass == clickAt)
            {
                Click(game, 15, 5, which, mode);
            }

            game.Tick();
            var now = Stock(game);
            foreach (var code in now.Keys.OrderByDescending(code => Rank(code)))
            {
                taken.AddRange(Enumerable.Repeat(code, Math.Max(0, stock[code] - now[code])));
            }

            stock = now;
        }

        taken
            .Take(expected.Count)
            .Should()
            .Equal(expected, because: "the goods leave the castle in the order of the original's evacuation");
    }

    static int Rank(int code) =>
        TestProgram.Tables().Catalog.Goods.Single(entry => entry.OriginalCode == code).EvacuationRank;

    static Dictionary<int, int> Words(string st)
    {
        var bytes = Convert.FromHexString(st);

        return Enumerable
            .Range(1, 26)
            .ToDictionary(code => code, code => bytes[4 + 2 * code] | bytes[5 + 2 * code] << 8);
    }

    [TestMethod]
    public void AnEmptyingCastleSendsItsSettlersOutToWanderWithTheStatesAndVectorsOfTheOriginal()
    {
        var scenario = EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == "castle-settlers-empty-out");
        var (game, passes, clickAt, which, mode) = Start(scenario);
        var lines = scenario
            .Lines.Where(line => line.ContainsKey("pass"))
            .ToDictionary(line => int.Parse(line["pass"], CultureInfo.InvariantCulture));
        var catalog = TestProgram.Tables().Catalog;

        for (var pass = 0; pass < passes; pass++)
        {
            if (pass == clickAt)
            {
                Click(game, 15, 5, which, mode);
            }

            game.Tick();
            if (!lines.TryGetValue(pass, out var line))
            {
                continue;
            }

            foreach (var (key, value) in line.Where(pair => pair.Key[0] == 's' && pair.Key.Length > 1))
            {
                var fields = SettlerEncoder.Fields(
                    game.Settlers[int.Parse(key[1..], CultureInfo.InvariantCulture)],
                    catalog
                );
                $"{fields.State:X2}.{fields.Mode:X2}.{fields.Target:X4}.{fields.Next:X2}"
                    .Should()
                    .Be(value, because: $"pass {pass}: the settler of the slot {key[1..]}");
            }

            if (line.TryGetValue("leaving", out var leaving))
            {
                game.CastleStock.LeavingCount.Should()
                    .Be(int.Parse(leaving, CultureInfo.InvariantCulture), because: $"pass {pass}");
            }
        }
    }
}
