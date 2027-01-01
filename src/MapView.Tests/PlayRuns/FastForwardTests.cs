using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.PlayRuns;

// The play script's fast-forward step: how it reads, and how it runs on a game (castle 15,5 with a woodcutter's hut at
// 16,2, as WoodcuttingWorld builds it).
[TestClass]
public sealed class FastForwardTests
{
    const string Usage =
        "'fast-forward' takes <job> state <n> max <ticks>, <job> carrying max <ticks>, or until <condition> max <ticks>";

    static FastForwardStep Step(string text)
    {
        var script = PlayScript.Parse(text, "play/t.play");
        script.Problems.Should().BeEmpty();

        return (FastForwardStep)script.Steps.Single();
    }

    static FastForwardUntilStep UntilStep(string text) => (FastForwardUntilStep)Step(text);

    // The state a job step is handed: it reads the game alone, so building a state fails the test.
    static PlayState Unread(bool things) => throw new AssertFailedException("a job step builds no play state");

    static string Problem(string text)
    {
        var script = PlayScript.Parse(text, "play/t.play");
        script.Steps.Should().BeEmpty();

        return script.Problems.Single();
    }

    static bool Cutting(Game game) => game.Settlers.Any(s => s is { Job: Woodcutter, Activity: Cuts });

    // The tick the woodcutter first cuts at, found on a game of its own.
    static long FirstCut()
    {
        var game = WoodcuttingWorld.World(true, out _);
        while (!Cutting(game))
        {
            game.Tick();
        }

        return game.TickCount;
    }

    [TestMethod]
    public void AStepReadsItsJobItsStateAndItsLimit()
    {
        var step = Step("\nfast-forward woodcutter state 0x11 max 5000");

        step.Should()
            .Be(
                new FastForwardJobStep
                {
                    Line = 2,
                    Job = new Woodcutter(),
                    State = 0x11,
                    MaxTicks = 5000,
                    Text = "fast-forward woodcutter state 0x11 max 5000",
                }
            );
    }

    [TestMethod]
    public void ACarryingStepTakesNoState()
    {
        var step = Step("fast-forward carrier carrying max 7");

        step.Should()
            .Be(
                new FastForwardJobStep
                {
                    Line = 1,
                    Job = new Carrier(),
                    State = null,
                    MaxTicks = 7,
                    Text = "fast-forward carrier carrying max 7",
                }
            );
    }

    [TestMethod]
    public void ABuilderStateStepParsesAndAStonecutterCarryingStepParses()
    {
        ((FastForwardJobStep)Step("fast-forward builder state 9 max 10")).Job.Should().Be(new Builder());
        ((FastForwardJobStep)Step("fast-forward builder state 9 max 10")).State.Should().Be(9);

        var carrying = (FastForwardJobStep)Step("fast-forward stonecutter carrying max 10");

        carrying.Job.Should().Be(new Stonecutter());
        carrying.State.Should().BeNull();
    }

    [TestMethod]
    public void AJobNameTheTableHoldsStandsForItsJob()
    {
        var expected = new (string Name, Job Job)[]
        {
            ("carrier", new Carrier()),
            ("digger", new Digger()),
            ("builder", new Builder()),
            ("woodcutter", new Woodcutter()),
            ("stonecutter", new Stonecutter()),
            ("forester", new Forester()),
        };

        foreach (var (name, job) in expected)
        {
            ((FastForwardJobStep)Step($"fast-forward {name} state 1 max 1")).Job.Should().Be(job, because: name);
        }
    }

    static bool CarriesAStone(Game game) =>
        game.Settlers.Any(s =>
            s.Job == new Stonecutter() && s.Activity is WalksFree { Trip.Purpose: BackToHut { Carrying: true } }
        );

    // Ticks the reference game until the state holds, and fails where it does not within the ticks the step under test is given.
    static void TickUntil(Game reference, System.Func<Game, bool> holds, int max, string what)
    {
        for (var tick = 0; !holds(reference); tick++)
        {
            if (tick == max)
            {
                Assert.Fail($"the reference game did not reach {what} in {max} ticks");
            }

            reference.Tick();
        }
    }

