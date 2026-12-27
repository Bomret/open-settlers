using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Settlers;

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
            // A flag the original refuses changes nothing: a put lists no map byte, and a remove click has the class 0 or 1.
            line =>
                line["click"].StartsWith("p@", StringComparison.Ordinal) && !line.ContainsKey("m")
                || line["click"].StartsWith("f@", StringComparison.Ordinal) && line["class"] is "0" or "1"
        );

    // The castle and the water road of the scenario split-flag-kept, built by a person or by a computer player, who takes a
    // flag down by the same command. Each clicked flag holds two roads to two different flags: a flag on the shore splits the
    // water road (two water roads), and the flag 19,26 holds the land road to the castle and either the water road or a
    // second land road. Only the flag between two land roads is taken down.
    [TestMethod]
    [DataRow(0, "two water roads", 19, 28, false)]
    [DataRow(1, "two water roads", 19, 28, false)]
    [DataRow(0, "a land road and a water road", 19, 26, false)]
    [DataRow(1, "a land road and a water road", 19, 26, false)]
    [DataRow(0, "two land roads", 19, 26, true)]
    [DataRow(1, "two land roads", 19, 26, true)]
    public void TheRemoveClickTakesDownNoFlagOfAWaterRoad(int player, string roads, int x, int y, bool takenDown)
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
        Apply(CommandKind.PlaceCastle, 15, 25);
        Apply(CommandKind.PlaceFlag, 19, 26);
        Apply(CommandKind.BuildRoad, 16, 26, "0501");
        if (roads == "two land roads")
        {
            Apply(CommandKind.PlaceFlag, 21, 26);
            Apply(CommandKind.BuildRoad, 19, 26, "00");
        }
        else
        {
            Apply(CommandKind.PlaceFlag, 19, 1);
            Apply(CommandKind.BuildRoad, 19, 26, "321212223");
            if (roads == "two water roads")
            {
                Apply(CommandKind.PlaceFlag, x, y);
            }
        }

        var mask = game.Map.At(x, y).Roads;
        Enumerable.Range(0, 6).Count(mask.Has).Should().Be(2, because: $"the flag holds {roads}");
        var digest = game.Digest();

        Apply(CommandKind.RemoveFlag, x, y);

        (game.Map.At(x, y).FlagMark, game.Digest() != digest)
            .Should()
            .Be((!takenDown, takenDown), because: $"the flag holds {roads}");

        void Apply(int kind, int column, int row, string? directions = null)
        {
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = player,
                    Kind = kind,
                    X = column,
                    Y = row,
                    Directions = directions is null ? null : [.. directions.Select(step => step - '0')],
                }
            );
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

    // The game of the scenario click-carrying: the boatman carries one of three logs to the sawmill when his road goes. The
    // sawmill's flag asks with a higher rank for the log that is lost, and the next log laid on the castle's flag is sent to it.
    [TestMethod]
    public void TheBuildingOfALostGoodAsksForAnother()
    {
        var game = GameOf("click-carrying", out var clicks);
        var log = TestCatalog.GoodOf(7);
        Ticks(1000);
        for (var place = 0; place < 3; place++)
        {
            game.LayGood(1, place, log);
        }

        Ticks(1100);
        var mill = game.Buildings.Single(building => building.Type == BuildingType.Sawmill);
        var (fill, rank) = (Fill(), Rank());
        var boatman = game.Settlers.Single(settler => settler.Job is Boatman);
        var load = WalkingActivity.LoadOf(boatman.Activity);
        load.Should().NotBeNull(because: "he carries a load when his road goes");
        load!.Value.Good.Should().Be(log, because: "he carries a log when his road goes");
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
        Ticks(64);

        (Fill(), Rank())
            .Should()
            .Be((fill - 1, (byte)(rank << 1 | 1)), because: "one log fewer is on the way, so the sawmill asks harder");

        game.LayGood(0, 0, log);
        Ticks(64);

        Fill().Should().Be(fill, because: "another log is sent to the sawmill");

        // The logs on site (high nibble) and on the way (low nibble).
        int Fill() => mill.FillOf(game.Tables.FillCounterOf(log));

        byte Rank() =>
            new[] { RequestWord.First, RequestWord.Second }
                .Select(word => game.Flags[mill.Flag].RequestOf(word))
                .Single(request => request.Asks is not null)
                .Rank;

        void Ticks(int count)
        {
            for (var pass = 0; pass < count; pass++)
            {
                game.Tick();
            }
        }
    }

    // The game of the scenario lost-carrying, where the boatman of the water road from the guard hut's flag to the sawmill's
    // carries a gold bar, which counts against the gold of the game once it is lost. In place of the scenario's take-down, a
    // knight of player 1 captures the hut, which holds no knight. No recording of a capture holds a water road.
    [TestMethod]
    public void ACaptureSendsACarryingBoatmanAshoreAndToTheCastle()
    {
        var game = GameOf("lost-carrying", out _);
        var gold = TestCatalog.GoodOf(14);
        Ticks(700);
        Apply(CommandKind.PlaceFlag, 19, 4);
        Ticks(1);
        RemovalGame.Stand(game, 18, 3, BuildingType.Sawmill).Should().BeTrue();
        Ticks(1);
        Apply(CommandKind.BuildRoad, 19, 1, [1, 2, 2, 3]);
        Ticks(598);
        var hut = game.Buildings.Single(building => building.Type == BuildingType.GuardHut);
        // The capture comes about 320 passes after the knight stands on the flag. The bar goes from the sawmill's flag to the
        // hut's, where the knight stands, so the boatman still holds it then.
        var attacker = game.StandKnight(19, 1, 1);
        game.Settlers[attacker].Activity = new AtEnemyFlag
        {
            Trip = new Trip
            {
                Remaining = new Vector(0, 0),
                Purpose = new Attacks(),
                Memory = 0x34,
            },
        };
        game.LayGood(3, 0, gold, destination: 2);
        for (var pass = 0; pass < 600 && Carrier() is null; pass++)
        {
            game.Tick();
        }

        var boatman = Carrier()!;
        boatman.Should().NotBeNull(because: "a boatman holds the bar before the capture");
        var total = game.Map.Resource1Total;
        for (var pass = 0; pass < 600 && boatman.Activity is not SeeksShore; pass++)
        {
            game.Tick();
        }

        (hut.Player, total - game.Map.Resource1Total)
            .Should()
            .Be((1, 1), because: "the bar is lost with the flag's roads, once");
        WalkingActivity.LoadOf(boatman.Activity).Should().BeNull();
        game.Map.At(boatman.X, boatman.Y).LakeMark.Should().BeTrue(because: "his road went while he was on the water");
        for (var pass = 0; pass < 5000 && boatman.Activity is not WaitsInCastle; pass++)
        {
            game.Tick();
        }

        boatman.Activity.Should().BeOfType<WaitsInCastle>(because: "he comes ashore and walks to the castle");

        void Apply(int kind, int x, int y, int[]? directions = null)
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
            game.ApplyCommands();
        }

        Settler? Carrier() =>
            game.Settlers.SingleOrDefault(settler =>
                settler.Job is Boatman && WalkingActivity.LoadOf(settler.Activity)?.Good == gold
            );

        void Ticks(int count)
        {
            for (var pass = 0; pass < count; pass++)
            {
                game.Tick();
            }
        }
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
