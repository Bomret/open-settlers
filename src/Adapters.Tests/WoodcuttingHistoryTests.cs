using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The events of the woodcutter's work (ADR 0011) on layouts/woodcutter.jsonc: the woodcutter in his hut at 13,10, trees to the
// east, the hut's flag at 14,11.
[TestClass]
public sealed class WoodcuttingHistoryTests
{
    static Game Laid()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "OpenSettlers.csproj")))
        {
            folder = folder.Parent;
        }

        var path = Path.Combine(folder!.FullName, "layouts", "woodcutter.jsonc");
        var read = Layout.Read(File.ReadAllText(path), "woodcutter.jsonc");
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        var game = LayoutGames.NewGame(read.Layout!);
        read.Layout!.Apply(game).Should().BeNull();

        return game;
    }

    static Settler Woodcutter(Game game) => game.Settlers.Single(s => s.Job == new Woodcutter());

    static void RunTrip(Game game, Action? each = null)
    {
        var laid = false;
        for (var i = 0; i < 4000 && !(laid && Woodcutter(game).Activity is Door); i++)
        {
            game.Tick();
            each?.Invoke();
            laid |= game.History.Events.All.Any(e => e.Type == EventType.PutGood);
        }
    }

    [TestMethod]
    public void ACutRecordsCutTreeNamingTheTreeByItsNodeWithTheCauseWoodcutting()
    {
        var game = Laid();
        RunTrip(game);

        var cuts = game.History.Events.All.Where(e => e.Type == EventType.CutTree).ToList();
        (cuts.Count > 0).Should().BeTrue();
        cuts.All(e => e.Cause == Cause.Woodcutting).Should().BeTrue();
        var cut = cuts.First(e => e.State.Get("state") == 0x11 && e.State.Get("heading") == 1);
        cut.Other.Should()
            .Be(ThingId.OfObject("tree", cut.State.Get("x")!.Value, cut.State.Get("y")!.Value).ToString());
        cut.Other!.StartsWith("tree@", StringComparison.Ordinal).Should().BeTrue();
    }

    [TestMethod]
    public void PuttingTheLogDownRecordsAnEventNamingTheHutsFlagById()
    {
        var game = Laid();
        RunTrip(game);

        var flag = game.History.FlagId(game.Flags.ToList().FindIndex(f => (f.X, f.Y) == (14, 11)));
        var put = game.History.Events.All.Where(e => e.Type == EventType.PutGood).ToList();
        put.Any(e => e.Thing.Kind == ThingId.SettlerKind).Should().BeFalse();
        var onFlag = put.Single(e => e.Thing == flag);
        (onFlag.State.Get("good0") & 0x1f).Should().Be(GameGoodLog);
    }

    const int GameGoodLog = 7;

    [TestMethod]
    public void ATripRecordsNoMovedEventAndEveryWoodcuttingEventCarriesTheCauseWoodcutting()
    {
        var game = Laid();
        var id = game.History.SettlerId(game.Settlers.ToList().FindIndex(s => s.Job == new Woodcutter()));
        RunTrip(game);

        // The layout's own setup (the settler entering its hut) comes before the first door turn.
        var events = game.History.EventsOf(id).SkipWhile(e => e.Type != EventType.Door).ToList();
        events.Any(e => e.Type == "moved").Should().BeFalse();
        string[] own =
        [
            EventType.Door,
            EventType.SearchTree,
            EventType.StepOut,
            EventType.FreeWalk,
            EventType.Arrive,
            EventType.CutTree,
            EventType.EnterHut,
        ];
        events.Where(e => own.Contains(e.Type)).All(e => e.Cause == Cause.Woodcutting).Should().BeTrue();
        events.Any(e => e.Type == EventType.StepOut).Should().BeTrue();
        events.Any(e => e.Type == EventType.EnterHut).Should().BeTrue();
    }

    [TestMethod]
    public void ATurnRecordsEachRuleOnceForTheWoodcutter()
    {
        var game = Laid();
        var id = game.History.SettlerId(game.Settlers.ToList().FindIndex(s => s.Job == new Woodcutter()));
        RunTrip(game);

        var twice = game
            .History.EventsOf(id)
            .GroupBy(e => (e.Tick, e.Type))
            .Where(g => g.Count() > 1)
            .Select(g => $"tick {g.Key.Tick} {g.Key.Type} x{g.Count()}")
            .ToList();
        string.Join("\n", twice.Take(5)).Should().Be("");
    }

    [TestMethod]
    public void ADoorTurnOfAnotherJobRecordsTheSettlersCauseNotWoodcutting()
    {
        var game = Laid();
        var slot = game.Settlers.ToList().FindIndex(s => s.Job == new Woodcutter());
        var id = game.History.SettlerId(slot);
        for (var i = 0; i < 4000 && Woodcutter(game).Activity is not Door; i++)
        {
            game.Tick();
        }

        Woodcutter(game).Activity.Should().BeAssignableTo<Door>();
        Woodcutter(game).TakeUp(new Carrier());
        var before = game.History.EventsOf(id).Count;
        for (var i = 0; i < 50 && !game.History.EventsOf(id).Skip(before).Any(e => e.Type == EventType.Door); i++)
        {
            game.Tick();
        }

        var door = game.History.EventsOf(id).Skip(before).First(e => e.Type == EventType.Door);
        door.Cause.Should().NotBe(Cause.Woodcutting);
    }

    [TestMethod]
    public void TheWoodcuttersStateAtEveryTickOfATripEqualsTheEnginesState()
    {
        var game = Laid();
        var id = game.History.SettlerId(game.Settlers.ToList().FindIndex(s => s.Job == new Woodcutter()));
        var seen = new System.Collections.Generic.HashSet<int>();
        var wrong = new System.Collections.Generic.List<string>();
        RunTrip(
            game,
            () =>
            {
                var s = Woodcutter(game);
                var raw = SettlerEncoder.Fields(s, TestCatalog.Default);
                seen.Add(s.Activity.Code);
                var (state, refusal) = game.History.StateAt(id, game.TickCount - 1);
                var now =
                    $"state={raw.State} mode={raw.Mode} target={raw.Target} next={raw.Next} heading={raw.Heading} frame={s.Frame} "
                    + $"timer={s.Timer} stamp={raw.Stamp} x={s.X} y={s.Y}";
                var then = state is null
                    ? refusal!
                    : string.Join(
                        " ",
                        new[]
                        {
                            "state",
                            "mode",
                            "target",
                            "next",
                            "heading",
                            "frame",
                            "timer",
                            "stamp",
                            "x",
                            "y",
                        }.Select(f => $"{f}={state.Get(f)}")
                    );
                if (now != then)
                {
                    wrong.Add($"tick {game.TickCount - 1}: engine {now} / history {then}");
                }
            }
        );

        string.Join("\n", wrong.Take(5)).Should().Be("");
        (new[] { 4, 5, 0x10, 0x11, 0x12 }).Should().BeSubsetOf(seen.ToArray());
    }

    // The woodcutter on the walk home and the woodcutter carrying a command cause are in the class of the same name in
    // src/Application.Tests: they begin the walk home and set the carry through members internal to the application.
}
