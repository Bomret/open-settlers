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

    static PlayerSetup Computer(byte? level = null) =>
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
    static Game Started(PlayerSetup computer, int stockLevel = 0)
    {
        var map = FlatMap();

        return GameFactory.Create(
            // The counter row of the empty object (code 0, the only object of the flat map) is the word at +0x40, so the searches count every node there.
            MadeProgram.MadeTables(
                objectCounters: new ObjectCounterTable([0x40, .. new byte[ObjectCounterTable.Count - 1]])
            ),
            map,
            stockLevel,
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
    public void AComputerPlayerWhoseSetupNamesNoLevelTakesTheLevelOfTheGamesCastles()
    {
        var game = Started(Computer(), stockLevel: 12);

        game.Players.FieldsOf(1)!.StartStock.Should().Be(12);
    }

    [TestMethod]
    public void ALevelOfTheSetupWinsOverTheLevelOfTheGamesCastles()
    {
        var game = Started(Computer(5), stockLevel: 12);

        game.Players.FieldsOf(1)!.StartStock.Should().Be(5);
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(256)]
    public void AStockLevelOutsideAByteIsRefused(int stockLevel)
    {
        var map = FlatMap();

        var create = () => GameFactory.Create(MadeProgram.MadeTables(), map, stockLevel: stockLevel);

        create.Should().Throw<ArgumentOutOfRangeException>();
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
    public void AGameWithAComputerPlayerAndNoAttackChanceTableIsRefused()
    {
        var map = FlatMap();

        var create = () =>
            GameFactory.Create(
                MadeProgram.MadeTables(withoutAttackChances: true),
                map,
                setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, Computer()] }
            );

        create.Should().Throw<ArgumentException>().WithMessage("*attack chance*");
    }

    [TestMethod]
    public void AGameWithAComputerPlayerAndNoRoadAvoidanceTableIsRefused()
    {
        var map = FlatMap();

        var create = () =>
            GameFactory.Create(
                MadeProgram.MadeTables(withoutRoadAvoidance: true),
                map,
                setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, Computer()] }
            );

        create.Should().Throw<ArgumentException>().WithMessage("*avoidance*");
    }

    [TestMethod]
    public void AGameWithNoComputerPlayerNeedsNoAttackChanceTable()
    {
        var map = FlatMap();

        var create = () => GameFactory.Create(MadeProgram.MadeTables(withoutAttackChances: true), map);

        create.Should().NotThrow();
    }

    [TestMethod]
    public void AGameWithNoComputerPlayerNeedsNoObjectCounterTable()
    {
        var map = FlatMap();

        var create = () => GameFactory.Create(MadeProgram.MadeTables(withoutObjectCounters: true), map);

        create.Should().NotThrow();
    }

    // The castle site of player 1 on the flat map; the first two surveys of its land (the passes 1 and 5) score sites round it.
    const int CastleX = 6;
    const int CastleY = 6;

    static void PlaceCastleOfPlayer1(Game game)
    {
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 1,
                Kind = CommandKind.PlaceCastle,
                X = CastleX,
                Y = CastleY,
            }
        );
        game.ApplyCommands();
    }

    [TestMethod]
    public void TheSurveyRunsInTheGameWithTheGamesDrawsAndLeavesItsCounters()
    {
        RunsTheFirstCycle(withCastle: false);
    }

    // Before player 1's castle stands the survey judges nobody's land; once it stands it judges player 1's land and scores the sites on it, so a
    // castle test that answers false for player 1 (the reference's answer is true) surveys other nodes, draws differently, and fills other lists.
    [TestMethod]
    public void TheSurveyOfAPlayerWithACastleScoresTheSitesOfItsLandWithTheGamesCastleTest()
    {
        var lists = RunsTheFirstCycle(withCastle: true);

        Entries(lists).Should().NotBeEmpty();
    }

    static GoalLists RunsTheFirstCycle(bool withCastle)
    {
        var game = Started(Computer(12));
        var world = Started(new PlayerSetup { Player = 1 });
        if (withCastle)
        {
            PlaceCastleOfPlayer1(game);
            PlaceCastleOfPlayer1(world);
        }

        var start = game.RandomState;
        // With a castle the settlers of its table pass draw from the sixth pass on, and the reference's settlers draw from the world's own generator,
        // so the run stops after the passes 1 and 5, the two surveys before them.
        var ticks = withCastle ? 5 : TicksOfTheFirstCycle;
        // The reference world ticks beside the game, with player 1 an economy player so that nothing surveys in it; the survey runs on it by hand, after
        // the passes in which the game surveys (the passes' map changes come before the survey, and a game with no castle changes none after it).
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
            player => withCastle && player == 1
        );

        var surveys = 0;
        for (var tick = 0; tick < ticks; tick++)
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

        surveys.Should().Be(withCastle ? 2 : 8);
        game.RandomState.Should().NotBe(start);
        // The counters of the game and of the reference are the survey's trace, and so are the goal lists the survey scored.
        Words(game.Players.FieldsOf(1)!.Counters)
            .Should()
            .Contain(word => word != 0)
            .And.Equal(Words(blocks.FieldsOf(1)!.Counters));
        Entries(game.Players.GoalsOf(1)!).Should().Equal(Entries(blocks.GoalsOf(1)!));

        return game.Players.GoalsOf(1)!;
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
