using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The cycle of passes of a game with a computer player (docs/rules/timing.md, "Phases 33 to 48"): 49 phases where the original's player setup finds a
// computer player, and 33, with the draws of the game as they were, in every other game.
[TestClass]
public sealed class ComputerPassTests
{
    static PlayerSetup Computer(int player, int intelligence) =>
        new()
        {
            Player = player,
            Computer = new ComputerPlayer
            {
                Character = new Character { Value = 1 },
                Intelligence = new Intelligence { Value = intelligence },
            },
        };

    static Game GameOf(params PlayerSetup[] players) =>
        GameFactory.Create(
            MadeProgram.MadeTables(),
            new Map(MapSize.Offered[0]),
            setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, .. players] }
        );

    static List<int> PhasesOver(Game game, int ticks)
    {
        var phases = new List<int>();
        for (var tick = 0; tick < ticks; tick++)
        {
            game.Tick();
            phases.Add(game.PassPhase);
        }

        return phases;
    }

    static ulong DigestOf(params PlayerSetup[] players) =>
        GameFactory
            .Create(
                MadeProgram.MadeTables(),
                new Map(MapSize.Offered[0]),
                digest: new GameDigest(),
                setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, .. players] }
            )
            .Digest();

    static PlayerSetup ComputerOf(int character, int intelligence) =>
        new()
        {
            Player = 1,
            Computer = new ComputerPlayer
            {
                Character = new Character { Value = character },
                Intelligence = new Intelligence { Value = intelligence },
            },
        };

    public TestContext? TestContext { get; set; }

    // The timing row of the opponent's cost: a game with three computer players over one cycle of 49 passes against the same game with none.
    // It is a guard rail and no benchmark: the bound is wide, so a slow machine passes, and a pass that costs a hundred times the game's own
    // fails. Both times go to the test output.
    [TestMethod]
    public void ACycleOfPassesOfAGameWithThreeComputerPlayersCostsWithinAWideBoundOfOneWithNone()
    {
        const int Cycle = 49;
        var computers = new[] { Computer(1, 20), Computer(2, 20), Computer(3, 20) };
        var none = GameOf();
        var three = GameOf(computers);
        // The first cycle of each game is a warm-up: the second is the one timed.
        PhasesOver(none, Cycle);
        PhasesOver(three, Cycle);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        PhasesOver(none, Cycle);
        var baseline = watch.Elapsed;
        watch.Restart();
        PhasesOver(three, Cycle);
        var withComputers = watch.Elapsed;

        TestContext?.WriteLine(
            $"49 passes: no computer player {baseline.TotalMilliseconds} ms, three {withComputers.TotalMilliseconds} ms"
        );
        withComputers.Should().BeLessThan(baseline * 100 + System.TimeSpan.FromSeconds(2));
    }

    [TestMethod]
    public void TheDigestOfAGameWithAComputerPlayerFollowsItsCharacterAndItsIntelligence()
    {
        var digest = DigestOf(ComputerOf(3, 20));

        DigestOf(ComputerOf(3, 20)).Should().Be(digest);
        DigestOf(ComputerOf(4, 20)).Should().NotBe(digest);
        DigestOf(ComputerOf(3, 21)).Should().NotBe(digest);
    }

    [TestMethod]
    public void TheDigestOfAGameWithAComputerPlayerFollowsItsGoalLists()
    {
        var game = GameFactory.Create(
            MadeProgram.MadeTables(),
            new Map(MapSize.Offered[0]),
            digest: new GameDigest(),
            setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, ComputerOf(3, 20)] }
        );
        var before = game.Digest();

        game.Players.GoalsOf(1)!.Record(27, 9, 2, 3);

        game.Digest().Should().NotBe(before);
    }

    // Each change is one word of the computer player's executor state, its countdowns, or its site lists, and the digest must follow it.
    public static IEnumerable<object[]> OpponentChanges =>
        new (string, System.Action<OpponentFields, ComputerCountdowns>)[]
        {
            ("executor count", (fields, _) => fields.ExecutorCount = 24),
            ("plank sum", (fields, _) => fields.PlankSum = 3),
            ("stone sum", (fields, _) => fields.StoneSum = 3),
            ("goal timer", (fields, _) => fields.GoalTimers[24] = 5),
            ("need", (fields, _) => fields.Needs[24] = 5),
            ("build threshold", (fields, _) => fields.BuildThreshold = 5),
            ("military level", (fields, _) => fields.MilitaryLevel = 5),
            ("road mode", (fields, _) => fields.Road.Mode = 5),
            ("road limit", (fields, _) => fields.Road.Limit = 5),
            ("road threshold", (fields, _) => fields.Road.Threshold = 5),
            ("road refill", (fields, _) => fields.Road.Refill = 5),
            ("road result", (fields, _) => fields.Road.Result = 5),
            ("census ratio", (fields, _) => fields.Ratios[20] = 5),
            ("review cursor", (fields, _) => fields.ReviewCursor = 7),
            ("census waiting", (fields, _) => fields.Waiting[26] = 5),
            ("census stock", (fields, _) => fields.Stock[25] = 5),
            ("site entry mark", (fields, _) => fields.Sites.All[6].Entries[71].Mark = 1),
            ("site entry column", (fields, _) => fields.Sites.All[0].Entries[0].X = 7),
            ("site entry row", (fields, _) => fields.Sites.All[3].Entries[7].Y = 7),
            ("first countdown", (_, countdowns) => countdowns.First = 9),
            ("second countdown", (_, countdowns) => countdowns.Second = 9),
            ("surge countdown", (_, countdowns) => countdowns.Surge = 9),
            ("surge runs", (_, countdowns) => countdowns.SurgeRuns = true),
            ("surge early", (_, countdowns) => countdowns.SurgeEarly = true),
            ("surge late", (_, countdowns) => countdowns.SurgeLate = true),
        }.Select(change => new object[] { change.Item1, change.Item2 });

    [TestMethod]
    [DynamicData(nameof(OpponentChanges))]
    public void TheDigestOfAGameWithAComputerPlayerFollowsEachWordOfItsExecutorStateCountdownsAndSiteLists(
        string word,
        System.Action<OpponentFields, ComputerCountdowns> change
    )
    {
        var game = GameFactory.Create(
            MadeProgram.MadeTables(),
            new Map(MapSize.Offered[0]),
            digest: new GameDigest(),
            setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, ComputerOf(3, 20)] }
        );
        var before = game.Digest();

        change(game.Players.FieldsOf(1)!, game.Players.Countdowns(1));

        game.Digest().Should().NotBe(before, because: word);
    }

    [TestMethod]
    public void TheCauseASinkCommandCarriesIsHistoryOnlyAndNoDigestOfTheGameReadsIt()
    {
        ulong DigestAfter(string cause)
        {
            var map = new Map(MapSize.Offered[0]);
            for (var index = 0; index < map.Count; index++)
            {
                map.At(index).Height = 1;
                map.At(index).Upper = Terrain.Lowland;
                map.At(index).Lower = Terrain.Lowland;
            }

            var game = GameFactory.Create(
                MadeProgram.MadeTables(),
                map,
                digest: new GameDigest(),
                setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, ComputerOf(3, 20)] }
            );
            game.Sink.Send(
                    new Command
                    {
                        Tick = 0,
                        Player = 1,
                        Kind = CommandKind.PlaceCastle,
                        X = 15,
                        Y = 5,
                    },
                    cause
                )
                .Should()
                .BeTrue();

            return game.Digest();
        }

        DigestAfter("goal-a").Should().Be(DigestAfter("goal-b"));
    }

    [TestMethod]
    public void TheDigestOfAGameWithNoComputerPlayerReadsNoOpponentState()
    {
        var game = GameFactory.Create(
            MadeProgram.MadeTables(),
            new Map(MapSize.Offered[0]),
            digest: new GameDigest(),
            setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, new PlayerSetup { Player = 1 }] }
        );
        var before = game.Digest();

        game.Players.Countdowns(1).Surge = 9;

        game.Digest().Should().Be(before);
    }

    [TestMethod]
    public void TheDigestOfAGameWithAnEconomyPlayerAndNoComputerPlayerIsNotTheOneOfAGameWithAComputerPlayer()
    {
        DigestOf(new PlayerSetup { Player = 1 }).Should().NotBe(DigestOf(ComputerOf(1, 0)));
    }

    [TestMethod]
    public void AGameWithAComputerPlayerRunsPhasesAbove32AndNeverPast48()
    {
        var phases = PhasesOver(GameOf(Computer(1, 20)), 400);

        phases.Max().Should().BeInRange(33, 48);
    }

    [TestMethod]
    public void AGameWithNoComputerPlayerKeeps33PhasesAndMakesNoDraw()
    {
        var game = GameOf();
        var start = game.RandomState;

        var phases = PhasesOver(game, 100);

        phases.Take(34).Should().Equal(Enumerable.Range(1, 32).Append(0).Append(1));
        game.RandomState.Should().Be(start);
    }

    [TestMethod]
    public void AGameWithASecondPartyKeeps33PhasesAndMakesNoDraw()
    {
        var game = GameOf(new PlayerSetup { Player = 1, SecondParty = true });
        var start = game.RandomState;

        var phases = PhasesOver(game, 100);

        phases.Max().Should().Be(32);
        game.RandomState.Should().Be(start);
    }

    [TestMethod]
    public void TheGeneratorIsDrawnOnlyByTheComputerPlayersPhases()
    {
        var game = GameOf(Computer(1, 40));
        var start = game.RandomState;

        PhasesOver(game, 32);

        game.RandomState.Should().Be(start);
    }

    [TestMethod]
    public void ADrawBelowTheThresholdLeavesThePhaseWhereTheComputerPlayersRoutineRan()
    {
        // Intelligence 40 gives the threshold 65535: every draw but 65535 gives the executor its turn. Phase 33 is player 0's routine, which draws
        // nothing, so the pass goes on to phase 34, player 1's routine, whose draw stops it there. The next pass starts at 35 and goes round the
        // routines of players 2, 3, and 0 to player 1's at 38, and the one after that to 42.
        var game = GameOf(Computer(1, 40));

        var phases = PhasesOver(game, 35);

        phases.Skip(32).Should().Equal(34, 38, 42);
    }
}
