using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Testing;

namespace OpenSettlers.Tests.Buildings;

// The boat builder (docs/rules/boat-builder.md) on made-up tables, in ConstructionWorld's world: the castle at 15,5 with its flag at 16,6
// and a road from there to the flag at 18,6, the flag of a building at 17,5. The original's own run is in ConstructionBuilderTests.
[TestClass]
public sealed class BoatBuilderTests
{
    const int HutX = 17;
    const int HutY = 5;

    static readonly Job Worker = new BoatBuilder();
    static readonly Good Tool = ConstructionTables.BoatBuilderTool;

    [TestMethod]
    public void ThePlaceCommandPlacesItsSiteAndRefusesATakenNodeWithNoChange()
    {
        var game = ConstructionWorld.Create();
        BuildingPlacement.Types.Should().Contain(BuildingType.BoatBuilder);

        ConstructionWorld.Site(game, BuildingType.BoatBuilder, HutX, HutY);

        var site = game.Buildings[1];
        site.Type.Should().Be(BuildingType.BoatBuilder);
        site.Constructing.Should().BeTrue();
        (site.Site?.Planks).Should().Be(3);
        (site.Site?.Stones).Should().Be(0);

        var twin = ConstructionWorld.Create();
        ConstructionWorld.Site(twin, BuildingType.BoatBuilder, HutX, HutY);
        ConstructionWorld.Site(game, BuildingType.BoatBuilder, HutX, HutY);
        twin.Tick();

        game.Buildings.Count.Should().Be(2, because: "the node is taken");
        game.Digest().Should().Be(twin.Digest(), because: "the refused command changes nothing");
    }

    [TestMethod]
    public void AWaitingBoatBuilderTakesTheHouseAndNoToolLeavesTheStock()
    {
        var game = ConstructionWorld.Create(castleSettlers: [new BoatBuilder()]);
        game.CastleStock.Add(Tool);
        var tools = game.CastleStock.Count(Tool);
        game.PlaceFinishedBuilding(BuildingType.BoatBuilder, HutX, HutY).Should().BeTrue();

        ConstructionWorld.Run(game, 600);

        game.CastleStock.Count(Tool).Should().Be(tools);
        game.Settlers[game.Buildings[1].Worker!.Value].Job.Should().Be(Worker);
        game.Buildings[1].WorkerInside.Should().BeTrue();
    }

    [TestMethod]
    public void ElseASettlerWithoutAJobTakesTheHammerAndWaitsInTheHouse()
    {
        var game = ConstructionWorld.Create();
        game.CastleStock.Add(Tool);
        var tools = game.CastleStock.Count(Tool);
        game.PlaceFinishedBuilding(BuildingType.BoatBuilder, HutX, HutY).Should().BeTrue();

        ConstructionWorld.Run(game, 600);

        game.CastleStock.Count(Tool).Should().Be(tools - 1);
        var worker = ConstructionWorld.OfJob(game, Worker).Single();
        worker.Activity.Should().BeOfType<MakesBoats>();
        worker.Activity.IsDrawn.Should().BeFalse(because: "he waits inside");
        var request = game.Flags[game.Buildings[1].Flag].RequestOf(RequestWord.First);
        request.Asks.Should().Be(ConstructionTables.PlankClass);
        request
            .Rank.Should()
            .Be(
                game.SettingsOf(0).Rank(DistributionSetting.BoatBuilderPlanks),
                because: "an empty house asks with the player's start rank"
            );
    }

    [TestMethod]
    public void WithNoHammerItAsksAgainAfterTheRetryScan()
    {
        var game = ConstructionWorld.Create();
        while (game.CastleStock.Take(Tool)) { }

        game.PlaceFinishedBuilding(BuildingType.BoatBuilder, HutX, HutY).Should().BeTrue();
        var failed = false;
        for (var tick = 0; tick < 200; tick++)
        {
            game.Tick();
            failed |= game.Buildings[1].RequestFailed;
        }

        failed.Should().BeTrue();
        ConstructionWorld.OfJob(game, Worker).Should().BeEmpty();
        game.CastleStock.Add(Tool);

        ConstructionWorld.Run(game, 100);

        ConstructionWorld.OfJob(game, Worker).Should().HaveCount(1);
    }

    [TestMethod]
    public void ALayoutStandsAFinishedBoatBuilderWithItsWorker()
    {
        var game = Applied("boat-builder", 13, 10, out var refusal);

        refusal.Should().BeNull();
        game.Buildings[1].Type.Should().Be(BuildingType.BoatBuilder);
        game.Buildings[1].WorkerInside.Should().BeTrue();
        var worker = game.Settlers[game.Buildings[1].Worker!.Value];
        worker.Job.Should().Be(Worker);
        (((int, int))((worker.X, worker.Y))).Should().Be((13, 10));
    }

    [TestMethod]
    public void ALayoutsBoatBuilderOnATakenNodeIsRefusedNamingTheEntryWithNoBuilding()
    {
        var game = Applied("boat-builder", 10, 10, out var refusal);

        refusal.Should().StartWith("test.jsonc: buildings[0]: ");
        game.Buildings.Should().HaveCount(1);
        ConstructionWorld.OfJob(game, Worker).Should().BeEmpty();
    }

    [TestMethod]
    public void ALayoutsBoatBuilderIsRefusedByASetWithoutTheType()
    {
        var tables = ConstructionTables.Tables();
        var without = new ContentCatalog(
            tables.Catalog.Goods,
            tables.Catalog.Buildings.Where(entry => entry.Name != BuildingType.BoatBuilder.Name),
            tables.Catalog.Jobs
        );

        var game = Applied("boat-builder", 13, 10, out var refusal, tables.WithCatalog(without));

        refusal.Should().StartWith("test.jsonc: buildings[0]: the building type").And.Contain("boat-builder");
        refusal.Should().Contain("is no stable name");
        game.Buildings.Should().HaveCount(1);
    }

    static Game Applied(string type, int x, int y, out string? refusal, RuleTables? tables = null)
    {
        var read = Layout.Read(
            LayoutText.Text(
                extra: "\n\"castle\": {\"x\": 10, \"y\": 10, \"stock\": {\""
                    + Tool.Name
                    + "\": 1}},\n\"flags\": [{\"x\": 14, \"y\": 11}],\n"
                    + "\"roads\": [{\"x\": 11, \"y\": 11, \"directions\": [0, 0, 0]}],\n"
                    + $"\"buildings\": [{{\"type\": \"{type}\", \"x\": {x}, \"y\": {y}}}],"
            ),
            "test.jsonc"
        );
        read.Problems.Should().BeEmpty();
        var layout = read.Layout!;
        var game = GameFactory.Create(tables ?? ConstructionTables.Tables(), layout.BuildMap(), setup: layout.Setup);
        refusal = layout.Apply(game);

        return game;
    }
}