    [TestMethod]
    public void AStonecutterCarriesTheStoneOnTheWayBackToTheHut()
    {
        var reference = StonecuttingWorld.World(0x4d, out _);
        TickUntil(reference, CarriesAStone, 6000, "a stonecutter carrying a stone");
        var game = StonecuttingWorld.World(0x4d, out _);

        var problem = Step("fast-forward stonecutter carrying max 6000").Run(game, Unread);

        problem.Should().BeNull();
        game.TickCount.Should().Be(reference.TickCount);
        CarriesAStone(game).Should().BeTrue();
    }

    // The sawmiller holds the plank from the tick he stops sawing: in the door (state 0xb) where the flag has no room, and on the
    // step out of it (state 5 before 0xd).
    static bool CarriesAPlank(Game game) =>
        game.Settlers.Any(s =>
            s.Job == new Sawmiller() && s.Activity is StepsOutWithGood or WaitsOutStep { Then: PutsDownGood }
        );

    // A sawmill with a log laid at the castle's flag, its sawmiller waiting inside (the world of SawmillWorld).
    static Game SawmillWithALog()
    {
        var (game, _) = SawmillWorld.World();
        SawmillWorld.SawmillerInside(game);
        game.Flags[0].Places[0].Lay(Good.Log, null, null);
        game.Flags[0].MarkGoodsTurnDue();

        return game;
    }

    [TestMethod]
    public void ASawmillerCarriesThePlankOutOfTheSawmill()
    {
        var reference = SawmillWithALog();
        TickUntil(reference, CarriesAPlank, 12000, "a sawmiller carrying a plank");
        var game = SawmillWithALog();

        var problem = Step("fast-forward sawmiller carrying max 12000").Run(game, Unread);

        problem.Should().BeNull();
        game.TickCount.Should().Be(reference.TickCount);
        CarriesAPlank(game).Should().BeTrue();
    }

    [TestMethod]
    public void ABuilderIsInStateNineAtTheFirstTickItBuilds()
    {
        static bool Builds(Game game) => game.Settlers.Any(s => s.Job == new Builder() && s.Activity.Code == 9);
        var (reference, _) = BuilderWorld.World();
        TickUntil(reference, Builds, 3000, "a builder in state 9");
        var (game, _) = BuilderWorld.World();

        var problem = Step("fast-forward builder state 9 max 3000").Run(game, Unread);

        problem.Should().BeNull();
        game.TickCount.Should().Be(reference.TickCount);
        Builds(game).Should().BeTrue();
    }

    [TestMethod]
    public void AnUnknownJobNameIsRefusedWithTheNamesTheTableHolds()
    {
        var problem = Problem("fast-forward chef state 1 max 5");

        problem.Should().StartWith("play/t.play line 1: 'chef' is not a job name, use ");
        foreach (var name in new[] { "carrier", "digger", "builder", "woodcutter", "stonecutter", "forester" })
        {
            problem.Should().Contain(name);
        }
    }

    [TestMethod]
    public void OnlyACarriersLoadedRoadWalkAndAFreeWalkBackCarryingCarryAGood()
    {
        var road = new Heading { Value = 0 };
        var load = new Load { Good = Good.Log, Destination = 0 };
        new WalksRoad { Load = load, Heading = road }
            .Carries.Should()
            .BeTrue();
        new WalksRoad { Load = null, Heading = road }
            .Carries.Should()
            .BeFalse();
        new WalksRoad
        {
            Load = new Load { Good = Good.None, Destination = 0 },
            Heading = road,
        }
            .Carries.Should()
            .BeFalse();
        new WalksFree
        {
            Trip = new Trip
            {
                Remaining = default,
                Purpose = new BackToHut { Carrying = true },
            },
        }
            .Carries.Should()
            .BeTrue();
        new WalksFree
        {
            Trip = new Trip
            {
                Remaining = default,
                Purpose = new BackToHut { Carrying = false },
            },
        }
            .Carries.Should()
            .BeFalse();
        new WaitsInCastle().Carries.Should().BeFalse();
    }

    [TestMethod]
    [DataRow("17")]
    [DataRow("0x11")]
    [DataRow("0X11")]
    public void AStateTakesDecimalOrHex(string written)
    {
        ((FastForwardJobStep)Step($"fast-forward woodcutter state {written} max 1")).State.Should().Be(17);
    }

    [TestMethod]
    public void AFailureNamesTheStepAsWritten()
    {
        var game = WoodcuttingWorld.World(true, out _);

        var problem = Step("fast-forward woodcutter state 17 max 0").Run(game, Unread);

        problem.Should().Be("fast-forward woodcutter state 17 max 0: not reached after 0:00.00 (0 ticks)");
    }

