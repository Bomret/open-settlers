using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The wiring of a game with a computer player in the main pass (docs/rules/timing.md, "Phases 33 to 48"): the survey of the per-player update
// of phases 0 to 31, and the wrap of the cycle, where the pass that ends phase 48's routines runs the table slice of phase 0.
[TestClass]
public sealed class ComputerMainPassTests
{
    // A draw no threshold stays above: every computer player's draw of phases 33 to 48 misses, so the executor never takes a pass.
    sealed class NeverBelowDraws : IRandomDraws
    {
        public RandomGenerator Generator => default;

        public ushort Draw() => ushort.MaxValue;
    }

    static PlayerSetup Computer(int player) =>
        new()
        {
            Player = player,
            Computer = new ComputerPlayer
            {
                Character = new Character { Value = 1 },
                Intelligence = new Intelligence { Value = 0 },
            },
        };

    static Game GameOf(System.Action<int>? survey = null) =>
        GameBench.Create(
            MadeProgram.MadeTables(),
            GameBench.Flat(),
            setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, Computer(1), Computer(3)] },
            survey: survey,
            passDraws: new NeverBelowDraws()
        );

    [TestMethod]
    public void TheSurveyRunsForTheComputerPlayerOfAPhaseBelow32AndNowhereElse()
    {
        var calls = new List<(int Phase, int Player)>();
        Game? game = null;
        game = GameOf(player => calls.Add((game!.PassPhase, player)));
        var phases = new List<int>();

        for (var tick = 0; tick < 100; tick++)
        {
            game.Tick();
            phases.Add(game.PassPhase);
        }

        // Players 1 and 3 are computer players: the odd phases below 32 name them, player 0 and player 2 never.
        var expected = phases.Where(phase => phase < 32 && (phase & 3) is 1 or 3).Select(phase => (phase, phase & 3));
        calls.Should().Equal([.. expected]);
        calls.Should().NotBeEmpty();
    }

    [TestMethod]
    public void AMissedDrawWrapsTheCycleFrom32ToPhase0AndTheSamePassRunsThePhase0SlicesBeforePhase1()
    {
        var game = GameOf();
        game.Storages.Allocate(0);
        var settlers = (SettlerTable)game.Settlers;
        // Settlers fill the slots 0 to 31, so each of the 16 slices holds two; each turn of a waiting settler writes its slot in the list
        // of its job, which shows what a pass ran: the last slot of the slice.
        while (settlers.Count < 32)
        {
            settlers.Add(new Settler(new Jobless(), 0, 0, 0, 0, new WaitsInCastle()));
        }

        var phases = new List<int>();
        var waiting = new List<int>();
        for (var tick = 0; tick < 36; tick++)
        {
            game.Roster.ClearWaiting(0, new Jobless());
            game.Tick();
            phases.Add(game.PassPhase);
            waiting.Add(game.Roster.Waiting(0, new Jobless()));
        }

        phases.Skip(30).Take(5).Should().Equal(31, 32, 0, 1, 2);
        // The wrap pass left phase 0, not 33 to 48, and ran the slice of phase 0 (slots 0 and 16, the later one listed), not that of phase 33 & 15 = 1.
        waiting[32].Should().Be(16);
        waiting[33].Should().Be(17);
    }
}
