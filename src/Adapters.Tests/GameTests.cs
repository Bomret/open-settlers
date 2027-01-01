using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The map of the map seed 6359,A0D2,B4FA at size 1 has castle sites at 17,0 and 18,0 (emulator: site:1:6359,A0D2,B4FA).
[TestClass]
public sealed class GameTests
{
    const int Ticks = 40;

    static Command Place(long tick, int x, int y, int player = 0) =>
        new()
        {
            Tick = tick,
            Player = player,
            Kind = CommandKind.PlaceCastle,
            X = x,
            Y = y,
        };

    static Game Run(params Command[] commands) => RunWith(null, commands);

    static Game RunWith(GameStart? setup, params Command[] commands)
    {
        var game = GameFactory.Create(
            MadeProgram.Made(),
            MapGenerator.Generate(
                MadeProgram.Made(),
                new MapSeed
                {
                    W0 = 0x6359,
                    W1 = 0xA0D2,
                    W2 = 0xB4FA,
                },
                MapSize.Offered[0]
            ),
            setup: setup
        );
        foreach (var command in commands)
        {
            game.Enqueue(command);
        }

        for (var i = 0; i < Ticks; i++)
        {
            game.Tick();
        }

        return game;
    }

    [TestMethod]
    public void TheSameSeedAndCommandsGiveTheSameDigest()
    {
        var commands = new[] { Place(3, 17, 0), Place(10, 18, 0) };

        Run(commands).Digest().Should().Be(Run(commands).Digest());
    }

    [TestMethod]
    public void ACommandAtAnotherTickGivesAnotherDigest()
    {
        Run(Place(4, 17, 0)).Digest().Should().NotBe(Run(Place(3, 17, 0)).Digest());
    }

    [TestMethod]
    public void TheOrderInWhichTheCommandsOfTwoPlayersArriveDoesNotChangeTheDigest()
    {
        var setup = new GameStart { Players = [new PlayerSetup { Player = 0 }, new PlayerSetup { Player = 1 }] };
        var a = Place(5, 17, 0);
        var b = Place(5, 18, 0, player: 1);

        var game = RunWith(setup, b, a);

        game.Digest().Should().Be(RunWith(setup, a, b).Digest());
        game.AppliedCommands[0].Player.Should().Be(0);
    }

    [TestMethod]
    public void ACallerChangingTheDirectionsOfAQueuedCommandChangesNothing()
    {
        var directions = new[] { 1, 2 };
        var game = GameFactory.Create(
            MadeProgram.Made(),
            MapGenerator.Generate(
                MadeProgram.Made(),
                new MapSeed
                {
                    W0 = 0x6359,
                    W1 = 0xA0D2,
                    W2 = 0xB4FA,
                },
                MapSize.Offered[0]
            )
        );
        game.Enqueue(Place(0, 17, 0) with { Directions = directions });
        directions[0] = 5;
        game.Tick();

        RunOn(game).Digest().Should().Be(Run(Place(0, 17, 0) with { Directions = new[] { 1, 2 } }).Digest());
    }

    static Game RunOn(Game game)
    {
        while (game.TickCount < Ticks)
        {
            game.Tick();
        }

        return game;
    }

    [TestMethod]
    public void EachTickAdvancesTheTickCountByOne()
    {
        Run().TickCount.Should().Be(Ticks);
    }

    [TestMethod]
    public void ACommandForAPastTickIsRefused()
    {
        var game = Run();

        FluentActions
            .Invoking(() => game.Enqueue(Place(0, 17, 0)))
            .Should()
            .ThrowExactly<System.ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public void ACommandBeyondTheRunIsNotApplied()
    {
        Run(Place(Ticks, 17, 0)).Digest().Should().Be(Run().Digest());
    }
}
