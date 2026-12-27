using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Transport;

// A water road that is taken down, lost, or split against the emulator (boatman-removals.txt, the verb remove of
// tools/GhidraDump/emulate.py): the boatman's way ashore (states 0x1a and 0x1b), the goods of the road, and a flag put on it.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class BoatmanRemovalTests
{
    const string Fixture = "boatman-removals.txt";

    public static IEnumerable<object[]> Scenarios =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheBoatmanOfARoadThatGoesComesAshoreAsTheOriginalsDoes(string name) =>
        RemovalReplay.Replay(
            Fixture,
            name,
            (kind, nodeClass) =>
                kind switch
                {
                    'p' => [CommandKind.PlaceFlag],
                    'r' => [CommandKind.RemoveRoad],
                    'f' => RemovalReplay.CommandOfClass(nodeClass) is { } command ? [command] : [],
                    'd' => [CommandKind.BuildRoad],
                    _ => [],
                },
            // A flag the original refuses changes nothing: its line lists no map byte.
            line => line["click"].StartsWith("p@", StringComparison.Ordinal) && !line.ContainsKey("m")
        );

    // The castle and the water road of the scenario split-refused, built by a person or by a computer player. The flag 19,1
    // holds the water road alone; a computer player takes a flag down by the same command as a person.
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public void AFlagWithAWaterRoadIsNotTakenDown(int player)
    {
        var parts = "remove:1:1234,5678,9ABC".Split(':');
        var game = GameFactory.Create(
            TestProgram.Tables(),
            RemovalGame.MapOf(parts),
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
                            Intelligence = new Intelligence { Value = 40 },
                        },
                    },
                ],
            }
        );
        Apply(
            new Command
            {
                Tick = 0,
                Player = player,
                Kind = CommandKind.PlaceCastle,
                X = 15,
                Y = 25,
            }
        );
        Apply(
            new Command
            {
                Tick = 0,
                Player = player,
                Kind = CommandKind.PlaceFlag,
                X = 19,
                Y = 26,
            }
        );
        Apply(
            new Command
            {
                Tick = 0,
                Player = player,
                Kind = CommandKind.PlaceFlag,
                X = 19,
                Y = 1,
            }
        );
        Apply(
            new Command
            {
                Tick = 0,
                Player = player,
                Kind = CommandKind.BuildRoad,
                X = 19,
                Y = 26,
                Directions = [.. "321212223".Select(step => step - '0')],
            }
        );
        var flags = game.Flags.Count;
        game.Map.At(19, 1).Roads.IsEmpty.Should().BeFalse(because: "the water road was built");

        Apply(
            new Command
            {
                Tick = 0,
                Player = player,
                Kind = CommandKind.RemoveFlag,
                X = 19,
                Y = 1,
            }
        );

        (game.Flags.Count, game.Map.At(19, 1).FlagMark, game.Map.At(19, 1).Roads.IsEmpty)
            .Should()
            .Be((flags, true, false), because: "the original refuses the remove click on a flag of a water road");

        void Apply(Command command)
        {
            game.Enqueue(command with { Tick = game.TickCount });
            game.ApplyCommands();
        }
    }

    // The original's boatman of this scenario rows to and fro on the water for good (docs/rules/carriers.md, "The boatman"); the
    // other finds no flag in reach and rows to a node it drew.
    [TestMethod]
    [DataRow("water-target", 2150)]
    [DataRow("no-flag", 1300)]
    public void ABoatmanWhoseRoadWentStandsOnLandWithin5000Passes(string name, int road)
    {
        var game = GameOf(name, out var clicks);
        for (var pass = 0; pass < road; pass++)
        {
            game.Tick();
        }

        foreach (var node in clicks)
        {
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.RemoveRoad,
                    X = node.X,
                    Y = node.Y,
                }
            );
        }

        game.ApplyCommands();
        var boatman = game.Settlers.Single(settler => settler.Job is Boatman);

        var passes = 0;
        while (passes < 5000 && (boatman.Activity is SeeksShore or RowsToShore || OnTheWater()))
        {
            game.Tick();
            passes++;
        }

        passes.Should().BeInRange(1, 4999, because: "he comes ashore");

        bool OnTheWater() => game.Map.At(boatman.X, boatman.Y).LakeMark;
    }

    // The game of a scenario before its first pass, with the settlers the castle of the scenario holds, and the nodes its clicks name.
    static Game GameOf(string scenario, out List<(int X, int Y)> clicks)
    {
        var command = EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == scenario).Command.Split('#');
        var parts = command[0].Split(':');
        clicks =
        [
            .. parts[10]
                .Split(';')
                .Select(click => click.Split('@')[1].Split(','))
                .Select(node =>
                    (int.Parse(node[0], CultureInfo.InvariantCulture), int.Parse(node[1], CultureInfo.InvariantCulture))
                ),
        ];

        return RemovalGame.Started(parts, RemovalGame.MapOf(parts), settings: command[1..]);
    }
}
