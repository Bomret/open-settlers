using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Storage;

// The command that sets a storage's switch (CommandKind.SetSwitch; docs/rules/storehouse.md, "The switches"). The tables are made up. The flat map holds
// a finished storehouse for each player, the first at 21,5 with its flag at 22,6 (the keeper is left out: the item is anchored by hand), and
// the castle of player 0 at 15,5.
[TestClass]
public sealed class StorageSwitchCommandTests
{
    // The nodes of the storehouses, one for each player given.
    static readonly (int X, int Y)[] Spots = [(21, 5), (21, 9), (17, 9), (13, 9)];

    // A game with the castle and, for each player given, a storehouse at its spot with its item anchored to its flag at x+1,6.
    static (Game Game, StorageItem[] Items, Building[] Houses) World(params int[] players)
    {
        var game = GameBench.Create(
            ConstructionTables.Tables(stepTime: 100),
            GameBench.Flat(),
            setup: new GameStart { Players = [.. Enumerable.Range(0, 4).Select(p => new PlayerSetup { Player = p })] }
        );
        GameBench.Apply(game, CommandKind.PlaceCastle, 15, 5).Should().BeTrue();
        var items = new StorageItem[players.Length];
        var houses = new Building[players.Length];
        for (var index = 0; index < players.Length; index++)
        {
            var (x, y) = Spots[index];
            game.PlaceFinishedBuilding(BuildingType.Storehouse, x, y).Should().BeTrue();
            houses[index] = game.Buildings[game.Buildings.Count - 1];
            // The territory of the made-up game is player 0's alone: the owner is set on the building, as the placement of a second party's would.
            houses[index].Player = players[index];
            items[index] = game.Storages.Allocate(players[index]);
            items[index].Anchor(game.Buildings.Count - 1, houses[index].Flag);
            game.Flags[houses[index].Flag].IsStorage = true;
        }

        return (game, items, houses);
    }

