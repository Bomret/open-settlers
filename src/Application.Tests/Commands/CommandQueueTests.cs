using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Commands;

// The queue of commands on its own: no map, no game.
[TestClass]
public sealed class CommandQueueTests
{
    static Command At(long tick, int x = 0, int y = 0, int player = 0) =>
        new()
        {
            Tick = tick,
            Player = player,
            Kind = CommandKind.PlaceFlag,
            X = x,
            Y = y,
        };

    // The commands due at the tick, as the queue hands them out after the commands were added in the order given.
    static List<Command> TakenOf(long tick, params Command[] added)
    {
        var queue = new CommandQueue();
        foreach (var command in added)
        {
            queue.Add(command, 0);
        }

        var taken = new List<Command>();
        while (queue.TryTakeDue(tick, out var command))
        {
            taken.Add(command);
        }

        return taken;
    }

    [TestMethod]
    public void ACommandForATickThatHasRunIsRefused()
    {
        var queue = new CommandQueue();

        FluentActions
            .Invoking(() => queue.Add(At(2), tickCount: 3))
            .Should()
            .ThrowExactly<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public void ACommandForTheCurrentTickIsQueued()
    {
        var queue = new CommandQueue();
        queue.Add(At(3), tickCount: 3);

        queue.TryTakeDue(3, out var command).Should().BeTrue();
        command.Should().Be(At(3));
    }

    [TestMethod]
    public void ACommandForALaterTickIsNotDue()
    {
        var queue = new CommandQueue();
        queue.Add(At(5), tickCount: 0);

        queue.TryTakeDue(4, out _).Should().BeFalse();
    }

    [TestMethod]
    public void OnePlayersCommandsOfOneTickComeInTheOrderTheyWereAddedAndARepeatIsKept()
    {
        var (nine, five) = (At(1, x: 9), At(1, x: 5));

        TakenOf(1, nine, five, At(2), nine, five).Should().Equal([nine, five, nine, five]);
    }

    [TestMethod]
    public void TheCommandsOfTwoPlayersComeInOneOrderWhicheverPlayersArriveFirst()
    {
        var (nine, five) = (At(1, x: 9), At(1, x: 5));
        var (other, another) = (At(1, x: 8, player: 1), At(1, x: 2, player: 1));
        Command[] expected = [nine, five, other, another];

        TakenOf(1, nine, five, other, another).Should().Equal(expected);
        TakenOf(1, other, nine, another, five).Should().Equal(expected);
        TakenOf(1, other, another, nine, five).Should().Equal(expected);
    }

    [TestMethod]
    public void ACallerChangingTheDirectionsOfAQueuedCommandChangesNothing()
    {
        var queue = new CommandQueue();
        var directions = new[] { 1, 2 };
        queue.Add(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = 1,
                Y = 1,
                Directions = directions,
            },
            0
        );
        directions[0] = 5;

        queue.TryTakeDue(0, out var command).Should().BeTrue();
        command.Directions.Should().Equal([1, 2]);
    }

    // A good the stock does not name counts 0, so a stock that names a good with 0 is the stock that leaves it out.
    [TestMethod]
    public void ACastleWhoseStockNamesAGoodWithNoneIsTheCastleWhoseStockLeavesItOut()
    {
        Command Castle(Dictionary<Good, int> stock) =>
            new()
            {
                Tick = 1,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 4,
                Y = 4,
                Stock = stock,
            };
        var named = Castle(new() { [Good.Grain] = 0, [Good.Log] = 3 });
        var left = Castle(new() { [Good.Log] = 3 });

        left.Should().Be(named);
        named.Should().Be(left);
        Castle(new() { [Good.Log] = 3, [Good.Grain] = 1 }).Should().NotBe(Castle(new() { [Good.Log] = 3 }));
    }
}
