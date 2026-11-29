using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// A finished military building asks the castle for knights, a knight leaves the castle, walks to the building, and occupies it
// (docs/rules/military-buildings.md, "How a knight comes to occupy a building"). The world is ConstructionWorld's: the castle at 15,5
// with its flag at 16,6, a road from there to the flag at 18,6, and a building at 17,5 whose flag that is. The tables are made up, so
// no test needs the install; the program's own numbers are compared in KnightWalkTests.
[TestClass]
public sealed class KnightOccupationTests
{
    const int HutX = 17;
    const int HutY = 5;

    static Game World(BuildingType type, bool handOut = true)
    {
        var game = ConstructionWorld.Create(handsOutGoods: handOut);
        Assert.IsTrue(game.PlaceFinishedBuilding(type, HutX, HutY), "the building stands");

        return game;
    }

    static void Until(Game game, System.Func<bool> done, int ticks = 3000)
    {
        for (var tick = 0; tick < ticks && !done(); tick++)
        {
            game.Tick();
        }
    }

    [TestMethod]
    public void AFinishedGuardHutIsOccupiedByAKnightFromTheCastle()
    {
        var game = World(BuildingType.GuardHut);
        var hut = game.Buildings[1];

        Until(game, () => hut.Occupied);

        Assert.AreEqual(1, hut.Knights.Count);
        Assert.IsInstanceOfType<Knight>(game.Settlers[hut.Knights[0]].Job);
    }

    [TestMethod]
    public void TheFirstKnightGrowsTheTerritoryAndTheTypesAskForTheirOwnNumberOfKnights()
    {
        foreach (
            var (type, wanted) in new[]
            {
                (BuildingType.GuardHut, 1),
                (BuildingType.Watchtower, 2),
                (BuildingType.LargeCastle, 3),
            }
        )
        {
            var game = World(type);
            var castleNodes = game.OwnedNodes(0);

            Until(game, () => game.Buildings[1].Knights.Count == wanted);
            ConstructionWorld.Run(game, 600);

            Assert.AreEqual(wanted, game.Buildings[1].Knights.Count, type.Name);
            Assert.AreEqual(0, game.Buildings[1].KnightsComing, type.Name);

            // The guard hut's claim lies within the castle's at this node, so only the larger types add nodes.
            Assert.AreEqual(type != BuildingType.GuardHut, game.OwnedNodes(0) > castleNodes, type.Name);
        }
    }

    [TestMethod]
    public void WithNoKnightInTheCastleTheBuildingWaitsAndAsksAgainAndASupplyKnightFillsTheRequest()
    {
        var game = ConstructionWorld.Create(
            handsOutGoods: true,
            castleSettlers: ConstructionWorld.CastleJobsWithout(new Knight(0))
        );
        while (game.CastleStock.Take(Good.Sword)) { }
        Assert.IsTrue(game.PlaceFinishedBuilding(BuildingType.GuardHut, HutX, HutY));
        var hut = game.Buildings[1];

        ConstructionWorld.Run(game, 600);
        Assert.IsFalse(hut.Occupied, "no knight and no sword: the building waits");
        Assert.AreEqual(0, hut.KnightsComing);

        game.CastleStock.Add(Good.Sword);
        game.CastleStock.Add(Good.Shield);
        Until(game, () => hut.Occupied, 4000);

        Assert.IsTrue(hut.Occupied, "the request asked again and a settler became its knight");
    }

    [TestMethod]
    public void AKnightTheSettlerSupplyMadeInTheCastleWalksToTheBuildingAndOccupiesIt()
    {
        // The castle starts with no knight and no settler without a job: the supply makes both over time, and a knight where one is owed
        // and the stock holds a sword and a shield (0x428a75, docs/rules/new-settlers.md).
        var game = ConstructionWorld.Create(
            handsOutGoods: true,
            settlerSupply: true,
            settlerRate: 40,
            castleSettlers: ConstructionWorld.CastleJobsWithout(new Jobless(), new Knight(0))
        );
        Assert.IsTrue(game.PlaceFinishedBuilding(BuildingType.GuardHut, HutX, HutY));
        var hut = game.Buildings[1];

        Until(game, () => hut.RequestFailed, 600);
        Assert.IsTrue(hut.RequestFailed, "no knight in the castle: the request failed");
        Assert.AreEqual(0, hut.KnightsComing);
        Assert.AreEqual(0, ConstructionWorld.OfJob(game, new Knight(0)).Length);

        Until(game, () => ConstructionWorld.OfJob(game, new Knight(0)).Length > 0, 20000);
        var made = ConstructionWorld.OfJob(game, new Knight(0)).Single();
        var madeSlot = game.Settlers.ToList().IndexOf(made);
        Assert.IsGreaterThan(
            0,
            madeSlot,
            "the supply made a knight in the castle, with settlers without a job beside it"
        );

        Until(game, () => hut.Occupied, 4000);

        Assert.AreEqual(
            madeSlot,
            hut.Knights.Single(),
            "the waiting knight the supply made came, and no settler without a job was made one"
        );
    }

    [TestMethod]
    public void TheKnightsStepsCarryTheCauseOfTheBuildingsPlacementAsAWorkersDo()
    {
        var game = World(BuildingType.GuardHut);
        var hut = game.Buildings[1];
        var hutId = game.History.BuildingId(1);

        Until(game, () => hut.Occupied);

        var knight = game.History.SettlerId(hut.Knights.Single());
        var events = game.History.EventsOf(knight);
        var request = events.Single(e => e.Type == EventType.KnightRequested);
        Assert.AreEqual($"placed {hutId}", request.Cause.ToString());
        var steps = events.Where(e => e.Type == EventType.Stepped).ToList();
        Assert.IsNotEmpty(steps);
        Assert.IsTrue(
            steps.All(e => e.Cause.Equals(request.Cause)),
            "every step of the walk carries the request's cause"
        );
    }
}
