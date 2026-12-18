using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// A storehouse from its site to its keeper, on made-up tables with the castle's hand-out on (docs/rules/storehouse.md): the site at 14,8
// with its flag at 15,9 (slot 4), which a road joins to the castle's flag. The needs, 3 planks and 2 stones, and their order are made-up
// values here. The values of the original's handler are in the recordings of storehouse-stands.txt.
[TestClass]
public sealed class StorehouseTests
{
    const int SiteX = 14;
    const int SiteY = 8;
    const int Planks = 3;
    const int Stones = 2;

    static Game World(bool site = true, int slots = int.MaxValue)
    {
        var needs = ConstructionTables.Needs();
        needs[2 * TestCatalog.CodeOf(BuildingType.Storehouse)] = Planks;
        needs[2 * TestCatalog.CodeOf(BuildingType.Storehouse) + 1] = Stones;
        var order = ConstructionTables.MaterialOrder();
        order[TestCatalog.CodeOf(BuildingType.Storehouse)] = 0x000c;
        var game = ConstructionWorld.Create(
            ConstructionTables.Tables(needs: needs, materialOrder: order),
            handsOutGoods: true
        );
        game.Storages.Limit = slots;
        game.CastleStock.Add(ConstructionTables.DiggerTool);
        for (var count = 0; count < 5; count++)
        {
            game.CastleStock.Add(Good.Plank);
            game.CastleStock.Add(Good.Stone);
        }

        ConstructionWorld.Do(game, CommandKind.PlaceFlag, 15, 9);
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]);
        if (site)
        {
            ConstructionWorld.Site(game, BuildingType.Storehouse, SiteX, SiteY);
        }

        return game;
    }

    static Building Storehouse(Game game) => game.Buildings.Single(b => b.Type == BuildingType.Storehouse);

    static void RunUntil(Game game, System.Func<bool> done, int limit = 60000)
    {
        for (var tick = 0; tick < limit && !done(); tick++)
        {
            game.Tick();
        }

        var site = game.Buildings.FirstOrDefault(b => b.Type == BuildingType.Storehouse);
        done()
            .Should()
            .BeTrue(
                because: $"the run reached the state the test waits for: items {game.Storages.Count}, constructing {site?.Constructing}, "
                    + $"progress {site?.Progress}, inside {site?.WorkerInside}, onTheWay {site?.WorkerOnTheWay}, atWork {site?.AtWork}, planksLeft {site?.Site?.Planks}, stonesLeft {site?.Site?.Stones}, fill {site?.FillLow}, "
                    + $"castle planks {game.CastleStock.Planks} stones {game.CastleStock.Stones}, tick {game.TickCount}"
            );
    }

    [TestMethod]
    public void AStorehouseSiteIsBuiltFromPlanksAndStonesThenItsKeeperArrivesAndItBecomesAStorage()
    {
        var game = World();
        var building = Storehouse(game);
        var planks = game.CastleStock.Planks;
        var stones = game.CastleStock.Stones;

        RunUntil(game, () => game.Flags[building.Flag].IsStorage);

        building.Constructing.Should().BeFalse(because: "the storehouse is built");
        game.CastleStock.Planks.Should().Be(planks - Planks, because: "the site took its planks");
        game.CastleStock.Stones.Should().Be(stones - Stones, because: "and its stones");
        var item = game.Storages[1];
        item.Player.Should().Be(0);
        item.BuildingSlot.Should().Be(1, because: "the item holds the building's slot");
        item.FlagSlot.Should().Be(building.Flag, because: "and the flag's");
        var keeper = game.Settlers[building.Worker];
        keeper.Job.Should().Be(new CastleSettler(), because: "the keeper becomes the storage's goods settler");
        keeper.Activity.Should().BeOfType<BuiltCastle>(because: "in the state 12");
        keeper.Timer.Should().Be(0x3f);
        building.WorkerInside.Should().BeTrue();
    }
}
