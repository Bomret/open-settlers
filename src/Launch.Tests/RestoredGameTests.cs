using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Military;
using OpenSettlers.Domain.Military;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

// A game restored from the state of another goes on exactly as that one does (ADR 0030, INV-0002), and so does a game loaded from a save of that state, on
// both content sets: given the same commands, they have the same digest and the same state at every later checkpoint. The state holds what the digest
// leaves out, such as the statistics and the commands that wait. Each state is taken with something under way and with three commands waiting.
[TestClass]
public sealed class RestoredGameTests
{
    // The ticks after the state was taken at which the two games are compared.
    static readonly int[] Checkpoints = [1, 10, 100, 1000, 3000];

    // A castle of the install's rules needs 12000 ticks until its neighbor may attack it, and the walk to it follows.
    const int Cap = 40000;

    // A game and what must be under way when its state is taken, with the commands that lead there.
    sealed class Scenario(Func<RuleTables, Game> start, Func<Game, bool> underWay, params Command[] commands)
    {
        public Game Start(RuleTables tables) => start(tables);

        public bool UnderWay(Game game) => underWay(game);

        public IReadOnlyList<Command> Commands => commands;
    }

    static readonly Dictionary<string, Scenario> Scenarios = new()
    {
        // The computer player attacks the hut of player 0.
        ["fight"] = new(OfLayout("computer-opponent"), game => game.Settlers.Any(s => s.Activity is Fights)),
        ["boat trip"] = new(
            OfLayout("boatman"),
            game => game.Settlers.Any(s => s.Job is Boatman && s.Activity is WalksRoad { Carries: true })
        ),
        // The carrier of player 0's new road is on its way, and the computer player builds its own roads.
        ["road building"] = new(
            tables => SeededOpponentsTests.Started(tables, "3:40:40:40", "8765432187654321"),
            game => game.Settlers.Any(s => s.Player == 0 && s.Activity.GoingTo is ToRoad),
            Order(CommandKind.PlaceCastle, 295, 25, 20),
            Order(CommandKind.PlaceBuilding, 396, 22, 16) with
            {
                Building = BuildingType.GuardHut,
            },
            Order(CommandKind.BuildRoad, 397, 26, 21) with
            {
                Directions = [5, 4, 4, 4],
            }
        ),
        // The castle of player 0 holds no planks: the program notes the shortage and waits to pay back what the placement set aside.
        ["emergency program"] = new(
            OfLayout(
                "start-parameters",
                text =>
                    text.Replace(
                        "\"y\": 10, \"stockLevel\": 0,",
                        "\"y\": 10, \"stock\": {\"stone\": 5},",
                        StringComparison.Ordinal
                    )
            ),
            game => game.Players.Emergency(0) is { Over: false, PlankShortage: true, Timer: > 0 }
        ),
        // Player 1 is above both marks from the start and wins once the weights of all buildings reach 50.
        ["declared winner"] = new(OfLayout("game-lost"), game => game.Winner is not null),
        // The castle of player 1 held the storage slot 1, and its storehouse holds the slot 2.
        ["fallen castle"] = new(
            OfLayout("castle-falls"),
            game => game.Storages.Count == 3 && !game.Storages.IsUsed(1),
            [
                .. Enumerable
                    .Range(0, 4)
                    .Select(line =>
                        Order(CommandKind.SetSetting, 0, 0, 0) with
                        {
                            Military = MilitarySetting.Kept(line),
                            Value = 0,
                        }
                    ),
                Order(CommandKind.Attack, 12000, 24, 12) with
                {
                    Value = 2,
                },
            ]
        ),
        // Four players on the map size 8, each with its castle and its first buildings.
        ["largest map"] = new(
            tables =>
                SeededOpponentsTests.Started(tables, "3:40:40:40,7:20:30:20,10:5:0:40", "1234567812345634", size: 8),
            game =>
                game.TickCount >= 1000
                && Enumerable
                    .Range(0, 4)
                    .All(player => game.Buildings.Count(building => building.Player == player) > 1),
            Order(CommandKind.PlaceCastle, 10, 500, 255),
            Order(CommandKind.PlaceBuilding, 11, 503, 255) with
            {
                Building = BuildingType.Woodcutter,
            }
        ),
    };

    [TestMethod]
    [DataRow("fight")]
    [DataRow("boat trip")]
    [DataRow("road building")]
    [DataRow("emergency program")]
    [DataRow("fallen castle")]
    [DataRow("declared winner")]
    [DataRow("largest map")]
    public void ARestoredAndALoadedGameGoOnAsTheOriginalOnTheBasicSet(string scenario) =>
        GoesOnAsTheOriginal(ComputerOpponentLayoutTests.Basic, Scenarios[scenario]);

