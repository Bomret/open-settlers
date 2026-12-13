using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;
using static OpenSettlers.Adapters.Testing.HistoryWorld;
using static OpenSettlers.Tests.LaidGame;

namespace OpenSettlers.Tests;

// Thing IDs, the event store, causes, and the list file's ids (ADR 0011), on the map of the seed 1234,5678,9ABC with the
// castle at 15,5 (its flag at 16,6).
[TestClass]
public sealed class ThingHistoryTests
{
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

    // The world of GameThingTests: flags at 18,6 (slot 1), 19,4 (2), 17,3 (3), roads between them, a hut at 16,2.
    static Game World()
    {
        var game = NewGame();
        Do(game, CommandKind.PlaceCastle, 15, 5);
        foreach (var (x, y) in new[] { (18, 6), (19, 4), (17, 3) })
        {
            Do(game, CommandKind.PlaceFlag, x, y);
        }

        Do(game, CommandKind.BuildRoad, 16, 6, [0, 0]);
        Do(game, CommandKind.BuildRoad, 18, 6, [5, 5, 0]);
        Do(game, CommandKind.BuildRoad, 17, 3, [0, 1]);
        Huts.PlaceAndTick(game, 16, 2);
        for (var i = 0; i < 60; i++)
        {
            game.Tick();
        }

        return game;
    }

    [TestMethod]
    public void TheDigestOfAFixedGameIsTheOneTakenBeforeThingHistory()
    {
        // The digest takes each flag's two request words (FlagEncoder.Requests) and the object pass's decay counter; the value was
        // regenerated for them. The castle's placement sets 7 planks and 2 stones aside for the emergency program, which every game runs
        // (docs/rules/emergency-program.md, 0x442704), so the stock the digest holds is the start stock less those goods. It was regenerated again when the digest began to mix each
        // player's emergency program.
        World().Digest().Should().Be(15019566634781816344UL);
    }

    static Game Castle()
    {
        var game = NewGame();
        Do(game, CommandKind.PlaceCastle, 15, 5);

        return game;
    }

    [TestMethod]
    public void AFlagSlotFilledAgainGivesTheNewFlagTheNextFillCount()
    {
        var game = Castle();
        Do(game, CommandKind.PlaceFlag, 18, 6);
        Do(game, CommandKind.PlaceFlag, 19, 4);

        game.History.FlagId(2).ToString().Should().Be("flag#2.1");

        // The last slot: the list is trimmed at its end, and the count stays.
        Do(game, CommandKind.RemoveFlag, 19, 4);
        game.Flags.Should().HaveCount(2);
        Do(game, CommandKind.PlaceFlag, 19, 4);
        game.History.FlagId(2).ToString().Should().Be("flag#2.2");

        // A slot in the middle of the list.
        Do(game, CommandKind.RemoveFlag, 18, 6);
        Do(game, CommandKind.PlaceFlag, 18, 6);
        game.History.FlagId(1).ToString().Should().Be("flag#1.2");
        game.History.FlagId(2).ToString().Should().Be("flag#2.2");
    }

    [TestMethod]
    public void ABuildingSlotFilledAgainAfterTheListWasTrimmedGivesTheNextFillCount()
    {
        var game = Castle();
        Do(game, CommandKind.PlaceFlag, 17, 3);
        Huts.PlaceAndTick(game, 16, 2);
        game.History.BuildingId(0).ToString().Should().Be("building#0.1");
        game.History.BuildingId(1).ToString().Should().Be("building#1.1");

        Do(game, CommandKind.RemoveBuilding, 16, 2);
        for (var i = 0; i < 3000 && game.Buildings.Count > 1; i++)
        {
            game.Tick();
        }

        game.Buildings.Should().HaveCount(1);
        Do(game, CommandKind.PlaceFlag, 17, 3);
        Huts.PlaceAndTick(game, 16, 2);
        game.History.BuildingId(1).ToString().Should().Be("building#1.2");
    }

    [TestMethod]
    public void TheCastleSettlersTakeTheFirstFillOfTheirSlots()
    {
        var game = Castle();

        game.History.SettlerId(0).ToString().Should().Be("settler#0.1");
        game.History.SettlerId(19).ToString().Should().Be("settler#19.1");
    }