    static bool Set(Game game, int player, int x, int y, StorageSwitch which, SwitchMode mode)
    {
        var revision = game.Revision;
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = player,
                Kind = CommandKind.SetSwitch,
                X = x,
                Y = y,
                Switch = which,
                Mode = mode,
            }
        );
        game.ApplyCommands();

        return game.Revision > revision;
    }

    [TestMethod]
    [DataRow(StorageSwitch.Goods, SwitchMode.Accept)]
    [DataRow(StorageSwitch.Goods, SwitchMode.Refuse)]
    [DataRow(StorageSwitch.Goods, SwitchMode.EmptyOut)]
    [DataRow(StorageSwitch.Settlers, SwitchMode.Accept)]
    [DataRow(StorageSwitch.Settlers, SwitchMode.Refuse)]
    [DataRow(StorageSwitch.Settlers, SwitchMode.EmptyOut)]
    public void TheCommandSetsTheSwitchOfTheItemAndTheMarkOfItsFlag(StorageSwitch which, SwitchMode mode)
    {
        var (game, items, houses) = World(0);
        // The other setting first, so that accept is a change too.
        Set(game, 0, 21, 5, which, SwitchMode.Refuse);

        Set(game, 0, 21, 5, which, mode).Should().BeTrue();

        var flag = game.Flags[houses[0].Flag];
        (which == StorageSwitch.Goods ? items[0].GoodsSwitch : items[0].SettlersSwitch).Should().Be(mode);
        (which == StorageSwitch.Goods ? flag.AcceptsGoods : flag.AcceptsSettlers)
            .Should()
            .Be(mode == SwitchMode.Accept);
        (which == StorageSwitch.Goods ? flag.AcceptsSettlers : flag.AcceptsGoods).Should().BeTrue();
        items[0].BarsNewSettlers.Should().Be(which == StorageSwitch.Settlers && mode != SwitchMode.Accept);
    }

    [TestMethod]
    public void TwoDifferentSwitchesOfOneStorageGivenForOneTickBothApply()
    {
        var (game, items, _) = World(0);
        Command Switch(StorageSwitch which, SwitchMode mode) =>
            new()
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.SetSwitch,
                X = 21,
                Y = 5,
                Switch = which,
                Mode = mode,
            };

        game.Enqueue(Switch(StorageSwitch.Settlers, SwitchMode.EmptyOut));
        game.Enqueue(Switch(StorageSwitch.Goods, SwitchMode.Refuse));
        game.ApplyCommands();

        (items[0].SettlersSwitch, items[0].GoodsSwitch).Should().Be((SwitchMode.EmptyOut, SwitchMode.Refuse));
    }

    [TestMethod]
    [DataRow(SwitchMode.Accept, false)]
    [DataRow(SwitchMode.Refuse, true)]
    [DataRow(SwitchMode.EmptyOut, true)]
    public void AGoodsSwitchThatStopsAcceptingTakesTheGoodsBoundForTheStorageOutOfEveryStoragesSlots(
        SwitchMode mode,
        bool released
    )
    {
        var (game, items, houses) = World(0, 0);
        var own = new OutstandingSlot { Good = Good.Plank, Destination = houses[0].Flag };
        var other = new OutstandingSlot { Good = Good.Stone, Destination = houses[1].Flag };
        (items[0].FirstOutstanding, items[0].SecondOutstanding) = (other, own);
        items[1].FirstOutstanding = own;
        // The other setting first, so that accept is a change too; it releases, so the slots are filled again.
        if (mode == SwitchMode.Accept)
        {
            Set(game, 0, 21, 5, StorageSwitch.Goods, SwitchMode.Refuse).Should().BeTrue();
            items[0].SecondOutstanding = own;
            items[1].FirstOutstanding = own;
        }

        Set(game, 0, 21, 5, StorageSwitch.Goods, mode).Should().BeTrue();

        items[0].FirstOutstanding.Should().Be(other, because: "a good bound for another flag stays");
        items[0].SecondOutstanding.IsFree.Should().Be(released);
        items[1].FirstOutstanding.IsFree.Should().Be(released);
    }

    [TestMethod]
    public void ACommandForAnotherPlayersStorageChangesNothing()
    {
        var (game, items, houses) = World(0);

        Set(game, 1, 21, 5, StorageSwitch.Goods, SwitchMode.Refuse).Should().BeFalse();

        items[0].GoodsSwitch.Should().Be(SwitchMode.Accept);
        game.Flags[houses[0].Flag].AcceptsGoods.Should().BeTrue();
    }

    [TestMethod]
    public void ACommandForABuildingThatIsNoStorageChangesNothing()
    {
        var (game, _, _) = World(0);
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, 19, 5).Should().BeTrue();

        Set(game, 0, 19, 5, StorageSwitch.Goods, SwitchMode.Refuse).Should().BeFalse();
    }

    [TestMethod]
    public void ACommandForANodeWithNoBuildingOrWithoutASwitchOrSettingChangesNothing()
    {
        var (game, items, _) = World(0);

        Set(game, 0, 25, 9, StorageSwitch.Goods, SwitchMode.Refuse).Should().BeFalse();
        var revision = game.Revision;
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.SetSwitch,
                X = 21,
                Y = 5,
            }
        );
        game.ApplyCommands();

        game.Revision.Should().Be(revision);
        items[0].GoodsSwitch.Should().Be(SwitchMode.Accept);
    }

    // INV-0020: four players on mirrored ground (castles 32 columns and rows apart on the flat map of the size the other mirror tests use, each with a
    // finished storehouse 6 columns east of its castle) take the same command to the same change.
    [TestMethod]
    public void TheSameCommandChangesTheStorageOfEachPlayerTheSame()
    {
        var castles = new (int X, int Y)[] { (8, 16), (40, 16), (8, 48), (40, 48) };
        var game = GameBench.Create(
            ConstructionTables.Tables(stepTime: 100),
            GameBench.Flat(MapSize.Offered[2]),
            setup: new GameStart { Players = [.. Enumerable.Range(0, 4).Select(p => new PlayerSetup { Player = p })] }
        );
        var items = new StorageItem[4];
        var houses = new Building[4];
        for (var player = 0; player < 4; player++)
        {
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = player,
                    Kind = CommandKind.PlaceCastle,
                    X = castles[player].X,
                    Y = castles[player].Y,
                }
            );
        }

        game.ApplyCommands();
        for (var player = 0; player < 4; player++)
        {
            game.PlaceFinishedBuilding(BuildingType.Storehouse, castles[player].X + 6, castles[player].Y, player)
                .Should()
                .BeTrue();
            houses[player] = game.Buildings[game.Buildings.Count - 1];
            items[player] = game.Storages.Allocate(player);
            items[player].Anchor(game.Buildings.Count - 1, houses[player].Flag);
            game.Flags[houses[player].Flag].IsStorage = true;
        }

        for (var player = 0; player < 4; player++)
        {
            Set(game, player, castles[player].X + 6, castles[player].Y, StorageSwitch.Settlers, SwitchMode.EmptyOut)
                .Should()
                .BeTrue();
        }

        items.Select(item => item.SettlersSwitch).Should().OnlyContain(mode => mode == SwitchMode.EmptyOut);
        houses.Select(house => game.Flags[house.Flag].AcceptsSettlers).Should().OnlyContain(accepts => !accepts);
    }

    [TestMethod]
    public void ARefusingOrEmptyingSettlersSwitchTurnsTheSettlersOnTheirWayToTheFlagBackToTheChoiceOfAStorage()
    {
        var (game, _, houses) = World(0);
        var slot = ((SettlerTable)game.Settlers).Add(
            new Settler(
                new Woodcutter(),
                0,
                15,
                5,
                0,
                new Leaving { Errand = new ToStorage { Target = houses[0].Flag } }
            )
        );

        Set(game, 0, 21, 5, StorageSwitch.Settlers, SwitchMode.Refuse).Should().BeTrue();

        game.Settlers[slot].Activity.GoingTo.Should().Be(new ToStorage());
    }

    [TestMethod]
    public void ARefusingGoodsSwitchLeavesTheSettlersOnTheirWay()
    {
        var (game, _, houses) = World(0);
        var activity = new Leaving { Errand = new ToStorage { Target = houses[0].Flag } };
        var slot = ((SettlerTable)game.Settlers).Add(new Settler(new Woodcutter(), 0, 15, 5, 0, activity));

        Set(game, 0, 21, 5, StorageSwitch.Goods, SwitchMode.Refuse).Should().BeTrue();

        game.Settlers[slot].Activity.GoingTo.Should().Be(new ToStorage { Target = houses[0].Flag });
    }

    // The flag of the castle, a flag the good of the storehouse's errand lies on.
    static int CastleFlag(Game game) => game.Buildings[0].Flag;

    [TestMethod]
    [DataRow(SwitchMode.Refuse)]
    [DataRow(SwitchMode.EmptyOut)]
    public void ARefusingOrEmptyingGoodsSwitchTakesTheStorageAsDestinationFromTheGoodsOnTheirWayToIt(SwitchMode mode)
    {
        var (game, _, houses) = World(0);
        var lying = game.Flags[CastleFlag(game)].Places[2];
        lying.Lay(Good.Log, houses[0].Flag, 0);
        var carrier = ((SettlerTable)game.Settlers).Add(
            new Settler(
                new Carrier(),
                0,
                15,
                5,
                0,
                new WalksRoad
                {
                    Load = new Load { Good = Good.Plank, Destination = houses[0].Flag },
                    Heading = Heading.Facing(3),
                }
            )
        );

        Set(game, 0, 21, 5, StorageSwitch.Goods, mode).Should().BeTrue();

        lying
            .Destination.Should()
            .BeNull(because: "0x4311e6 takes the flag away from the good, so it picks a storage again");
        lying.Way.Should().BeNull();
        game.Flags[CastleFlag(game)].NeedsGoodsTurn.Should().BeTrue();
        ((WalksRoad)game.Settlers[carrier].Activity).Load!.Value.Destination.Should().BeNull();
    }

    [TestMethod]
    public void AnAcceptingGoodsSwitchLeavesTheGoodsOnTheirWayToTheStorage()
    {
        var (game, _, houses) = World(0);
        var lying = game.Flags[CastleFlag(game)].Places[2];
        lying.Lay(Good.Log, houses[0].Flag, null);

        Set(game, 0, 21, 5, StorageSwitch.Goods, SwitchMode.Accept).Should().BeTrue();

        lying.Destination.Should().Be(houses[0].Flag);
    }

    [TestMethod]
    public void ARefusingSettlersSwitchLeavesTheGoodsOnTheirWayToTheStorage()
    {
        var (game, _, houses) = World(0);
        var lying = game.Flags[CastleFlag(game)].Places[2];
        lying.Lay(Good.Log, houses[0].Flag, null);

        Set(game, 0, 21, 5, StorageSwitch.Settlers, SwitchMode.Refuse).Should().BeTrue();

        lying.Destination.Should().Be(houses[0].Flag);
    }
}
