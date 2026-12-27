using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.PlayRuns;

// The play-script steps for named things (ADR 0011): name, mark, expect <alias>.<field>, expect-event, expect-gone, events.
[TestClass]
public sealed class PlayNamedThingTests
{
    readonly string _out = Path.Combine(Path.GetTempPath(), "play-named-" + Guid.NewGuid().ToString("N"), "stem");

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(Path.GetDirectoryName(_out)))
        {
            Directory.Delete(Path.GetDirectoryName(_out)!, true);
        }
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

    // The castle at 15,5 (flag#0.1 at 16,6) and a flag#1.1 at 18,6.
    static Game Castle()
    {
        var game = HistoryWorld.NewGame();
        Do(game, CommandKind.PlaceCastle, 15, 5);
        Do(game, CommandKind.PlaceFlag, 18, 6);

        return game;
    }

    static PlayState StateOf(Game game) =>
        new()
        {
            CameraX = 0,
            CameraY = 0,
            Zoom = 1f,
            Seed = "1",
            Size = 1,
            Ticks = game.TickCount,
            Logs = 0,
            FlagGoods = new Dictionary<(int X, int Y), int>(),
            Things = Thing.Of(game, null),
            Game = game,
        };

    static PlayScript Parse(string text) => PlayScript.Parse(text, "play/t.play");

    PlayRun Run(string text, Game game)
    {
        var run = new PlayRun(Parse(text), () => StateOf(game), _out, _ => null);
        run.Advance(1.0 / 30);

        return run;
    }

    [TestMethod]
    public void AnEventsLineOfACarrierNamesTheFlagItWaitsAtAsOther()
    {
        var game = LaidGame.Laid();
        var waiting = game.History.Events.All.Single(e =>
            e.Type == EventType.LayoutWaitingOnRoad
            && e.Thing.Kind == ThingId.SettlerKind
            && e.Other is { } other
            && other.StartsWith("flag#", StringComparison.Ordinal)
        );

        var settler = game.Settlers[waiting.Thing.Slot];

        var run = Run($"name c {settler.X} {settler.Y} settler\nevents c carrier", game);
        string.Join("\n", run.Problems).Should().Be("");
        var text = File.ReadAllText(Path.Combine(_out, "carrier.events.txt"));

        text.Should().Contain($" other={waiting.Other} ");
    }

    static string Problem(PlayRun run)
    {
        run.Finished.Should().BeTrue();

        return string.Join("\n", run.Problems);
    }

    [TestMethod]
    [DataRow("expect-event f place-flag nocause x", "'nocause' is not 'cause'")]
    [DataRow("events f a/b", "'a/b' is no file name")]
    [DataRow("events f ..", "'..' is no file name")]
    [DataRow("expect f.x ~ 1", "unknown operator '~', use one of < <= = >= >")]
    [DataRow("expect f.x = abc", "'abc' is not a number")]
    [DataRow("expect f.id < flag#1.1", "'id' takes only '=', not '<'")]
    public void ABadLineOnANamedThingIsRefusedNamingItsLineAndReason(string line, string reason)
    {
        var script = Parse("name f 18 6 flag\n" + line);

        string.Join("\n", script.Problems).Should().Be("play/t.play line 2: " + reason);
    }

    [TestMethod]
    public void NameSavesTheOneThingAtTheNode()
    {
        var run = Run("name f 18 6 flag\nexpect f.id = flag#1.1", Castle());

        string.Join("\n", run.Problems).Should().Be("");
        run.Finished.Should().BeTrue();
    }

    [TestMethod]
    public void ALinkFieldComparesWithAnAliasOrAThingId()
    {
        var run = Run(
            "name f 18 6 flag\nname g 18 6 flag\nname c 15 5 building\nexpect f.id = g\nexpect f.id = flag#1.1\nexpect c.flag-id = flag#0.1",
            Castle()
        );

        string.Join("\n", run.Problems).Should().Be("");
        run.Finished.Should().BeTrue();
    }

    [TestMethod]
    public void ALinkFieldThatDiffersFailsWithTheActualId()
    {
        var problem = Problem(Run("name f 18 6 flag\nexpect f.id = flag#9.9", Castle()));

        problem.Should().Contain("actual flag#1.1");
    }

    [TestMethod]
    public void ALinkFieldIsRefusedAtAMarkAndAtATick()
    {
        var game = Castle();
        var first = game.History.EventsOf(game.History.FlagId(1))[0].Tick;

        Problem(Run("name f 18 6 flag\nmark m\nexpect f.id@m = flag#1.1", game)).Should().Contain("shows only now");
        Problem(Run($"name f 18 6 flag\nexpect f.id@{first} = flag#1.1", game)).Should().Contain("shows only now");
    }

    [TestMethod]
    public void AMalformedThingIdIsAScriptProblemAtParseTime()
    {
        var problems = Parse(
            string.Join(
                "\n",
                "name f 18 6 flag",
                "expect f.id = foo#",
                "expect f.id = flag#1",
                "expect f.id = flag#1.1"
            )
        ).Problems;

        problems.Should().HaveCount(2);
        problems.Any(p => p.StartsWith("play/t.play line 2:")).Should().BeTrue();
        problems.Any(p => p.StartsWith("play/t.play line 3:")).Should().BeTrue();
    }

    // A flag that holds goods, listed as the things of a play run list them.
    static PlayState WithGoods(Game game, string goods) =>
        StateOf(game) with
        {
            Things =
            [
                .. Thing
                    .Of(game, null)
                    .Select(thing =>
                        thing.Kind == ThingId.FlagKind
                            ? thing with
                            {
                                Values = [.. thing.Values, ("goods", goods)],
                            }
                            : thing
                    ),
            ],
        };

    [TestMethod]
    public void ATextFieldOfAThingComparesAsText()
    {
        var game = Castle();
        var run = new PlayRun(
            Parse("name f 18 6 flag\nexpect f.goods = grain,log\nexpect f.goods = grain"),
            () => WithGoods(game, "grain,log"),
            _out,
            _ => null
        );
        run.Advance(1.0 / 30);

        Problem(run).Should().Contain("expect f.goods = grain failed: actual grain,log");
    }

    [TestMethod]
    [DataRow("expect f.goods > grain", "'goods' takes only '=', not '>'")]
    [DataRow("expect f.carrying < log", "'carrying' takes only '=', not '<'")]
    public void ATextFieldTakesOnlyEquals(string line, string reason)
    {
        var script = Parse("name f 18 6 flag\n" + line);

        string.Join("\n", script.Problems).Should().Be("play/t.play line 2: " + reason);
    }

    [TestMethod]
    public void ATextFieldIsRefusedAtAMark()
    {
        var game = Castle();

        Problem(Run("name f 18 6 flag\nmark m\nexpect f.goods@m = grain", game)).Should().Contain("shows only now");
    }

    [TestMethod]
    public void NameWithNoMatchFailsAndListsTheNode()
    {
        var run = Run("name f 5 5 flag", Castle());

        Problem(run).Should().Contain("play/t.play line 1");
        Problem(run).Should().Contain("holds nothing");
    }

    [TestMethod]
    public void NameWithSeveralMatchesFailsAndListsThem()
    {
        var game = Castle();
        var node = game.Settlers.GroupBy(s => (s.X, s.Y)).First(g => g.Count() > 1).Key;

        var run = Run($"name s {node.X} {node.Y} settler", game);

        Problem(run).Should().Contain("several");
        Problem(run).Should().Contain("settler#");
    }

    [TestMethod]
    public void ExpectChecksTheFieldNowAtAMarkAndAtATick()
    {
        var game = Castle();
        var type = game.Buildings[0].Type;
        var first = game.History.EventsOf(game.History.BuildingId(0))[0].Tick;
        var run = Run(
            $"name c 15 5 building\nmark start\nexpect c.x = 15\nexpect c.x >= 15\nexpect c.type@start = {type}\nexpect c.type@{first} = {type}\nexpect ticks >= 1",
            game
        );

        string.Join("\n", run.Problems).Should().Be("");
    }

    [TestMethod]
    public void ExpectFailsByTheEnginesStateNowAtAMarkAndAtATick()
    {
        var game = Castle();
        var first = game.History.EventsOf(game.History.BuildingId(0))[0].Tick;

        Problem(Run("name c 15 5 building\nexpect c.x = 16", game)).Should().Contain("actual 15");
        Problem(Run("name c 15 5 building\nmark m\nexpect c.x@m = 16", game)).Should().Contain("actual 15");
        Problem(Run($"name c 15 5 building\nexpect c.x@{first} = 16", game)).Should().Contain("actual 15");
    }

    [TestMethod]
    public void AMarkDoesNotSeeAThingThatAppearsAfterIt()
    {
        var game = Castle();
        var run = new PlayRun(
            Parse("mark a\nwait 1\nname g 19 4 flag\nexpect g.x = 19\nexpect g.x@a = 19"),
            () => StateOf(game),
            _out,
            _ => null
        );
        run.Advance(0);
        Do(game, CommandKind.PlaceFlag, 19, 4);
        run.Advance(1.0);

        Problem(run).Should().Contain("line 5");
        Problem(run).Should().Contain("no event at mark a");
    }

    [TestMethod]
    public void ExpectEventPassesWithAndWithoutACause()
    {
        var run = Run("name f 18 6 flag\nexpect-event f place-flag\nexpect-event f place-flag cause placed", Castle());

        string.Join("\n", run.Problems).Should().Be("");
    }

    [TestMethod]
    public void ExpectEventFailsNamingTheEventTypesTheThingHas()
    {
        var wrongType = Problem(Run("name f 18 6 flag\nexpect-event f build-road", Castle()));
        var wrongCause = Problem(Run("name f 18 6 flag\nexpect-event f place-flag cause layout", Castle()));

        wrongType.Should().Contain("place-flag");
        wrongCause.Should().Contain("place-flag");
    }

    [TestMethod]
    [DataRow("builds")]
    [DataRow("digs")]
    [DataRow("levelled")]
    [DataRow("saws")]
    [DataRow("building-finished")]
    [DataRow("leaves-site")]
    public void ExpectEventAcceptsTheConstructionTypes(string type)
    {
        var problems = Parse($"name f 18 6 flag\nexpect-event f {type}").Problems;

        string.Join("\n", problems).Should().Be("");
    }

    [TestMethod]
    public void ExpectEventBuildsPassesOnTheBuilderOnceHeHasWorked()
    {
        var (game, _) = BuilderWorld.World();
        Settler? builder = null;
        for (var tick = 0; tick < 3000 && builder is null; tick++)
        {
            game.Tick();
            builder = game.Settlers.FirstOrDefault(settler => settler.Activity is Builds);
        }
        builder.Should().NotBeNull(because: "the builder works");
        ConstructionWorld.Run(game, 600);

        var text = $"name b {builder.X} {builder.Y} settler\nexpect-event b builds";
        var run = Run(text, game);

        string.Join("\n", Parse(text).Problems).Should().Be("", because: "the script reads");
        run.Finished.Should().BeTrue(because: "the expect-event step was evaluated");
        string.Join("\n", run.Problems).Should().Be("");
    }

    [TestMethod]
    public void EveryEventTypeConstantIsListedOnce()
    {
        var declared = typeof(EventType)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToList();

        EventType.All.ToList().Should().BeEquivalentTo(declared);
    }

    [TestMethod]
    public void EveryCauseRuleAreaAndKindIsListed()
    {
        var kinds = typeof(Cause)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .Concat(
                typeof(Cause)
                    .GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                    .Where(property => property.PropertyType == typeof(Cause))
                    .Select(property => ((Cause)property.GetValue(null)!).Kind)
            )
            .Distinct()
            .ToList();

        Cause.Kinds.ToList().Should().BeEquivalentTo(kinds);
    }

    [TestMethod]
    public void ExpectGoneFailsOnALiveThing()
    {
        Problem(Run("name f 18 6 flag\nexpect-gone f", Castle())).Should().Contain("live");
    }

    [TestMethod]
    public void ACheckOnAGoneThingFailsWithItsTickAndCause()
    {
        var game = Castle();
        var run = new PlayRun(Parse("name f 18 6 flag\nwait 1\nexpect f.x = 18"), () => StateOf(game), _out, _ => null);
        run.Advance(0);
        var id = game.History.FlagId(1);
        Do(game, CommandKind.RemoveFlag, 18, 6);
        var last = game.History.EventsOf(id).Last();
        run.Advance(1.0);

        Problem(run).Should().Contain($"gone at {GameTime.Of(last.Tick)} (tick {last.Tick}), cause {last.Cause}");
    }

    [TestMethod]
    public void ExpectEventOnAGoneThingFailsWithItsTickAndCause()
    {
        var game = Castle();
        var run = new PlayRun(
            Parse("name f 18 6 flag\nwait 1\nexpect-event f place-flag"),
            () => StateOf(game),
            _out,
            _ => null
        );
        run.Advance(0);
        var id = game.History.FlagId(1);
        Do(game, CommandKind.RemoveFlag, 18, 6);
        var last = game.History.EventsOf(id).Last();
        run.Advance(1.0);

        Problem(run).Should().Contain($"gone at {GameTime.Of(last.Tick)} (tick {last.Tick}), cause {last.Cause}");
    }

    [TestMethod]
    public void EventsOnAGoneThingStillWritesItsHistory()
    {
        var game = Castle();
        var run = new PlayRun(Parse("name f 18 6 flag\nwait 1\nevents f gone"), () => StateOf(game), _out, _ => null);
        run.Advance(0);
        Do(game, CommandKind.RemoveFlag, 18, 6);
        run.Advance(1.0);

        string.Join("\n", run.Problems).Should().Be("");
        File.ReadAllText(Path.Combine(_out, "gone.events.txt")).Should().Contain("type=place-flag");
    }

    [TestMethod]
    public void MovedIsNoEventTypeAndExpectEventNamingItIsAScriptProblem()
    {
        var problems = Parse("name f 18 6 flag\nexpect-event f moved").Problems;

        problems.Should().HaveCount(1);
        problems[0].StartsWith("play/t.play line 2:").Should().BeTrue();
    }

    [TestMethod]
    public void ExpectGonePassesWhenTheSlotHoldsANewThing()
    {
        var game = Castle();
        var run = new PlayRun(Parse("name f 18 6 flag\nwait 1\nexpect-gone f"), () => StateOf(game), _out, _ => null);
        run.Advance(0);
        Do(game, CommandKind.RemoveFlag, 18, 6);
        Do(game, CommandKind.PlaceFlag, 18, 6);
        game.History.FlagId(1).ToString().Should().Be("flag#1.2");
        run.Advance(1.0);

        string.Join("\n", run.Problems).Should().Be("");
        run.Finished.Should().BeTrue();
    }

    [TestMethod]
    public void ScriptProblemsNameTheLine()
    {
        var problems = Parse(
            string.Join(
                "\n",
                "name f 18 6 flag", // 1 ok
                "name f 18 6 flag", // 2 repeated alias
                "mark m", // 3 ok
                "mark m", // 4 repeated mark
                "expect g.x = 1", // 5 unknown alias
                "expect f.x@nope = 1", // 6 unknown mark
                "expect f.bogus = 1", // 7 unknown field
                "expect-event f bogus", // 8 unknown type
                "expect-event f place-flag cause bogus", // 9 unknown cause
                "expect-gone g", // 10 unknown alias
                "events g out", // 11 unknown alias
                "name ticks 1 1 flag" // 12 alias is an expect field
            )
        ).Problems;

        for (var line = 2; line <= 12; line++)
        {
            if (line == 3)
            {
                continue;
            }

            problems.Any(p => p.StartsWith($"play/t.play line {line}:")).Should().BeTrue(because: $"line {line}");
        }

        problems.Should().HaveCount(10);
        problems.Any(p => p.Contains("line 8:") && p.Contains("unknown event type 'bogus'")).Should().BeTrue();
        problems.Any(p => p.Contains("line 9:") && p.Contains("unknown cause 'bogus'")).Should().BeTrue();
    }

    [TestMethod]
    public void AnExistingExpectLineKeepsItsMeaning()
    {
        var script = Parse("expect ticks >= 1\nexpect camera-x = 0");

        script.Problems.Should().BeEmpty();
        script.Steps[0].Should().BeAssignableTo<ExpectStep>();
    }

    [TestMethod]
    public void TheMapViewRefusesEveryStepThatNamesAThing()
    {
        var steps = new PlayStep[]
        {
            new NameStep
            {
                Line = 1,
                Alias = "a",
                Column = 1,
                Row = 1,
                What = ThingSelector.Parse("object").Selector!,
            },
            new MarkStep { Line = 1, Label = "m" },
            new ExpectThingStep
            {
                Line = 1,
                Alias = "a",
                Field = "x",
                Op = "=",
                Value = "1",
            },
            new ExpectEventStep
            {
                Line = 1,
                Alias = "a",
                Type = "place-flag",
            },
            new ExpectGoneStep { Line = 1, Alias = "a" },
            new EventsStep
            {
                Line = 1,
                Alias = "a",
                Name = "o",
            },
        };

        foreach (var step in steps)
        {
            var run = new PlayRun(
                new PlayScript
                {
                    Path = "play/t.play",
                    Steps = [step],
                    Problems = [],
                },
                () =>
                    new PlayState
                    {
                        CameraX = 0,
                        CameraY = 0,
                        Zoom = 1f,
                        Seed = "1",
                        Size = 1,
                    },
                _out,
                _ => null
            );
            run.Advance(1.0 / 30);

            Problem(run).Should().Contain("map view", because: step.GetType().Name);
        }
    }

    [TestMethod]
    public void EventsWritesTheSameFileInTwoRuns()
    {
        var texts = new List<string>();
        for (var i = 0; i < 2; i++)
        {
            Run("name f 18 6 flag\nevents f flag", Castle());
            texts.Add(File.ReadAllText(Path.Combine(_out, "flag.events.txt")));
            File.Delete(Path.Combine(_out, "flag.events.txt"));
        }

        texts[1].Should().Be(texts[0]);
        texts[0].Should().Contain("place-flag");
        texts[0].TrimEnd('\n').Split('\n').Should().HaveCount(1);
    }

    // A state of the game with a map size value the original does not offer.
    static PlayState StateOfSize(Game game, int size, Thing[]? things = null) =>
        new()
        {
            CameraX = 0,
            CameraY = 0,
            Zoom = 1f,
            Seed = "1",
            Size = size,
            Ticks = game.TickCount,
            Logs = 0,
            FlagGoods = new Dictionary<(int X, int Y), int>(),
            Things = things ?? Thing.Of(game, null),
            Game = game,
        };

    string RunProblem(string text, Game game) => Problem(Run(text, game));

    [TestMethod]
    public void NameOnAMapSizeTheOriginalDoesNotOfferIsRefused()
    {
        var game = Castle();
        var run = new PlayRun(Parse("name f 18 6 flag"), () => StateOfSize(game, 7), _out, _ => null);
        run.Advance(1.0 / 30);

        Problem(run).Should().Contain("the map size 7 is not one the original offers");
    }

    [TestMethod]
    public void AnExpectAtStepOnAnUnofferedMapSizeIsRefused()
    {
        var state = StateOfSize(Castle(), 7);
        var what = ThingSelector.Parse("flag").Selector!;

        var problem = state.Check(
            new ExpectAtStep
            {
                Line = 1,
                Column = 18,
                Row = 6,
                What = what,
            }
        );

        problem.Should().Contain("the map size 7 is not one the original offers");
    }

    [TestMethod]
    [DataRow("name f 32 5 flag")]
    [DataRow("name f 5 32 flag")]
    public void NameOnANodeOnePastTheMapIsRefused(string line)
    {
        RunProblem(line, Castle()).Should().Contain("the node is outside the 32 by 32 map");
    }

    [TestMethod]
    public void NameAcceptsTheLastColumnAndTheLastRow()
    {
        var game = Castle();

        RunProblem("name f 31 5 flag", game).Should().Contain("no thing matches");
        RunProblem("name f 5 31 flag", game).Should().Contain("no thing matches");
        RunProblem("name f 31 31 flag", game).Should().NotContain("outside");
    }

    [TestMethod]
    public void NameWithNoMatchSaysSoAndSeveralMatchesSaySo()
    {
        var game = Castle();
        var node = game.Settlers.GroupBy(s => (s.X, s.Y)).First(g => g.Count() > 1).Key;

        RunProblem("name f 5 5 flag", game).Should().Contain("no thing matches");
        RunProblem($"name s {node.X} {node.Y} settler", game).Should().Contain("several things match");
    }

    [TestMethod]
    public void NameOfAThingWithNoThingIdIsRefusedForARoadNodeAndAMapObject()
    {
        var game = HistoryWorld.NewGame();
        Do(game, CommandKind.PlaceCastle, 15, 5);
        Do(game, CommandKind.PlaceFlag, 20, 6);
        Do(game, CommandKind.BuildRoad, 16, 6, [0, 0, 0, 0]);
        var taken = Thing.Of(game, null).Where(t => t.Kind is "flag" or "building").Select(t => (t.X, t.Y)).ToHashSet();
        var mapObject = game.Map.Objects.First(o => !taken.Contains((o.X, o.Y)));

        var road = RunProblem("name r 18 6 road", game);
        var thing = RunProblem($"name o {mapObject.X} {mapObject.Y} object", game);

        road.Should().Contain("the road has no thing ID");
        thing.Should().Contain("the object has no thing ID");
    }

    [TestMethod]
    public void ExpectOnAThingGoneWithNoEventSaysSo()
    {
        var current = Castle();
        var run = new PlayRun(
            Parse("name f 18 6 flag\nwait 1\nexpect f.x = 18"),
            () => StateOf(current),
            _out,
            _ => null
        );
        run.Advance(0);
        current = HistoryWorld.NewGame();
        run.Advance(1.0);

        Problem(run).Should().Contain("is gone, it has no event");
    }

    [TestMethod]
    public void ExpectOnAFieldTheThingDoesNotListNamesTheFieldAndTheLine()
    {
        var problem = RunProblem("name f 18 6 flag\nexpect f.job = 1", Castle());

        problem.Should().Contain("lists no job");
        problem.Should().Contain("flag 18,6");
    }

    [TestMethod]
    public void ExpectAtATickThatHasNotRunIsRefusedAndTheLastRunTickAnswers()
    {
        var game = Castle();
        var last = Math.Max(game.TickCount - 1, game.History.Events.LastTick);

        RunProblem($"name c 15 5 building\nexpect c.x@{last} = 15", game).Should().Be("");
        RunProblem($"name c 15 5 building\nexpect c.x@{last + 1} = 15", game)
            .Should()
            .Contain(
                $"{GameTime.Of(last + 1)} (tick {last + 1}) has not run: the game ran up to {GameTime.Of(last)} (tick {last})"
            );
    }

    [TestMethod]
    public void ExpectAtATickBeforeTheFirstEventNamesTheTickItAppears()
    {
        var game = Castle();
        var first = game.History.EventsOf(game.History.FlagId(1))[0].Tick;

        RunProblem($"name f 18 6 flag\nexpect f.x@{first} = 18", game).Should().Be("");
        RunProblem($"name f 18 6 flag\nexpect f.x@{first - 1} = 18", game)
            .Should()
            .Contain(
                $"first appears at {GameTime.Of(first)} (tick {first}), after {GameTime.Of(first - 1)} (tick {first - 1})"
            );
    }

    [TestMethod]
    public void ExpectAtATickOfAThingWithNoEventSaysSo()
    {
        var current = Castle();
        var run = new PlayRun(
            Parse("name f 18 6 flag\nwait 1\nexpect f.x@0 = 18"),
            () => StateOf(current),
            _out,
            _ => null
        );
        run.Advance(0);
        current = HistoryWorld.NewGame();
        current.Tick();
        current.Tick();
        run.Advance(1.0);

        Problem(run).Should().Contain("flag#1.1 has no event");
    }

    [TestMethod]
    public void ExpectAtATickFailsWhenThePastStateLacksTheField()
    {
        var game = Castle();
        var first = game.History.EventsOf(game.History.FlagId(1))[0].Tick;

        RunProblem($"name f 18 6 flag\nexpect f.job@{first} = 1", game).Should().Contain("has no job");
    }

    [TestMethod]
    public void ExpectOfAListedValueThatIsNoNumberFailsAndNamesTheValue()
    {
        var game = Castle();
        Thing[] things =
        [
            new()
            {
                Kind = "settler",
                X = 1,
                Y = 1,
                Values = [("job", "carrier"), ("id", "settler#0.1")],
                Name = null,
            },
        ];
        var state = StateOfSize(game, 1, things);
        var run = new PlayRun(Parse("name s 1 1 settler\nexpect s.job = 0"), () => state, _out, _ => null);
        run.Advance(1.0 / 30);

        Problem(run).Should().Contain("'carrier' is no number");
    }

    [TestMethod]
    [DataRow("true", true, 1.0)]
    [DataRow("false", true, 0.0)]
    [DataRow("0x1f", true, 31.0)]
    [DataRow("0X1F", true, 31.0)]
    [DataRow("-1", true, -1.0)]
    [DataRow("1.5", true, 1.5)]
    [DataRow("0x", false, 0.0)]
    [DataRow("0xzz", false, 0.0)]
    [DataRow("0x80000000", false, 0.0)]
    [DataRow("NaN", false, 0.0)]
    [DataRow("Infinity", false, 0.0)]
    [DataRow("1e309", false, 0.0)]
    [DataRow("True", false, 0.0)]
    public void NumericReadsExpectValuesOneWay(string text, bool ok, double value)
    {
        NamedThings.Numeric(text, out var read).Should().Be(ok);
        if (ok)
        {
            read.Should().Be(value);
        }
    }

    [TestMethod]
    public void ALinkValueWithAnAtSignIsRefusedWhenTheScriptIsRead()
    {
        var script = Parse("name a 18 6 flag\nexpect a.flag-id = foo@bar");

        script.Problems.Should().HaveCount(1);
        script.Problems[0].Should().StartWith("play/t.play line 2: ");
        script.Problems[0].Should().Contain("foo@bar");
    }

    [TestMethod]
    public void AMarkLabelThatReadsAsATickIsRefusedWhenTheScriptIsRead()
    {
        var script = Parse("mark 3000000000");

        script.Problems.Should().HaveCount(1);
        script.Problems[0].Should().StartWith("play/t.play line 1: ");
        script.Problems[0].Should().Contain("3000000000");
    }

    [TestMethod]
    public void AnEventsLineCarriesOtherOnlyForAnEventWithAnotherThing()
    {
        var game = HistoryWorld.NewGame();
        Do(game, CommandKind.PlaceCastle, 15, 5);
        Do(game, CommandKind.PlaceFlag, 20, 6);
        Do(game, CommandKind.BuildRoad, 16, 6, [0, 0, 0, 0]);
        Do(game, CommandKind.PlaceFlag, 18, 6);
        var slot = game.Flags.Select((flag, i) => (flag, i)).First(e => !e.flag.IsFree && e.flag.X == 18).i;
        var events = game.History.EventsOf(game.History.FlagId(slot));
        events.Any(e => e.Other is not null).Should().BeTrue(because: "an event with another thing");
        events.Any(e => e.Other is null).Should().BeTrue(because: "an event without one");

        Run("name f 18 6 flag\nevents f split", game);
        var lines = File.ReadAllText(Path.Combine(_out, "split.events.txt")).TrimEnd('\n').Split('\n');

        lines.Should().HaveCount(events.Count);
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i]
                .Should()
                .StartWith(
                    $"time={GameTime.Of(events[i].Tick)} tick={events[i].Tick} type=",
                    because: "a line leads with the game time and the tick"
                );
            if (events[i].Other is { } other)
            {
                lines[i].Should().Contain($" other={other} ");
            }
            else
            {
                lines[i].Should().NotContain(" other=");
            }
        }
    }
}