    [TestMethod]
    public void AfterAFastForwardNoTickIsDueUntilTheNextShotIsTaken()
    {
        var game = WoodcuttingWorld.World(true, out _);
        var pacer = new TickPacer();

        var problem = Step("fast-forward woodcutter state 0x11 max 5000").Apply(game, true, pacer, Unread);

        problem.Should().BeNull();
        pacer.Due(2).Should().Be(0, because: "the held game ticks no frame");
        pacer.Due(2).Should().Be(0, because: "and no later frame either");
        pacer.ShotTaken();
        pacer.Due(0.3).Should().Be(3, because: "after the shot the game runs on, the held time not counted");
    }

    [TestMethod]
    public void AFastForwardRunsItsTicksInAPauseAndTheGameStaysPausedAfterTheShot()
    {
        var game = WoodcuttingWorld.World(true, out _);
        var start = game.TickCount;
        var pacer = new TickPacer();
        pacer.TogglePause();

        var problem = Step("fast-forward woodcutter state 0x11 max 5000").Apply(game, true, pacer, Unread);
        pacer.ShotTaken();

        problem.Should().BeNull();
        game.TickCount.Should().BeGreaterThan(start);
        pacer.Paused.Should().BeTrue();
        pacer.Due(2).Should().Be(0);
    }

    [TestMethod]
    public void TheMapViewRefusesTheStepAndHoldsNothing()
    {
        var pacer = new TickPacer();
        var run = new PlayRun(
            PlayScript.Parse("fast-forward woodcutter carrying max 5", "play/t.play"),
            () =>
                new PlayState
                {
                    CameraX = 5,
                    CameraY = 6,
                    Zoom = 1f,
                    Seed = "1",
                    Size = 1,
                },
            Path.Combine(Path.GetTempPath(), "ff-unused"),
            step => step is FastForwardStep f ? f.Apply(null, false, pacer, Unread) : null
        );

        run.Advance(1);

        run.Finished.Should().BeTrue();
        run.Problems.Single().Should().Be("play/t.play line 1: fast-forward needs the game view, use --game-view");
        pacer.Due(0.3).Should().Be(3);
    }

    [TestMethod]
    public void AGameViewWithNoGameRefusesTheStep()
    {
        var problem = Step("fast-forward woodcutter carrying max 5").Apply(null, true, new TickPacer(), Unread);

        problem.Should().Be("fast-forward: no game is running");
    }

    [TestMethod]
    [DataRow("fast-forward woodcutter state zz max 5", "'zz' is not a whole number of zero or more")]
    [DataRow("fast-forward woodcutter state -1 max 5", "'-1' is not a whole number of zero or more")]
    [DataRow("fast-forward woodcutter state 0x max 5", "'0x' is not a whole number of zero or more")]
    [DataRow("fast-forward woodcutter carrying max -3", "'-3' is not a whole number of zero or more")]
    [DataRow("fast-forward woodcutter state 1", Usage)]
    [DataRow("fast-forward woodcutter state 1 max", Usage)]
    [DataRow("fast-forward woodcutter carrying", Usage)]
    [DataRow("fast-forward woodcutter sleeping 3 max 2", Usage)]
    [DataRow("fast-forward", Usage)]
    public void AMalformedStepIsAScriptProblemAndNeverAThrow(string text, string reason)
    {
        Problem(text).Should().Be("play/t.play line 1: " + reason);
    }

    [TestMethod]
    public void TheGameStopsAtTheFirstTickTheConditionHolds()
    {
        var first = FirstCut();
        var game = WoodcuttingWorld.World(true, out _);
        var start = game.TickCount;

        var problem = Step("fast-forward woodcutter state 0x11 max 5000").Run(game, Unread);

        problem.Should().BeNull();
        game.TickCount.Should().Be(first);
        game.TickCount.Should().BeGreaterThan(start);
    }

    [TestMethod]
    public void AConditionThatHoldsAlreadyRunsNoTick()
    {
        var game = WoodcuttingWorld.World(true, out _);
        Step("fast-forward woodcutter state 0x11 max 5000").Run(game, Unread);
        var at = game.TickCount;

        var problem = Step("fast-forward woodcutter state 0x11 max 5000").Run(game, Unread);

        problem.Should().BeNull();
        game.TickCount.Should().Be(at);
    }

