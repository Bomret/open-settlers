using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The events of the goods rules' changes to a carrier, a flag, and the castle (ADR 0011), on the layout of
// layouts/carrier.jsonc: a carrier on the road from the castle's flag to the flag at 14,11, and two logs on that flag.
[TestClass]
public sealed class GoodsHistoryTests
{
    const string Carry = """
        "castle": {"x": 10, "y": 10},
        "flags": [{"x": 14, "y": 11}],
        "roads": [{"x": 11, "y": 11, "directions": [0, 0, 0]}],
        "settlers": [{"job": "carrier", "state": "waiting-on-road", "x": 11, "y": 11, "direction": 0}],
        "goods": [
          {"x": 14, "y": 11, "place": 0, "good": "log"},
          {"x": 14, "y": 11, "place": 1, "good": "log"}
        ]
        """;

    // Runs the carry until the castle holds a delivered log, or fails.
    static Game Carried()
    {
        var read = Layout.Read(LayoutText.Text(extra: "\n" + Carry), "test.jsonc");
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        var game = LayoutGames.NewGame(read.Layout!);
        read.Layout!.Apply(game).Should().BeNull();
        for (var i = 0; i < 4000 && game.History.Events.All.All(e => e.Type != EventType.Handover); i++)
        {
            game.Tick();
        }

        return game;
    }

    static ThingId Carrier(Game game) =>
        game
            .History.Events.All.First(e =>
                e.Thing.Kind == ThingId.SettlerKind && e.Type == EventType.LayoutWaitingOnRoad
            )
            .Thing;

    [TestMethod]
    public void ACarrierThatPicksUpAndDeliversAGoodRecordsEachChangeNamingTheFlagAndTheBuilding()
    {
        var game = Carried();
        var events = game.History.EventsOf(Carrier(game));
        var types = events.Select(e => e.Type).ToHashSet();

        types
            .IsSupersetOf([EventType.Fetch, EventType.Claim, EventType.Exchange, EventType.Deliver, EventType.Handover])
            .Should()
            .BeTrue();
        var picked = events.First(e => e.Type == EventType.Exchange);
        picked.Other.Should().StartWith(game.History.FlagId(1).ToString());
        picked.State.Get("mode").Should().Be(7, because: "the log is in the carrier's hands");
        var castle = game.History.EventsOf(game.History.BuildingId(0)).Single(e => e.Type == EventType.Handover);
        castle.Other!.Should().Contain(Carrier(game).ToString());
        castle.Other!.Should().Contain("good 7");
    }

    [TestMethod]
    public void TheRulesOfTheGoodsCarryTheCauseGoods()
    {
        var game = Carried();
        var ours = new[]
        {
            EventType.Fetch,
            EventType.Claim,
            EventType.Exchange,
            EventType.Deliver,
            EventType.Handover,
        };

        game.History.Events.All.Where(e => ours.Contains(e.Type)).All(e => e.Cause == Cause.Goods).Should().BeTrue();
    }

    static readonly string[] Fields =
    [
        "job",
        "state",
        "player",
        "mode",
        "target",
        "next",
        "heading",
        "frame",
        "timer",
        "stamp",
        "x",
        "y",
    ];

    [TestMethod]
    public void TheStateOfTheCarrierAtEveryTickOfTheCarryIsTheEnginesStateThen()
    {
        var read = Layout.Read(LayoutText.Text(extra: "\n" + Carry), "test.jsonc");
        var game = LayoutGames.NewGame(read.Layout!);
        read.Layout!.Apply(game).Should().BeNull();
        var id = Carrier(game);
        var ticks = 0;
        for (var i = 0; i < 4000 && game.History.Events.All.All(e => e.Type != EventType.Handover); i++)
        {
            game.Tick();
            var s = game.Settlers[id.Slot];
            var raw = SettlerEncoder.Fields(s, TestCatalog.Default);
            int[] engine =
            [
                JobWords.Of(TestCatalog.Default, s.Job),
                raw.State,
                s.Player,
                raw.Mode,
                raw.Target,
                raw.Next,
                raw.Heading,
                s.Frame,
                s.Timer,
                raw.Stamp,
                s.X,
                s.Y,
            ];
            var (state, refusal) = game.History.StateAt(id, game.TickCount - 1);
            state.Should().NotBeNull(because: refusal);
            Fields
                .Select(f => state.Get(f)!.Value)
                .ToArray()
                .Should()
                .Equal(engine, because: $"tick {game.TickCount - 1}");
            ticks++;
        }

        game.History.EventsOf(id)
            .Any(e => e.Type == EventType.Handover)
            .Should()
            .BeTrue(because: "the carry ended in a delivery");
        ticks.Should().BeGreaterThan(50, because: "the carry spans many ticks");
    }

    [TestMethod]
    public void ADeliveryRecordsTheHalfStepAndTheSecondTimeAtTheFlagAsTwoHandoverEventsOfTheCarrier()
    {
        var game = Carried();
        var id = Carrier(game);
        for (var i = 0; i < 4000 && game.History.EventsOf(id).Count(e => e.Type == EventType.Handover) < 2; i++)
        {
            game.Tick();
        }

        var handovers = game.History.EventsOf(id).Where(e => e.Type == EventType.Handover).ToList();

        handovers.Count.Should().BeGreaterThanOrEqualTo(2);
        handovers[0].Other.Should().NotBeNull(because: "the first names the building and the good");
        handovers[1].Other.Should().BeNull(because: "the second, with Next set, names none");
    }
}