    [TestMethod]
    [TestCategory(Needs.Install)]
    [DataRow("fight")]
    [DataRow("boat trip")]
    [DataRow("road building")]
    [DataRow("emergency program")]
    [DataRow("fallen castle")]
    [DataRow("declared winner")]
    [DataRow("largest map")]
    public void ARestoredAndALoadedGameGoOnAsTheOriginalOnTheInstall(string scenario) =>
        GoesOnAsTheOriginal(ComputerOpponentLayoutTests.HistoryEdition, Scenarios[scenario]);

    [TestMethod]
    public void AGameWhoseStateIsTakenAtEveryHundredthTickEndsAtThePinnedDigest()
    {
        var game = OfLayout("computer-opponent")(ComputerOpponentLayoutTests.Basic());
        while (game.TickCount < ComputerOpponentLayoutTests.BasicBound)
        {
            if (game.TickCount % 100 == 0)
            {
                _ = game.State();
            }

            game.Tick();
        }

        game.Digest().Should().Be(ComputerOpponentLayoutTests.BasicDigest);
    }

    static void GoesOnAsTheOriginal(Func<RuleTables> read, Scenario scenario)
    {
        var tables = read();
        var game = scenario.Start(tables);
        foreach (var command in scenario.Commands)
        {
            game.Enqueue(command);
        }

        while (!scenario.UnderWay(game) && game.TickCount < Cap)
        {
            game.Tick();
        }

        scenario.UnderWay(game).Should().BeTrue(because: $"it is under way before the tick {Cap}");
        Give(game, game.TickCount, game.TickCount + 40, game.TickCount + 40);

        var digest = game.Digest();
        var state = game.State();

        state.WaitingCommands.Should().HaveCount(3);
        game.Digest().Should().Be(digest);
        GameStates
            .Difference(state, game.State())
            .Should()
            .BeNull(because: "taking the state changes nothing in the game");

        // The original goes on first, so a state that shared something with it would have changed by the restore.
        var original = Played(game);
        foreach (
            var (kind, restored) in new[]
            {
                ("restored", GameFactory.Restore(tables, state)),
                ("loaded", Loaded(state, tables, read)),
            }
        )
        {
            restored.Digest().Should().Be(digest, because: $"the game is {kind}");
            GameStates.Difference(state, restored.State()).Should().BeNull(because: $"the game is {kind}");
            foreach (var ((tick, expected, later), (_, found, now)) in original.Zip(Played(restored)))
            {
                GameStates.Difference(later, now).Should().BeNull(because: $"the {kind} game is at the tick {tick}");
                found.Should().Be(expected, because: $"the {kind} game is at the tick {tick}");
            }
        }
    }

    // The game of a save with the state, loaded as another launch loads it: with the rules read again.
    internal static Game Loaded(GameState state, RuleTables tables, Func<RuleTables> read)
    {
        var folder = Directory.CreateTempSubdirectory("restored-game").FullName;
        try
        {
            var slots = new SaveSlots(folder);
            slots.Write(10, Save.Of("1234567812345678", state), tables).Should().BeNull();
            SaveLoad.Run(slots, 10, read(), out _, out var game, out var message).Should().Be(0, because: message);

            return game!;
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // The game at each checkpoint from here on. Between two of them it is given commands.
    static List<(long Tick, ulong Digest, GameState State)> Played(Game game)
    {
        var start = game.TickCount;
        var checkpoints = new List<(long Tick, ulong Digest, GameState State)>();
        foreach (var checkpoint in Checkpoints)
        {
            while (game.TickCount < start + checkpoint)
            {
                game.Tick();
            }

            checkpoints.Add((game.TickCount, game.Digest(), game.State()));
            Give(game, game.TickCount, game.TickCount + 5, game.TickCount + 5);
        }

        return checkpoints;
    }

    // Three commands of player 0: a flag near its castle's, a setting, and a take-down of that flag.
    static void Give(Game game, long first, long second, long third)
    {
        var (x, y) = game.Players.CastleOf(0) is { } castle ? (castle.X + 1, castle.Y + 3) : (0, 0);
        game.Enqueue(Order(CommandKind.PlaceFlag, first, x, y));
        game.Enqueue(
            Order(CommandKind.SetSetting, second, 0, 0) with
            {
                Military = MilitarySetting.Kept(3),
                Value = 2,
            }
        );
        game.Enqueue(Order(CommandKind.RemoveFlag, third, x, y));
    }

    static Command Order(int kind, long tick, int x, int y) =>
        new()
        {
            Player = 0,
            Kind = kind,
            Tick = tick,
            X = x,
            Y = y,
        };

    // The game of a layout of the repository, with its text edited where the scenario needs it.
    static Func<RuleTables, Game> OfLayout(string name, Func<string, string>? edited = null) =>
        tables =>
        {
            var path = Path.Combine(LayoutFiles.Folder(), $"{name}.jsonc");
            var text = File.ReadAllText(path);

            return ComputerOpponentLayoutTests.Started(tables, Layout.Read(edited?.Invoke(text) ?? text, path));
        };
}
