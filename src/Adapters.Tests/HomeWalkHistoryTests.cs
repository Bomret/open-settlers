using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The events of the walk home (ADR 0011): the claim of the node, the search, the arrival, and the entry into the castle, on the
// game of HomeWalkTests with a settler sent home as the teardown of a building sends it (state 0x1c). The settler carries no command
// cause here: the carry of the razed cause along the walk is in the class of the same name in src/Application.Tests, on made-up
// tables, since the carry is set through the history's members internal to the application.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class HomeWalkHistoryTests
{
    const int Sent = 12;

    static Game SentHome()
    {
        MapSize.TryFromValue(1, out var size, out _);
        var map = MapGenerator.Generate(
            TestProgram.Tables(),
            new MapSeed
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x9ABC,
            },
            size!
        );
        var game = GameFactory.Create(TestProgram.Tables(), map, 0);
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 18,
                Y = 20,
            }
        );
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 16,
                Y = 20,
            }
        );
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = 19,
                Y = 21,
                Directions = [3, 4, 3],
            }
        );
        for (var pass = 0; pass < 5; pass++)
        {
            game.Tick();
        }

        game.Settlers[Sent].Activity = new ClaimsHomeNode();
        for (var pass = 0; pass < 400 && game.Settlers[Sent].Activity is not WaitsInCastle; pass++)
        {
            game.Tick();
        }

        game.Settlers[Sent].Activity.Should().BeAssignableTo<WaitsInCastle>(because: "the settler is home");

        return game;
    }

    static ThingEvent[] Walk(Game game) =>
        [.. game.History.EventsOf(game.History.SettlerId(Sent)).Where(e => e.Type != EventType.PlaceCastle)];

    [TestMethod]
    public void ASettlerWalkingHomeRecordsEachChangeWithTheWalkHomeCause()
    {
        var walk = Walk(SentHome());
        var types = walk.Select(e => e.Type).Distinct().ToList();

        (new[] { EventType.ClaimedHome, EventType.SearchedHome, EventType.ArrivedHome, EventType.EnteredStorage })
            .Should()
            .BeSubsetOf(types);
        types.Contains(EventType.Walked).Should().BeTrue(because: "the walk along the roads is recorded");
        walk.All(e => e.Cause == Cause.WalkHome).Should().BeTrue(because: "every change carries walk-home");
        walk.First(e => e.Type == EventType.ClaimedHome).State.Get("state").Should().Be(0x19);
        walk[^1].State.Get("state").Should().Be(1);
    }

    // The install's half: the arrival names the castle and the road walk is recorded. The razed cause on every change is in
    // src/Application.Tests.
    [TestMethod]
    public void ARazedSettlerKeepsTheRazedCauseUntilItIsInTheCastle()
    {
        var game = SentHome();
        var walk = Walk(game);

        var arrived = walk.Single(e => e.Type == EventType.ArrivedHome);
        arrived.Other.Should().Be(game.History.BuildingId(0).ToString());
        walk.Any(e => e.Type == EventType.Walked).Should().BeTrue(because: "the road walk is recorded");
    }

    // A free walk home that ends on a node that is no flag with a road: the arrival names no storage and the settler searches again.
    // The install's half: the arrival and the search again. The carry of the razed cause through them is in src/Application.Tests.
    [TestMethod]
    public void ArrivingOnANodeThatIsNoHomeFlagSearchesAgainAndKeepsTheCarry()
    {
        var game = SentHome();
        var settler = game.Settlers[Sent];
        settler.X = 30;
        settler.Y = 30;
        settler.Activity = new WalksFree
        {
            Trip = new Trip
            {
                Remaining = new Vector(0, 0),
                Purpose = new Home(),
                Memory = 8,
            },
        };
        settler.Timer = 0;
        for (var pass = 0; pass < 200 && settler.Activity is WalksFree; pass++)
        {
            game.Tick();
        }

        var arrived = game.History.EventsOf(game.History.SettlerId(Sent)).Last(e => e.Type == EventType.ArrivedHome);
        arrived.Other.Should().BeNull();
        arrived.State.Get("state").Should().Be(0x19);
    }

    [TestMethod]
    public void AKnightSearchingHomeTakesState0x35()
    {
        var game = SentHome();
        var knight = game.Settlers.First(s => s.Job == new Knight(0));
        var slot = game.Settlers.ToList().IndexOf(knight);
        knight.Activity = new ClaimsHomeNode();
        for (var pass = 0; pass < 80 && knight.Activity is not KnightWalks; pass++)
        {
            game.Tick();
        }

        knight.Activity.Should().BeAssignableTo<KnightWalks>();
        var searched = game.History.EventsOf(game.History.SettlerId(slot)).Last(e => e.Type == EventType.SearchedHome);
        searched.State.Get("state").Should().Be(0x35);
        searched.Cause.Should().Be(Cause.WalkHome);
    }
}
