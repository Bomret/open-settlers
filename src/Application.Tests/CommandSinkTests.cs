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
    public void TheCauseIsHistoryOnlyAndNoCommandOrNodeOfTheGameCarriesIt()
    {
        var named = GameOf();
        var other = GameOf();

        named.Sink.Send(Castle(1), "goal-a");
        other.Sink.Send(Castle(1), "goal-b");

        named.Map.At(15, 5).Object.Should().Be(other.Map.At(15, 5).Object);
        named.AppliedCommands.Should().Equal(other.AppliedCommands);
    }

    [TestMethod]
    public void ARazeSentThroughTheSinkHasTheSenderInTheHistoryOfTheRazedThing()
    {
        var game = GameOf();
        game.Sink.Send(Castle(1), "goal-test").Should().BeTrue();
        game.Sink.Send(Flag(1, 15, 9), "goal-test").Should().BeTrue(because: "the flag stands first");
        var flag = game.Flags.Count - 1;

        game.Sink.Send(Raze(1, CommandKind.RemoveFlag, 15, 9), "task-test").Should().BeTrue();

        game.History.EventsOf(game.History.FlagId(flag))
            .Last()
            .Cause.ToString()
            .Should()
            .StartWith("razed")
            .And.EndWith("by task-test");
    }

    [TestMethod]
    public void ACommandSentInsideARunningPassAppliesInThatTickAfterThePersonsCommands()
    {
        Game? game = null;
        var sent = false;
        game = GameBench.Create(
            MadeProgram.MadeTables(),
            GameBench.Flat(),
            setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, Computer(1)] },
            survey: player =>
            {
                sent = game!.Sink.Send(Castle(player), "survey-test");
            }
        );
        game.Enqueue(Castle(0, 15, 25, game.TickCount));

        game.Tick();

        sent.Should().BeTrue(because: "the survey of the computer player runs in the first pass");
        game.AppliedCommands.Select(command => command.Player).Should().Equal(0, 1);
        game.AppliedCommands.Select(command => command.Tick).Distinct().Should().ContainSingle();
    }

    [TestMethod]
    public void TheCastleOfAComputerPlayerStartsItsExecutorAtState1AndCount24AndAPersonsCastleDoesNot()
    {
        var game = GameOf();
        game.Players.ExecutorState[1].Should().Be(0);

        game.Sink.Send(Castle(1), "goal-test").Should().BeTrue();
        game.Enqueue(Castle(0, 15, 25, game.TickCount));
        game.Tick();

        game.Players.ExecutorState[1].Should().Be(1);
        game.Players.FieldsOf(1)!.ExecutorCount.Should().Be(24);
        game.Players.ExecutorState[0].Should().Be(0);
    }

    [TestMethod]
    public void TheCastleOfAComputerPlayerStartsItsExecutorWhereTheGamesPersonIsOutOfTheGame()
    {
        var game = GameBench.Create(
            MadeProgram.MadeTables(),
            GameBench.Flat(),
            setup: new GameStart { Players = [new PlayerSetup { Player = 0, OutOfGame = true }, Computer(1)] }
        );

        game.Sink.Send(Castle(1), "goal-test").Should().BeTrue();

        game.Players.ExecutorState[1].Should().Be(ComputerExecutor.Counting);
        game.Players.FieldsOf(1)!.ExecutorCount.Should().Be(ComputerExecutor.StartCount);
        game.Players.Emergency(1)
            .Over.Should()
            .BeFalse(because: "the computer player is in the game, so its program runs");
    }

    static Command Flag(int player, int x, int y) =>
        new()
        {
            Tick = 0,
            Player = player,
            Kind = CommandKind.PlaceFlag,
            X = x,
            Y = y,
        };

    static Command Raze(int player, int kind, int x, int y) =>
        new()
        {
            Tick = 0,
            Player = player,
            Kind = kind,
            X = x,
            Y = y,
        };
}
