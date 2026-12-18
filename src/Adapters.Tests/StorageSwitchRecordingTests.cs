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
// byte +0x44 bit 7 is the goods mark, and +0x42 bit 7 the settlers mark (bit 6 stays the storage mark).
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
}
