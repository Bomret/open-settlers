using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The command sink (ADR 0024, INV-0020): a computer player's command applies at once through the game's handlers, a refused one changes nothing, and the
// history names the goal or task that sent it.
[TestClass]
public sealed class CommandSinkTests
{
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

    static Game GameOf() =>
        GameBench.Create(
            MadeProgram.MadeTables(),
            GameBench.Flat(),
            setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, Computer(1)] }
        );

    static Command Castle(int player, int x = 15, int y = 5, long tick = 0) =>
        new()
        {
            Tick = tick,
            Player = player,
            Kind = CommandKind.PlaceCastle,
            X = x,
            Y = y,
        };

    [TestMethod]
    public void ACommandOfAComputerPlayerAppliesAtOnceInTheTickItIsSent()
    {
        var game = GameOf();

        var applied = game.Sink.Send(Castle(1), "goal-test");

        applied.Should().BeTrue();
        game.Revision.Should().Be(1);
        game.AppliedCommands.Single().Player.Should().Be(1);
        game.Map.At(15, 5).Object.Code.Should().NotBe(0, because: "the castle stands before any tick runs");
    }

    [TestMethod]
    public void ACommandTheRulesRefuseChangesNothingAndReportsTheRefusal()
    {
        var game = GameOf();
        game.Sink.Send(Castle(1), "goal-test");
        var revision = game.Revision;

        var applied = game.Sink.Send(Castle(1, 16, 5), "goal-test");

        applied.Should().BeFalse();
        game.Revision.Should().Be(revision);
    }

    [TestMethod]
    public void TheSinkRefusesAPlayerThatIsNoComputerPlayer()
    {
        var game = GameOf();

        game.Sink.Send(Castle(0), "goal-test").Should().BeFalse(because: "player 0 is a person");
        game.Sink.Send(Castle(2), "goal-test").Should().BeFalse(because: "player 2 is no computer player");
        game.Revision.Should().Be(0);
    }

    [TestMethod]
    public void ACommandOfAPersonQueuedForTheTickStillAppliesAfterASinkCommand()
    {
        var game = GameOf();
        game.Enqueue(Castle(0, 15, 25, game.TickCount));

        game.Sink.Send(Castle(1), "goal-test").Should().BeTrue();
        game.Tick();

        game.AppliedCommands.Select(command => command.Player).Should().Equal(1, 0);
    }

    [TestMethod]
    public void TheHistoryNamesTheGoalOrTaskThatSentTheCommandAsItsCause()
    {
        var game = GameOf();

        game.Sink.Send(Castle(1), "goal-test");

        game.History.EventsOf(game.History.BuildingId(0))
            .Select(e => e.Cause.ToString())
            .Should()
            .OnlyContain(cause => cause.EndsWith("by goal-test"));
    }

    [TestMethod]
    public void TheCauseIsHistoryOnlyAndNoDigestOfTheGameReadsIt()
    {
        var named = GameOf();
        var other = GameOf();

        named.Sink.Send(Castle(1), "goal-a");
        other.Sink.Send(Castle(1), "goal-b");

        named.Map.At(15, 5).Object.Should().Be(other.Map.At(15, 5).Object);
        named.AppliedCommands.Should().Equal(other.AppliedCommands);
    }
}