    [TestMethod]
    public void ReachingTheLimitFailsNamingTheStepAndTheTicks()
    {
        var game = WoodcuttingWorld.World(true, out _);
        var start = game.TickCount;

        var problem = Step("fast-forward woodcutter state 0x11 max 3").Run(game, Unread);

        problem.Should().Be("fast-forward woodcutter state 0x11 max 3: not reached after 0:00.24 (3 ticks)");
        game.TickCount.Should().Be(start + 3);
    }

    [TestMethod]
    public void AWoodcutterCarriesTheLogOnTheWayBackToTheHut()
    {
        var game = WoodcuttingWorld.World(true, out _);

        var problem = Step("fast-forward woodcutter carrying max 6000").Run(game, Unread);

        problem.Should().BeNull();
        game.Flags[3].Places.All(place => place.IsEmpty).Should().BeTrue(because: "the log is not on the flag yet");
    }

    [TestMethod]
    public void ACarrierCarriesAGoodOnItsRoad()
    {
        var game = WoodcuttingWorld.World(true, out _);

        var problem = Step("fast-forward carrier carrying max 6000").Run(game, Unread);

        problem.Should().BeNull();
        game.Settlers.Any(s => s is { Job: Carrier, Activity: WalksRoad { Load: not null } }).Should().BeTrue();
    }

    // What a play run observes of the game alone: its ticks and the castle's logs.
    static PlayState Observed(Game game) =>
        new()
        {
            CameraX = 0,
            CameraY = 0,
            Zoom = 1,
            Seed = "",
            Size = 1,
            Ticks = game.TickCount,
            Logs = game.CastleStock.Logs,
        };

    [TestMethod]
    public void AnUntilStepReadsAnExpectCondition()
    {
        var step = UntilStep("fast-forward until logs >= 5 max 9000");

        step.Until.Should()
            .Be(
                new ExpectStep
                {
                    Line = 1,
                    Field = "logs",
                    Op = ">=",
                    Value = "5",
                }
            );
        step.MaxTicks.Should().Be(9000);
    }

    [TestMethod]
    public void AnUntilStepReadsACountCondition()
    {
        var step = UntilStep("fast-forward until count carrier = 2 max 9000");

        step.Until.Should().BeAssignableTo<ExpectCountStep>();
        ((ExpectCountStep)step.Until).Count.Should().Be(2);
    }

    [TestMethod]
    public void AnUntilStepRefusesAFieldTheTicksDoNotChange()
    {
        Problem("fast-forward until zoom = 2 max 10")
            .Should()
            .Be("play/t.play line 1: 'zoom' does not change with the ticks, use a game field");
    }

    [TestMethod]
    public void AnUntilStepOnAnUnknownFieldListsOnlyTheGameFields()
    {
        Problem("fast-forward until nosuch >= 1 max 5")
            .Should()
            .Be(
                "play/t.play line 1: unknown field 'nosuch', use ticks, time, logs, planks, stones, fish, pigs, meat, grain, flour, bread, knights, swords, shields, flag-goods:<column>,<row>"
            );
    }

    [TestMethod]
    [DataRow("fast-forward until count carrier = max 5", "'expect-count' takes 3 arguments, found 2")]
    [DataRow("fast-forward until count carrier = x max 5", "'x' is not a whole number of zero or more")]
    public void AnUntilStepRefusesAMalformedCondition(string text, string reason)
    {
        Problem(text).Should().StartWith("play/t.play line 1: " + reason);
    }

    [TestMethod]
    public void AnUntilStepWithoutItsLimitIsTheUsage()
    {
        Problem("fast-forward until logs >= 5").Should().Contain(Usage);
    }

    [TestMethod]
    public void AnUntilStepOnAGameFieldListsNoThingsAndRunsUntilTheLogReachesTheCastle()
    {
        var game = WoodcuttingWorld.World(true, out _);
        var logs = game.CastleStock.Logs;
        var asked = new System.Collections.Generic.List<bool>();

        var problem = Step($"fast-forward until logs >= {logs + 1} max 20000")
            .Run(
                game,
                things =>
                {
                    asked.Add(things);

                    return Observed(game);
                }
            );

        problem.Should().BeNull();
        game.CastleStock.Logs.Should().Be(logs + 1);
        asked.Should().NotBeEmpty();
        asked.All(things => !things).Should().BeTrue(because: "no tick lists the things");
    }

