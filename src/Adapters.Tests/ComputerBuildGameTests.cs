using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The build task (docs/rules/computer-build.md) in a game: a computer player with a castle on flat land runs the executor's rotation, and the task places
// what its needs choose through the player's commands.
[TestClass]
public sealed class ComputerBuildGameTests
{
    static Game FlatGame()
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
            setup: new GameStart
            {
                Players =
                [
                    new PlayerSetup { Player = 0 },
                    new PlayerSetup
                    {
                        Player = 1,
                        Computer = new ComputerPlayer
                        {
                            Character = new Character { Value = 1 },
                            Intelligence = new Intelligence { Value = 20 },
                        },
                    },
                ],
            }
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
                "test"
            )
            .Should()
            .BeTrue();

        return game;
    }

    [TestMethod]
    public void TheTaskTriesTheSitesOfTheChosenGoalAndChangesNothingWhereNoneSuits()
    {
        var game = FlatGame();
        var goals = game.Players.GoalsOf(1)!;
        (int X, int Y)[] sites = [(12, 4), (12, 6), (13, 8), (17, 8), (18, 4), (11, 5), (19, 6), (14, 9)];
        foreach (var (x, y) in sites)
        {
            goals.Record(2, 0xfff0, x, y);
        }

        for (var tick = 0; tick < 4000; tick++)
        {
            game.Tick();
        }

        // The need of the woodcutter's goal is 0xffff, the task takes the best site of its list for each try and clears its score, and the flat land
        // without a tree weighs every one at 0 (the rescore), so no site is placed, no flag, no road, and the threshold stays 0.
        game.Players.FieldsOf(1)!.Needs[1].Should().Be(ushort.MaxValue);
        Enumerable
            .Range(0, GoalLists.Entries)
            .Select(entry => goals[2, entry].Score)
            .Should()
            .OnlyContain(score => score == 0);
        game.Buildings.Count(building => !building.IsFree && building.Player == 1)
            .Should()
            .Be(1, because: "only the castle stands");
        game.Network.Roads.Count.Should().Be(0);
        game.Players.FieldsOf(1)!.BuildThreshold.Should().Be(0);
    }
}
