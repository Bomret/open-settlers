using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.MapView;
using OpenSettlers.Tests.Input;

namespace OpenSettlers.Tests.Panels;

// The stand-in storage panel's model (what the Godot controls show and send) and the stock bar over every storage of player 0. The game is
// ClickDecisionTests.StorageWorld: the castle at 10,10 and an own storehouse at 16,10, both finished.
[TestClass]
public sealed class StoragePanelTests
{
    static StorageItem Storehouse(Game game) => game.Storages.OfPlayer(0).Last();

    [TestMethod]
    [DataRow(StorageSwitch.Goods, SwitchMode.Refuse)]
    [DataRow(StorageSwitch.Goods, SwitchMode.EmptyOut)]
    [DataRow(StorageSwitch.Settlers, SwitchMode.Refuse)]
    [DataRow(StorageSwitch.Settlers, SwitchMode.EmptyOut)]
    public void ASwitchClickSendsTheSwitchCommandForThatStorage(StorageSwitch which, SwitchMode mode)
    {
        var game = ClickDecisionTests.StorageWorld();
        var item = Storehouse(game);
        var house = game.Buildings[item.BuildingSlot];

        game.Enqueue(StoragePanel.Switch(game, item, which, mode));
        game.ApplyCommands();

        (which == StorageSwitch.Goods ? item.GoodsSwitch : item.SettlersSwitch).Should().Be(mode);
        (which == StorageSwitch.Goods ? game.Storages.Of(0).GoodsSwitch : game.Storages.Of(0).SettlersSwitch)
            .Should()
            .Be(SwitchMode.Accept, because: "the castle's switches stay");
        StoragePanel.Switch(game, item, which, mode).Should().Match<Command>(c => c.X == house.X && c.Y == house.Y);
    }

    [TestMethod]
    public void ThePanelListsTheGoodsTheStorageHoldsWithTheirCounts()
    {
        var game = ClickDecisionTests.StorageWorld();
        var item = Storehouse(game);
        item.Add(Good.Log, 3);
        item.Add(Good.Stone, 2);

        StoragePanel.Stock(item).Should().Equal([(Good.Log.Name, 3), (Good.Stone.Name, 2)]);
    }

    [TestMethod]
    public void ThePanelStaysOpenWhileItsStorageStands()
    {
        var game = ClickDecisionTests.StorageWorld();

        StoragePanel.IsOpen(game, Storehouse(game)).Should().BeTrue();
        StoragePanel.IsOpen(game, game.Storages.Of(0)).Should().BeTrue();
    }

    [TestMethod]
    public void ThePanelClosesWhenItsStorageBurns()
    {
        var game = ClickDecisionTests.StorageWorld();
        var item = Storehouse(game);

        game.Buildings[item.BuildingSlot].IsDemolishing = true;

        StoragePanel.IsOpen(game, item).Should().BeFalse();
    }

    [TestMethod]
    public void ThePanelClosesWhenItsStorageIsCaptured()
    {
        var game = ClickDecisionTests.StorageWorld();
        var item = Storehouse(game);

        game.Buildings[item.BuildingSlot].Player = 1;

        StoragePanel.IsOpen(game, item).Should().BeFalse();
    }

    [TestMethod]
    public void ThePanelClosesWhenItsItemIsFreed()
    {
        var game = ClickDecisionTests.StorageWorld();
        var item = Storehouse(game);

        game.Storages.Free(item.Slot);

        StoragePanel.IsOpen(game, item).Should().BeFalse();
    }

    [TestMethod]
    public void TheStockBarSumsTheStockOfEveryStorageOfPlayerZero()
    {
        var game = ClickDecisionTests.StorageWorld();
        var castle = game.Storages.Of(0);
        var expected = CastleReadout.Text(
            castle.Logs + 3,
            castle.Planks,
            castle.Stones + 2,
            [.. castle.FoodCounts.Select((count, index) => count + (index == 0 ? 4 : 0))],
            [],
            (CastleReadout.KnightsIn(game.Settlers), castle.Count(Good.Sword) + 1, castle.Count(Good.Shield))
        );
        var item = Storehouse(game);
        item.Add(Good.Log, 3);
        item.Add(Good.Stone, 2);
        item.Add(Good.Foods[0], 4);
        item.Add(Good.Sword, 1);

        CastleReadout.Bar(game).Should().Be(expected);
    }

    [TestMethod]
    public void TheStockBarSumsAnAddedGoodOverTheStoragesInTheOrderOfTheCatalog()
    {
        var later = new Good { Name = "zeta" };
        var standIn = TestCatalog.StandIn();
        var token = TestCatalog.WithAiToken().Require(TestCatalog.AiToken) with { HandoverCounter = FillCounter.Low };
        var catalog = new ContentCatalog(
            [.. standIn.Goods, token, token with { Name = later.Name, TransportRank = 101 }],
            standIn.Buildings,
            standIn.Jobs
        );
        var game = ClickDecisionTests.StorageWorld(catalog);
        var castle = game.Storages.Of(0);
        castle.Add(later, 2);
        var item = Storehouse(game);
        item.Add(TestCatalog.AiToken, 1);
        item.Add(later, 1);

        CastleReadout
            .Bar(game)
            .Should()
            .EndWith(
                "  ai-token 1  zeta 3",
                because: "an added good sums over the storages and the goods keep the catalog order, not the order the castle holds them in"
            );
    }
}