    [TestMethod]
    public void AnUntilFlagGoodsStepStopsAtTheFirstTickTheFlagHoldsTheCount()
    {
        static bool Holds(Game game) => game.Flags[3].Places.Any(place => !place.IsEmpty);
        var reference = WoodcuttingWorld.World(true, out _);
        while (!Holds(reference))
        {
            reference.Tick();
        }

        var game = WoodcuttingWorld.World(true, out _);
        var flag = game.Flags[3];

        var problem = Step($"fast-forward until flag-goods:{flag.X},{flag.Y} = 1 max 6000")
            .Run(
                game,
                _ =>
                    Observed(game) with
                    {
                        FlagGoods = ObjectDraws
                            .FlagGoodsOf(game)
                            .ToDictionary(e => e.Key, e => e.Value.Count(good => !good.IsNone)),
                    }
            );

        problem.Should().BeNull();
        game.TickCount.Should().Be(reference.TickCount);
    }

    // What a play run observes of the game with its things listed where the condition asks for them.
    static PlayState Listing(Game game, bool things, System.Collections.Generic.List<bool> asked)
    {
        asked.Add(things);

        return Observed(game) with
        {
            Things = things ? Thing.Of(game, null) : null,
        };
    }

    [TestMethod]
    public void AnUntilCountSeesTheThingsAtEachTickAndStopsAtTheFirstTickTheCountHolds()
    {
        var first = FirstCut();
        var game = WoodcuttingWorld.World(true, out _);
        var asked = new System.Collections.Generic.List<bool>();

        var problem = Step("fast-forward until count cuts-tree >= 1 max 5000")
            .Run(game, things => Listing(game, things, asked));

        problem.Should().BeNull();
        game.TickCount.Should().Be(first);
        asked.All(things => things).Should().BeTrue(because: "every tick lists the things");
    }

    [TestMethod]
    public void AnUntilCountBelowStopsWhenTheCountDropsAndNotAtOnce()
    {
        var game = WoodcuttingWorld.World(true, out _);
        Step("fast-forward woodcutter state 0x11 max 5000").Run(game, Unread);
        var cutting = game.TickCount;
        var asked = new System.Collections.Generic.List<bool>();

        var problem = Step("fast-forward until count cuts-tree < 1 max 5000")
            .Run(game, things => Listing(game, things, asked));

        problem.Should().BeNull();
        game.TickCount.Should().BeGreaterThan(cutting);
        Cutting(game).Should().BeFalse();
    }

    [TestMethod]
    public void AnExpectReadsNoThingsAndAnExpectCountDoes()
    {
        UntilStep("fast-forward until logs >= 5 max 1").Until.ReadsThings.Should().BeFalse();
        UntilStep("fast-forward until count carrier = 2 max 1").Until.ReadsThings.Should().BeTrue();
    }

    [TestMethod]
    public void AnUntilConditionThatHoldsAlreadyRunsNoTickAndBuildsOneState()
    {
        var game = WoodcuttingWorld.World(true, out _);
        var start = game.TickCount;
        var asked = new System.Collections.Generic.List<bool>();

        var problem = Step($"fast-forward until logs >= {game.CastleStock.Logs} max 5000")
            .Run(game, things => Listing(game, things, asked));

        problem.Should().BeNull();
        game.TickCount.Should().Be(start);
        asked.Should().HaveCount(1);
    }

    [TestMethod]
    public void AnUntilMissNamesTheStepAndTheTicks()
    {
        var game = WoodcuttingWorld.World(true, out _);

        var problem = Step("fast-forward until logs >= 99 max 3").Run(game, _ => Observed(game));

        problem.Should().Be("fast-forward until logs >= 99 max 3: not reached after 0:00.24 (3 ticks)");
    }

    [TestMethod]
    public void TheMapViewAndAMissingGameRefuseAnUntilStepBeforeAnyStateIsBuilt()
    {
        var step = Step("fast-forward until logs >= 5 max 5");
        var built = 0;
        PlayState State(bool things)
        {
            built++;

            return new PlayState
            {
                CameraX = 0,
                CameraY = 0,
                Zoom = 1,
                Seed = "",
                Size = 1,
            };
        }

        step.Apply(WoodcuttingWorld.World(true, out _), false, new TickPacer(), State)
            .Should()
            .Be("fast-forward needs the game view, use --game-view");
        step.Apply(null, true, new TickPacer(), State).Should().Be("fast-forward: no game is running");
        built.Should().Be(0);
    }
}