    [TestMethod]
    public void PlacingTheCastleRecordsTheEventsOfTheCastleItsFlagAndItsSettlers()
    {
        var game = Castle();
        var castle = game.History.BuildingId(0);

        var events = game.History.EventsOf(castle);

        events.Should().HaveCount(1);
        events[0].Type.Should().Be(EventType.PlaceCastle);
        events[0].Tick.Should().Be(0L);
        events[0].Cause.Should().Be(Cause.Placed(castle));
        events[0].Other.Should().Be(game.History.FlagId(0).ToString());
        events[0].State.Get("x").Should().Be(15);
        game.History.EventsOf(game.History.FlagId(0)).Single().Cause.Should().Be(Cause.Placed(castle));
        game.History.EventsOf(game.History.SettlerId(19)).Single().Cause.Should().Be(Cause.Placed(castle));
        game.History.Events.Count.Should().Be(22);
    }

    [TestMethod]
    public void PlacingAFlagAndABuildingRecordsOneEventEachCausePlacedWithTheThingCommanded()
    {
        var game = Castle();
        Do(game, CommandKind.PlaceFlag, 17, 3);
        Huts.PlaceAndTick(game, 16, 2);

        var flag = game.History.EventsOf(game.History.FlagId(1)).Single();
        var hut = game.History.EventsOf(game.History.BuildingId(1)).Single();

        flag.Type.Should().Be(EventType.PlaceFlag);
        flag.Tick.Should().Be(1L);
        flag.Cause.Should().Be(Cause.Placed(game.History.FlagId(1)));
        hut.Type.Should().Be(EventType.PlaceBuilding);
        hut.Tick.Should().Be(2L);
        hut.Cause.Should().Be(Cause.Placed(game.History.BuildingId(1)));
        hut.Other.Should().Be("flag#1.1", because: "the hut names its flag by the ID the flag has now");
        hut.State.Get("type").Should().Be(2);
    }

    [TestMethod]
    public void BuildingARoadRecordsAnEventForEachEndFlagNamingTheOtherEnd()
    {
        var game = Castle();
        Do(game, CommandKind.PlaceFlag, 18, 6);
        Do(game, CommandKind.BuildRoad, 16, 6, [0, 0]);

        var from = game.History.EventsOf(game.History.FlagId(0)).Last();
        var to = game.History.EventsOf(game.History.FlagId(1)).Last();

        from.Type.Should().Be(EventType.BuildRoad);
        to.Type.Should().Be(EventType.BuildRoad);
        from.Cause.Should()
            .Be(Cause.Placed(game.History.FlagId(0)), because: "the command's node is the road's first flag");
        to.Cause.Should().Be(Cause.Placed(game.History.FlagId(0)));
        from.Other.Should().Be("flag#1.1");
        to.Other.Should().Be("flag#0.1");
        to.State.Get("road3").Should().Be(FlagEncoder.RoadByte(game.Flags[1].Side(3)));
    }

    [TestMethod]
    public void TheStateOfAThingAtTheTickOfAnEventIsItsStateAtTheEndOfThatTick()
    {
        var game = World();
        var flag = game.History.FlagId(1);
        var placedAt = game.History.EventsOf(flag).First().Tick;

        var (state, refusal) = game.History.StateAt(flag, placedAt);

        refusal.Should().BeNull();
        state.Should().Be(game.History.EventsOf(flag).First().State);
    }

    [TestMethod]
    public void SeveralEventsInOneTickResolveToTheLast()
    {
        var game = Castle();
        game.Enqueue(
            new Command
            {
                Tick = 1,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 18,
                Y = 6,
            }
        );
        game.Enqueue(
            new Command
            {
                Tick = 1,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 19,
                Y = 4,
            }
        );
        game.Enqueue(
            new Command
            {
                Tick = 1,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = 18,
                Y = 6,
                Directions = [5, 5, 0],
            }
        );
        game.Tick();
        var flag = game.History.FlagId(1);

        var (state, _) = game.History.StateAt(flag, 1);

        game.History.EventsOf(flag).Should().HaveCount(2);
        state.Should().Be(game.History.EventsOf(flag)[1].State);
        state!.Get("road5").Should().Be(FlagEncoder.RoadByte(game.Flags[1].Side(5)));
    }

    [TestMethod]
    public void ATickBeforeTheThingExistedAndAFutureTickAreRefusedWithAReason()
    {
        var game = Castle();
        Do(game, CommandKind.PlaceFlag, 18, 6);
        game.Tick();

        var (early, earlyReason) = game.History.StateAt(game.History.FlagId(1), 0);
        var (late, lateReason) = game.History.StateAt(game.History.FlagId(1), 9);

        early.Should().BeNull();
        earlyReason.Should().Contain("flag#1.1");
        late.Should().BeNull();
        lateReason.Should().Contain("9");
    }

    static string Text(Game game) =>
        string.Join(
            "\n",
            game.History.Events.All.Select(e => $"{e.Tick} {e.Type} {e.Thing} [{e.State}] {e.Cause} {e.Other}")
        );

