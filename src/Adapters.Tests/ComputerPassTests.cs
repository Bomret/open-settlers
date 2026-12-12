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
