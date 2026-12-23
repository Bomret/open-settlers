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
        game.PlaceFinishedBuilding(type, HutX, HutY).Should().BeTrue(because: "the building stands");

        return game;
    }

    static readonly BuildingType Outpost = ConstructionTables.Outpost;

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

        hut.Knights.Count.Should().Be(1);
        game.Settlers[hut.Knights[0]].Job.Should().BeAssignableTo<Knight>();
    }

    // 0x43d6e9 compares the type byte with the guard hut's and the watchtower's and gives every other military type state 0x48.
    [TestMethod]
    public void AKnightThatEntersAnAddedMilitaryTypeTakesTheLargeCastlesPost()
    {
        var game = ConstructionWorld.Create(
            ConstructionTables.WithOutpost(ConstructionTables.Tables()),
            handsOutGoods: true
        );
        game.PlaceFinishedBuilding(Outpost, HutX, HutY).Should().BeTrue(because: "the outpost stands");
        var outpost = game.Buildings[1];

        Until(game, () => outpost.Occupied);

        var inside = game.Settlers[outpost.Knights[0]].Activity.Should().BeOfType<KnightInside>().Subject;
        (inside.Post, inside.Code).Should().Be((KnightPost.LargeCastle, 0x48));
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

            game.Buildings[1].Knights.Count.Should().Be(wanted, because: type.Name);
            game.Buildings[1].KnightsComing.Should().Be(0, because: type.Name);

            // The guard hut's claim lies within the castle's at this node, so only the larger types add nodes.
            (game.OwnedNodes(0) > castleNodes)
                .Should()
                .Be(type != BuildingType.GuardHut, because: type.Name);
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
        game.PlaceFinishedBuilding(BuildingType.GuardHut, HutX, HutY).Should().BeTrue();
        var hut = game.Buildings[1];

        ConstructionWorld.Run(game, 600);
        hut.Occupied.Should().BeFalse(because: "no knight and no sword: the building waits");
        hut.KnightsComing.Should().Be(0);

        game.CastleStock.Add(Good.Sword);
        game.CastleStock.Add(Good.Shield);
        Until(game, () => hut.Occupied, 4000);

        hut.Occupied.Should().BeTrue(because: "the request asked again and a settler became its knight");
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
        game.PlaceFinishedBuilding(BuildingType.GuardHut, HutX, HutY).Should().BeTrue();
        var hut = game.Buildings[1];

        Until(game, () => hut.RequestFailed, 600);
        hut.RequestFailed.Should().BeTrue(because: "no knight in the castle: the request failed");
        hut.KnightsComing.Should().Be(0);
        ConstructionWorld.OfJob(game, new Knight(0)).Length.Should().Be(0);

        Until(game, () => ConstructionWorld.OfJob(game, new Knight(0)).Length > 0, 20000);
        var made = ConstructionWorld.OfJob(game, new Knight(0)).Single();
        var madeSlot = game.Settlers.ToList().IndexOf(made);
        madeSlot
            .Should()
            .BeGreaterThan(0, because: "the supply made a knight in the castle, with settlers without a job beside it");

        Until(game, () => hut.Occupied, 4000);

        hut.Knights.Single()
            .Should()
            .Be(
                madeSlot,
                because: "the waiting knight the supply made came, and no settler without a job was made one"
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
        request.Cause.ToString().Should().Be($"placed {hutId}");
        var steps = events.Where(e => e.Type == EventType.Stepped).ToList();
        steps.Should().NotBeEmpty();
        steps
            .All(e => e.Cause.Equals(request.Cause))
            .Should()
            .BeTrue(because: "every step of the walk carries the request's cause");
    }

    // The castle's handler (0x42e7e0) makes a defender of a waiting settler without a job where the stock holds a sword and a shield, and
    // takes the settler off the item's count of settlers without a job along with the weapons (docs/rules/new-settlers.md, "Departures").
    // ConstructionWorld's two roads take two of the three settlers without a job the castle holds.
    [TestMethod]
    public void ADefenderMadeOfASettlerWithoutAJobTakesItOffTheItemsCountOfThem()
    {
        var game = ConstructionWorld.Create(
            handsOutGoods: true,
            castleSettlers:
            [
                new Jobless(),
                new Jobless(),
                new Jobless(),
                .. ConstructionWorld.CastleJobsWithout(new Jobless(), new Knight(0)),
            ]
        );
        ConstructionWorld.Run(game, 300);
        game.CastleStock.Add(Good.Sword);
        game.CastleStock.Add(Good.Shield);
        var castle = game.Buildings[0];
        var swords = game.CastleStock.Count(Good.Sword);
        var before = game.CastleStock.JoblessCount;
        game.CastleStock.Waiting(new Jobless())
            .Should()
            .NotBe(0, because: "a settler without a job waits in the castle");
        game.Players.Military[0].TrySet(MilitarySetting.CastleDefenders, 1).Should().BeTrue();

        Until(game, () => castle.Knights.Count == 1, 2000);

        castle
            .Knights.Should()
            .HaveCount(1, because: "the handler made the one wanted defender of the settler without a job");
        game.CastleStock.Count(Good.Sword).Should().Be(swords - 1);
        game.CastleStock.JoblessCount.Should().Be((ushort)(before - 1), because: "the settler is a knight now");
    }
}