    [TestMethod]
    public void EveryLayoutEntryRecordsEventsWithTheCauseLayoutAndNamesThingsByTheirIds()
    {
        var game = Laid();

        game.History.Events.All.All(e => e.Cause == Cause.Layout).Should().BeTrue(because: Text(game));
        var inHut = game.History.Events.All.Single(e =>
            e.Type == EventType.LayoutInHut && e.Thing.Kind == ThingId.SettlerKind
        );
        var hut = game.History.Events.All.Single(e =>
            e.Type == EventType.LayoutInHut && e.Thing.Kind == ThingId.BuildingKind
        );
        inHut.Other.Should().Be(hut.Thing.ToString());
        hut.Other.Should().Be(inHut.Thing.ToString());
        inHut.State.Get("state").Should().Be(game.Settlers[inHut.Thing.Slot].Activity.Code);
        var onRoad = game.History.Events.All.Where(e => e.Type == EventType.LayoutWaitingOnRoad).ToList();
        onRoad.Count.Should().Be(3, because: "the carrier and the flags at the two ends of its road");
        onRoad
            .Any(e => e.Thing.Kind == ThingId.SettlerKind && e.Other!.StartsWith("flag#", StringComparison.Ordinal))
            .Should()
            .BeTrue();
        var good = game.History.Events.All.Single(e => e.Type == EventType.LayoutGood);
        good.State.Get("good0").Should().Be(7);
    }

    [TestMethod]
    public void TwoRunsOfTheSameLayoutAndOfTheSameCommandsGiveTheSameEvents()
    {
        Text(Laid()).Should().Be(Text(Laid()));
        Text(World()).Should().Be(Text(World()));
    }

    static List<string> Lines(Game game) =>
        [.. Thing.Of(game, new NameTable(MadeProgram.Made())).Select(thing => thing.Line())];

    [TestMethod]
    public void EveryFlagLineEndsWithItsId()
    {
        var lines = Lines(World()).Where(line => line.StartsWith("flag ", StringComparison.Ordinal)).ToList();

        lines
            .Should()
            .BeEquivalentTo([
                "flag 16,6 slot=0 id=flag#0.1",
                "flag 18,6 slot=1 id=flag#1.1",
                "flag 19,4 slot=2 id=flag#2.1",
                "flag 17,3 slot=3 id=flag#3.1",
            ]);
    }

    [TestMethod]
    public void ABuildingLineShowsItsIdThenItsFlagAndItsWorkerAsIdsAfterEveryRawValue()
    {
        var game = World();
        var hut = game.Buildings[1];
        hut.Worker = 12;

        var line = Lines(game).Single(l => l.StartsWith("building 16,2 ", StringComparison.Ordinal));

        line.Should()
            .Be(
                $"building 16,2 type=0x02 player=0 constructing=false status=0x{BuildingEncoder.Status(hut):x2} flag=3 worker={hut.Worker} "
                    + $"id=building#1.1 flag-id=flag#3.1 worker-id={game.History.SettlerId(hut.Worker)} woodcutter-hut"
            );
    }

    [TestMethod]
    public void ABurningBuildingShowsNoWorkerId()
    {
        var game = World();
        Do(game, CommandKind.RemoveBuilding, 16, 2);

        var line = Lines(game).Single(l => l.StartsWith("building 16,2 ", StringComparison.Ordinal));

        line.Should().Contain(" id=building#1.1 flag-id=flag#3.1 woodcutter-hut");
        line.Contains("worker-id", StringComparison.Ordinal).Should().BeFalse();
    }

    [TestMethod]
    public void ASettlerLineShowsItsIdAndTheFlagItsStateMakesTheTargetAfterEveryRawValue()
    {
        var game = Laid();
        var carrier = game.Settlers.Select((s, slot) => (s, slot)).Single(e => e.s.Activity is WaitsAtFlag);
        var line = Lines(game)
            .Single(l => l.Contains($" id={game.History.SettlerId(carrier.slot)}", StringComparison.Ordinal));

        line.Should().StartWith($"settler {carrier.s.X},{carrier.s.Y} job=0 ");
        line.Should()
            .Contain(
                $"stamp={SettlerEncoder.Fields(carrier.s, game.Tables.Catalog).Stamp} id=settler#{carrier.slot}.1 flag-id={game.History.FlagId(((WaitsAtFlag)carrier.s.Activity).Flag)} "
            );
        var waiting = Lines(game)
            .Count(l =>
                l.StartsWith("settler ", StringComparison.Ordinal) && l.Contains("flag-id=", StringComparison.Ordinal)
            );
        waiting.Should().Be(1, because: "a settler in the castle has no flag target");
    }
}
