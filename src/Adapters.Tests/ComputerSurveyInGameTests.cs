using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The computer opponent's survey inside a game made by GameFactory (docs/rules/computer-survey.md): the factory hands it the game's draws, its flag
// table, and the castle test, hands the opponent's state the start stock level of the setup, and refuses a computer game that lacks the counter table.
// No emulator recording holds a whole game, so the survey of the game is compared with what ComputerOpponent.Survey gives for the same world and the
// same generator state (ComputerSurveyTests compares that survey with the emulator).
[TestClass]
public sealed class ComputerSurveyInGameTests
{
    // Phases 1 to 32 of the first cycle: the computer player 1 is surveyed in the phases 1, 5, 9, 13, 17, 21, 25, and 29, and the routines of the
    // phases 33 to 48 (which draw) have not run yet.
    const int TicksOfTheFirstCycle = 32;

    // The flat grass map of the layout seed 1234567812345678, which holds no object: the object pass draws nothing on it, so the survey's draws are the
    // only draws of the first cycle.
    static Map FlatMap() => Layout.Read(LayoutText.Text(), "t").Layout!.BuildMap();

    static PlayerSetup Computer(byte level = 0) =>
        new()
        {
            Player = 1,
            StockLevel = level,
            Computer = new ComputerPlayer
            {
                Character = new Character { Value = 3 },
                Intelligence = new Intelligence { Value = 20 },
            },
        };

    // A game on the flat map with a computer player 1 and no castle yet: before a castle stands the survey judges the land of nobody, where the
    // evaluator names castle sites. No settler of a castle draws, so the survey's draws are the only draws of the first cycle.
    static Game Started(PlayerSetup computer)
    {
        var map = FlatMap();

        return GameFactory.Create(
            MadeProgram.MadeTables(),
            map,
            setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, computer] }
        );
    }

    [TestMethod]
    public void AComputerPlayerTakesTheStartStockLevelOfItsSetup()
    {
        var game = Started(Computer(12));

        game.Players.FieldsOf(1)!.StartStock.Should().Be(12);
    }

    [TestMethod]
    public void AComputerPlayerWhoseSetupNamesNoLevelStartsAtLevel0()
    {
        var game = Started(Computer());

        game.Players.FieldsOf(1)!.StartStock.Should().Be(0);
    }

    [TestMethod]
    public void AGameWithAComputerPlayerAndNoObjectCounterTableIsRefused()
    {
        var map = FlatMap();

        var create = () =>
            GameFactory.Create(
                MadeProgram.MadeTables(withoutObjectCounters: true),
                map,
                setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, Computer()] }
            );

        create.Should().Throw<ArgumentException>().WithMessage("*object counter*");
    }

    [TestMethod]
    public void AGameWithNoComputerPlayerNeedsNoObjectCounterTable()
    {
        var map = FlatMap();

        var create = () => GameFactory.Create(MadeProgram.MadeTables(withoutObjectCounters: true), map);

        create.Should().NotThrow();
    }

    [TestMethod]
    public void TheSurveyRunsInTheGameWithTheGamesDrawsAndLeavesItsCounters()
    {
        var game = Started(Computer(12));
        var start = game.RandomState;
        // The reference world ticks beside the game, with player 1 an economy player so that nothing surveys in it; the survey runs on it by hand, after
        // the passes in which the game surveys (the passes' map changes come before the survey, and a game with no castle changes none after it).
        var world = Started(new PlayerSetup { Player = 1 });
        var blocks = new PlayerBlocks(
            world.Tables.MilitaryDefaults,
            new GameStart { Players = [new PlayerSetup { Player = 0 }, Computer(12)] },
            characters: world.Tables.Characters
        );
        var draws = new GeneratorDraws(start);
        var survey = new ComputerOpponent(
            blocks,
            world.Map,
            (BuildingTable)world.Buildings,
            world.Flags,
            world.Tables,
            draws,
            _ => false
        );

        var surveys = 0;
        for (var tick = 0; tick < TicksOfTheFirstCycle; tick++)
        {
            game.Tick();
            world.Tick();
            if (world.PassPhase < TicksOfTheFirstCycle && (world.PassPhase & 3) == 1)
            {
                survey.Survey(1);
                surveys++;
            }

            game.RandomState.Should().Be(draws.Generator, $"after tick {tick + 1}, phase {world.PassPhase}");
        }

        surveys.Should().Be(8);
        game.RandomState.Should().NotBe(start);
        // The flat map holds no object and the counter table is made up, so the survey's counters hold the terrain's counts only and the goal lists stay
        // empty (a goal's product is 0 without the counts of objects); the counters of the game and of the reference are the survey's trace.
        Words(game.Players.FieldsOf(1)!.Counters)
            .Should()
            .Contain(word => word != 0)
            .And.Equal(Words(blocks.FieldsOf(1)!.Counters));
        Entries(game.Players.GoalsOf(1)!).Should().Equal(Entries(blocks.GoalsOf(1)!));
    }

    static ushort[] Words(OpponentCounters counters) =>
        [
            .. Enumerable
                .Range(0, OpponentCounters.Arrays)
                .SelectMany(array =>
                    Enumerable.Range(0, OpponentCounters.ArrayWords).Select(word => counters[array, word])
                ),
        ];

    static (int Goal, int Entry, ushort Score, int X, int Y)[] Entries(GoalLists lists) =>
        [
            .. Enumerable
                .Range(0, GoalLists.Goals)
                .SelectMany(goal =>
                    Enumerable
                        .Range(0, GoalLists.Entries)
                        .Select(entry => (goal, entry, lists[goal, entry]))
                        .Where(held => held.Item3.Score != 0)
                        .Select(held => (held.goal, held.entry, held.Item3.Score, held.Item3.X, held.Item3.Y))
                ),
        ];
}
