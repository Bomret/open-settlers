using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The events of the carrier rules (ADR 0011) on the map of the seed 1234,5678,9ABC with the castle at 15,5: a road from the
// castle's flag at 16,6 to a flag at 18,6, placed by a command.
[TestClass]
public sealed class CarrierEventsTests
{
    static Game NewGame()
    {
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x9ABC,
            },
            MapSize.Offered[0]
        );
        for (var index = 0; index < map.Count; index++)
        {
            if (map.At(index).Object.Kind == MapObjectKind.Tree)
            {
                map.At(index).Object = MapObject.None;
            }
        }

        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[1] = 3;
        classes[2] = 4;

        return GameFactory.Create(
            new RuleTables(
                classes,
                MadeProgram.MadeStartStock(),
                [.. Enumerable.Repeat((ushort)100, RuleTables.StepTimeCount)],
                [.. Enumerable.Repeat((ushort)16, RuleTables.ScanWindowCount)],
                catalog: TestCatalog.WithDoors(),
                noBuildingDoor: 8
            ),
            map
        );
    }

    static void Do(Game game, int kind, int x, int y, int[]? directions = null)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = kind,
                X = x,
                Y = y,
                Directions = directions,
            }
        );
        game.Tick();
    }

    static Game RoadBuilt()
    {
        var game = NewGame();
        Do(game, CommandKind.PlaceCastle, 15, 5);
        Do(game, CommandKind.PlaceFlag, 18, 6);
        Do(game, CommandKind.BuildRoad, 16, 6, [0, 0]);

        return game;
    }

    // Runs the game until the castle has sent a carrier to the road, which is then on its way.
    static void RunToTheRequest(Game game)
    {
        for (var i = 0; i < 400 && !game.History.Events.All.Any(e => e.Type == EventType.CarrierRequested); i++)
        {
            game.Tick();
        }
    }

    static void RunUntil(Game game, System.Func<bool> done)
    {
        for (var i = 0; i < 3000 && !done(); i++)
        {
            game.Tick();
        }

        done().Should().BeTrue(because: "the condition came true");
    }

    static void Run(Game game, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            game.Tick();
        }
    }

    // Runs the game until a settler waits at a flag on the road, with the road placed by a command.
    static Game RoadWithACarrier()
    {
        var game = NewGame();
        Do(game, CommandKind.PlaceCastle, 15, 5);
        Do(game, CommandKind.PlaceFlag, 18, 6);
        Do(game, CommandKind.BuildRoad, 16, 6, [0, 0]);
        for (var i = 0; i < 400 && !game.History.Events.All.Any(e => e.Type == EventType.Wait); i++)
        {
            game.Tick();
        }

        return game;
    }

    [TestMethod]
    public void ARequestedCarrierRecordsTheRequestNamingTheFlagWithTheCauseOfTheRoadsPlacement()
    {
        var game = RoadWithACarrier();

        var request = game.History.Events.All.First(e => e.Type == EventType.CarrierRequested);

        request.Thing.Kind.Should().Be(ThingId.SettlerKind);
        request.Cause.Should().Be(Cause.Placed(game.History.FlagId(0)));
        request.Other.Should().Be(game.History.FlagId((int)request.State.Get("target")!.Value).ToString());
        request.State.Get("job").Should().Be(Carrier.Number);
    }

    [TestMethod]
    public void TheCarrierEntersItsRoadAndWaitsWithTheCauseOfThePlacement()
    {
        var game = RoadWithACarrier();
        var carrier = game.History.Events.All.First(e => e.Type == EventType.CarrierRequested).Thing;

        // The window runs from the request to the first wait: the turn's `walked` and later goods work are other behaviours.
        var history = game.History.EventsOf(carrier).SkipWhile(e => e.Type != EventType.CarrierRequested).ToList();
        var events = history.Take(history.FindIndex(e => e.Type == EventType.Wait) + 1).ToList();

        events.Any(e => e.Type == EventType.EnterRoad).Should().BeTrue(because: "the carrier enters the road");
        events
            .All(e => e.Cause == Cause.Placed(game.History.FlagId(0)))
            .Should()
            .BeTrue(because: "the cause is carried up to the wait");
        events[^1].Type.Should().Be(EventType.Wait);
        events[^1].State.Get("state").Should().Be(0x42);
    }

    [TestMethod]
    public void TheCarriedPlacedCauseEndsAtTheCarriersFirstWait()
    {
        var game = RoadWithACarrier();
        var carrier = game.History.Events.All.First(e => e.Type == EventType.CarrierRequested).Thing;

        var history = game.History.EventsOf(carrier).ToList();
        var after = history[history.FindIndex(e => e.Type == EventType.Wait) + 1];

        after.Cause.Should().Be(Cause.Settlers, because: after.ToString());
    }

    [TestMethod]
    public void TheEventStoreGrowsNoFasterThanLinearlyOverALongGame()
    {
        var game = RoadWithACarrier();
        const int Ticks = 2000;
        var start = game.History.Events.Count;
        for (var i = 0; i < Ticks; i++)
        {
            game.Tick();
        }

        var first = game.History.Events.Count - start;
        for (var i = 0; i < Ticks; i++)
        {
            game.Tick();
        }

        var both = game.History.Events.Count - start;
        both.Should().BeLessThanOrEqualTo(first * 5 / 2, because: $"first {first}, both {both}");
    }

    [TestMethod]
    public void AWaitingCarrierAfterNoCommandRecordsTheWaitWithTheCauseCarriers()
    {
        var game = NewGame();
        Do(game, CommandKind.PlaceCastle, 15, 5);
        Do(game, CommandKind.PlaceFlag, 18, 6);
        game.SetLayoutMode(true);
        Do(game, CommandKind.BuildRoad, 16, 6, [0, 0]);
        game.SetLayoutMode(false);
        for (var i = 0; i < 400 && !game.History.Events.All.Any(e => e.Type == EventType.Wait); i++)
        {
            game.Tick();
        }

        var wait = game.History.Events.All.First(e => e.Type == EventType.Wait);

        wait.Cause.Should().Be(Cause.Carriers);
    }

    // The state of the carrier at every tick from its request to its wait, against the engine's, in every field. The settler's
    // generic stepping (state 0xf to 5 to 2: Game.Settlers) records its changes between the carrier rules' events.
    [TestMethod]
    public void TheStateOfTheCarrierAtEveryTickOfItsWalkEqualsTheEnginesStateThen()
    {
        var game = NewGame();
        Do(game, CommandKind.PlaceCastle, 15, 5);
        Do(game, CommandKind.PlaceFlag, 18, 6);
        Do(game, CommandKind.BuildRoad, 16, 6, [0, 0]);
        var compared = 0;
        var eventTicks = 0;
        for (var i = 0; i < 400; i++)
        {
            game.Tick();
            if (game.History.Events.All.FirstOrDefault(e => e.Type == EventType.CarrierRequested) is not { } request)
            {
                continue;
            }

            var tick = game.TickCount - 1;
            var settler = game.Settlers[request.Thing.Slot];
            var (state, _) = game.History.StateAt(request.Thing, tick);
            var raw = SettlerEncoder.Fields(settler, TestCatalog.Default);
            compared++;
            state!
                .Get("job")
                .Should()
                .Be(JobWords.Of(TestCatalog.Default, settler.Job), because: $"job at tick {tick}");
            state.Get("mode").Should().Be(raw.Mode, because: $"mode at tick {tick}");
            state.Get("target").Should().Be(raw.Target, because: $"target at tick {tick}");
            if (game.History.EventsOf(request.Thing).Any(e => e.Tick == tick))
            {
                eventTicks++;
            }

            state.Get("state").Should().Be(raw.State, because: $"state at tick {tick}");
            state.Get("next").Should().Be(raw.Next, because: $"next at tick {tick}");
            state.Get("timer").Should().Be((int)settler.Timer, because: $"timer at tick {tick}");
            state.Get("heading").Should().Be(raw.Heading, because: $"heading at tick {tick}");
            state.Get("frame").Should().Be(settler.Frame, because: $"frame at tick {tick}");
            ((state.Get("x"), state.Get("y"))).Should().Be((settler.X, settler.Y), because: $"node at tick {tick}");

            if (settler.Activity is WaitsAtFlag)
            {
                break;
            }
        }

        compared.Should().BeGreaterThan(30, because: "every tick of the walk was compared");
        eventTicks.Should().BeGreaterThanOrEqualTo(2, because: "the request and the wait");
    }

    [TestMethod]
    public void TheFlagsOfTheRoadRecordTheRequestAndTheEntryOfTheCarrier()
    {
        var game = RoadWithACarrier();

        var types = game.History.EventsOf(game.History.FlagId(1)).Select(e => e.Type).ToList();

        types.Should().Contain(EventType.CarrierRequested);
        types.Should().Contain(EventType.EnterRoad);
    }

    [TestMethod]
    public void TheFlagsOfTheRequestCarryTheCauseOfTheRoadsPlacementAsTheCarrierDoes()
    {
        var game = RoadWithACarrier();

        var requests = new[] { game.History.FlagId(0), game.History.FlagId(1) }
            .Select(flag => game.History.EventsOf(flag).First(e => e.Type == EventType.CarrierRequested))
            .ToList();

        requests.All(e => e.Cause == Cause.Placed(game.History.FlagId(0))).Should().BeTrue();
    }

    [TestMethod]
    public void ALaterRequestOnTheSameRoadCarriesTheCauseCarriers()
    {
        var game = RoadWithACarrier();
        // The carrier is gone from the road: both ends count none, and the castle holds another settler to send.
        foreach (var (flag, direction) in new[] { (0, 0), (1, 3) })
        {
            game.Flags[flag].Side(direction).KeepCarriers(0);
        }

        Run(game, 400);

        var requests = game.History.Events.All.Where(e =>
            e.Type == EventType.CarrierRequested && e.Thing.Kind == ThingId.SettlerKind
        );
        requests.Count().Should().Be(2, because: "the road asked again");
        requests.Last().Cause.Should().Be(Cause.Carriers);
    }

    [TestMethod]
    public void AFlagTurnThatChangesTheStatusRecordsVisitFlagWithTheCauseCarriers()
    {
        var game = RoadWithACarrier();
        Run(game, 40);

        var visit = game.History.EventsOf(game.History.FlagId(0)).First(e => e.Type == EventType.VisitFlag);

        visit.Cause.Should().Be(Cause.Carriers);
        (visit.State.Get("status")!.Value & 1).Should().Be(1, because: "the road in direction 0 holds a carrier");
    }

    [TestMethod]
    public void TheRetryScanRecordsClearFlagRetryBitsForTheFlagWhoseRequestFoundNoCarrier()
    {
        var game = NewGame();
        Do(game, CommandKind.PlaceCastle, 15, 5);
        Do(game, CommandKind.PlaceFlag, 18, 6);
        Do(game, CommandKind.PlaceFlag, 19, 4);
        Do(game, CommandKind.BuildRoad, 18, 6, [5, 5, 0]);
        Run(game, 40);

        var types = game.History.EventsOf(game.History.FlagId(1)).ToList();
        var cleared = types.First(e => e.Type == EventType.ClearFlagRetryBits);

        cleared.Cause.Should().Be(Cause.Carriers);
        (cleared.State.Get("status")!.Value & 0x80).Should().Be(0);
        types
            .Any(e => e.Type == EventType.VisitFlag && (e.State.Get("status")!.Value & 0x80) != 0)
            .Should()
            .BeTrue(because: "the failed request marked the flag first");
    }

    [TestMethod]
    public void ACarrierThatMeetsNoWayOnOnForItsRoadRecordsWalkRoad()
    {
        var game = RoadBuilt();
        game.Map.At(17, 6).Roads = RoadSet.Empty;
        Run(game, 400);

        var carrier = game.History.Events.All.First(e => e.Type == EventType.CarrierRequested).Thing;
        var walk = game.History.EventsOf(carrier).First(e => e.Type == EventType.WalkRoad);

        walk.Cause.Should().Be(Cause.Placed(game.History.FlagId(0)));
        walk.State.Get("timer").Should().Be(0);
        walk.State.Get("state").Should().Be(3);
    }

    static void RunToTheTurn(Game game, ThingId carrier, int turn) =>
        RunUntil(game, () => game.History.EventsOf(carrier).Count(e => e.Type == EventType.Wait) == turn);

    // No command gives a road a second carrier in these tests' short setups, so a test sets the count it needs.
    static void SetRoadCount(Game game, int count)
    {
        foreach (var (flag, direction) in new[] { (0, 0), (1, 3) })
        {
            game.Flags[flag].Side(direction).KeepCarriers(count);
        }
    }

    [TestMethod]
    public void ACarrierOnARoadOfTwoCarriersLeavesItAtItsFourthTurnAndFlagsRecordIt()
    {
        var game = RoadBuilt();
        RunToTheRequest(game);
        SetRoadCount(game, 2);
        var carrier = game.History.Events.All.First(e => e.Type == EventType.CarrierRequested).Thing;

        for (var turn = 1; turn <= 4; turn++)
        {
            RunToTheTurn(game, carrier, turn);
        }

        var waits = game.History.EventsOf(carrier).Where(e => e.Type == EventType.Wait).ToList();
        waits[2].State.Get("next").Should().Be(3, because: "three turns counted");
        waits[3].State.Get("next").Should().Be(0xff, because: "sent away at the fourth");
        waits.All(e => e.Cause == Cause.Placed(game.History.FlagId(0))).Should().BeTrue();
        var flagWait = game.History.EventsOf(game.History.FlagId(1)).Single(e => e.Type == EventType.Wait);
        flagWait.Other.Should().Be(carrier.ToString());
        flagWait.Cause.Should().Be(Cause.Carriers);
        (flagWait.State.Get("road3")!.Value & 0xf).Should().Be(2, because: "the road counts one carrier less");
        game.History.EventsOf(game.History.FlagId(0)).Count(e => e.Type == EventType.Wait).Should().Be(1);
    }

    [TestMethod]
    public void ACarrierOnARoadOfTwoCarriersStepsOnAfterEachTurnAtTheEndOfItsRoad()
    {
        var game = RoadBuilt();
        RunToTheRequest(game);
        SetRoadCount(game, 2);
        var carrier = game.History.Events.All.First(e => e.Type == EventType.CarrierRequested).Thing;

        RunUntil(game, () => game.History.EventsOf(carrier).Count(e => e.Type == EventType.Wait) == 3);

        var events = game.History.EventsOf(carrier).ToList();
        var waits = events.Select((e, i) => (e, i)).Where(p => p.e.Type == EventType.Wait).Select(p => p.i).ToList();
        for (var turn = 1; turn < waits.Count; turn++)
        {
            events
                .Skip(waits[turn - 1] + 1)
                .Take(waits[turn] - waits[turn - 1] - 1)
                .Any(e => e.Type == EventType.Stepped)
                .Should()
                .BeTrue(because: $"the carrier stepped between turn {turn} and turn {turn + 1}");
        }
    }

    [TestMethod]
    public void ACarrierWaitsOnWhileAGoodWaitsAtTheFlagAtTheFarEndOfItsRoadAndLeavesItWhenTheGoodIsGone()
    {
        // A road of four steps from the castle's flag to a flag at 20,6. A turn at the end of the road sends the carrier back the
        // way it came, to its next turn next to the flag at the other end: the first is next to the flag at 20,6, the second next
        // to the castle's flag, whose far end is the flag at 20,6.
        var game = NewGame();
        Do(game, CommandKind.PlaceCastle, 15, 5);
        Do(game, CommandKind.PlaceFlag, 20, 6);
        Do(game, CommandKind.BuildRoad, 16, 6, [0, 0, 0, 0]);
        RunToTheRequest(game);
        SetRoadCount(game, 2);
        var carrier = game.History.Events.All.First(e => e.Type == EventType.CarrierRequested).Thing;
        RunToTheTurn(game, carrier, 1);
        // The road holds one carrier again, and a good waits at the flag at 20,6 for it.
        SetRoadCount(game, 1);
        game.Flags[1].Side(3).Wait(0);

        RunToTheTurn(game, carrier, 2);

        game.History.EventsOf(carrier).Last().State.Get("state").Should().NotBe(0x42, because: "the carrier waits on");

        game.Flags[1].Side(3).Wait(null);
        RunToTheTurn(game, carrier, 3);

        game.History.EventsOf(carrier).Last().State.Get("state").Should().Be(0x42, because: "it waits at the flag");
    }
}
