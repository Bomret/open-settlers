using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The second way of the worker request (Building_RequestWorker, 0x42be63, docs/rules/construction.md): where no settler of the job waits
// in the castle, a settler without a job takes the job and the tool the job needs from the stock; with neither at hand the building's
// request-failed bit is set and the retry scan clears it. Made-up tables: the forester's worker is job 8 with the tool good 17, a job the
// castle has no settler of. The original's own run is in ConstructionBuilderTests.
[TestClass]
public sealed class WorkerRequestTests
{
    static readonly Job ForesterJob = Job.Of(8);
    static readonly Good Tool = ConstructionTables.ForesterTool;

    static Building PlaceForester(Game game)
    {
        game.PlaceFinishedBuilding(BuildingType.Forester, 17, 5).Should().BeTrue();

        return game.Buildings[1];
    }

    [TestMethod]
    public void AJoblessSettlerTakesTheJobAndTheToolWhereNoSettlerOfTheJobWaits()
    {
        var game = ConstructionWorld.Create();
        game.CastleStock.Add(Tool);
        var tools = game.CastleStock.Count(Tool);
        var forester = PlaceForester(game);

        ConstructionWorld.Run(game, 100);

        var worker = ConstructionWorld.OfJob(game, ForesterJob).Single();
        (forester.WorkerOnTheWay || forester.WorkerInside)
            .Should()
            .BeTrue(because: "the forester's hut has its worker coming");
        game.CastleStock.Count(Tool).Should().Be(tools - 1, because: "the tool left the stock");
        (worker.Activity is WaitsInCastle).Should().BeFalse(because: "the settler left the castle");
    }

    [TestMethod]
    public void AJobWhoseSettlerWaitsInTheCastleTakesNoToolAndNoJoblessSettler()
    {
        var game = ConstructionWorld.Create();
        // The roads' carriers have taken their settlers without a job by now.
        ConstructionWorld.Run(game, 100);
        var tools = game.CastleStock.Count(Tool);
        var jobless = ConstructionWorld.OfJob(game, new Jobless()).Length;
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, 17, 5).Should().BeTrue();

        ConstructionWorld.Run(game, 600);

        game.CastleStock.Count(Tool).Should().Be(tools);
        ConstructionWorld.OfJob(game, new Jobless()).Length.Should().Be(jobless);
        game.Settlers[game.Buildings[1].Worker].Job.Should().Be(new Woodcutter());
    }

    [TestMethod]
    public void WithNoToolInTheStockTheBuildingWaitsAndAsksAgainOnceTheToolIsThere()
    {
        var game = ConstructionWorld.Create();
        while (game.CastleStock.Take(Tool)) { }

        var forester = PlaceForester(game);
        var failed = false;
        for (var tick = 0; tick < 200; tick++)
        {
            game.Tick();
            failed |= forester.RequestFailed;
        }

        failed.Should().BeTrue(because: "the request found no tool and set the request-failed bit");
        ConstructionWorld.OfJob(game, ForesterJob).Should().BeEmpty(because: "no settler took the job");
        game.CastleStock.Add(Tool);

        ConstructionWorld.Run(game, 100);

        ConstructionWorld.OfJob(game, ForesterJob).Should().HaveCount(1);
        game.CastleStock.Count(Tool).Should().Be(0);
    }

    [TestMethod]
    public void WithNoJoblessSettlerTheBuildingWaitsAndTheGameGoesOn()
    {
        // The castle holds no settler without a job: its castle command names its settlers without them.
        var game = ConstructionWorld.Create(castleSettlers: ConstructionWorld.CastleJobsWithout(new Jobless()));
        game.CastleStock.Add(Tool);
        var forester = PlaceForester(game);
        var failed = false;

        for (var tick = 0; tick < 200; tick++)
        {
            game.Tick();
            failed |= forester.RequestFailed;
        }

        failed.Should().BeTrue();
        ConstructionWorld.OfJob(game, ForesterJob).Should().BeEmpty();
    }
}
