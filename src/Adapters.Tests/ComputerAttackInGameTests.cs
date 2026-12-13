using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The attack task inside a game GameFactory makes (docs/rules/computer-attack.md, "In the engine"): the executor's rotation runs it, its Attack command
// is the M9 launch's (docs/rules/military-attack.md), and the knights leave for a military building of a person's player. ComputerAttackTests compares
// the task with the emulator; this test holds that the factory wires the task, which no recording of the task can show. The map is flat grass: player 1,
// a computer player with 12 knights in its castle, has its castle at 10,10 and a watchtower of three knights at 14,10 and at 14,16; player 0 has its
// castle at 28,12 and a guard hut of one knight at 24,12. The tables are made up (TestCatalog), as in AttackCommandTests.
[TestClass]
public sealed class ComputerAttackInGameTests
{
    const string Castles = """
        "castle": [
          {"x": 28, "y": 12},
          {"x": 10, "y": 10, "player": 1, "computer": {"character": 3, "intelligence": 20}, "settlers": {"knight-level-0": 12}}
        ],
        """;

    const string Towers = """
        {"type": "watchtower", "x": 14, "y": 10, "player": 1, "knights": {"knight-level-0": 3}},
        {"type": "watchtower", "x": 14, "y": 16, "player": 1, "knights": {"knight-level-0": 3}},
        """;

    const string Hut = """{"type": "guard-hut", "x": 24, "y": 12, "player": 0, "knights": {"knight-level-0": 1}}""";

    // The executor runs the attack task at the counts 32 and 96 of each round of 128, and a count passes with each phase of a pass.
    const int TicksToRun = 4000;

    const int HutX = 24;
    const int HutY = 12;

    static Game World()
    {
        var read = Layout.Read(
            LayoutText.Text(extra: "\n" + Castles + "\"buildings\": [" + Towers + Hut + "]"),
            "test.jsonc"
        );
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        var tables = MadeProgram
            .MadeTables(objectCounters: new ObjectCounterTable([0x40, .. new byte[ObjectCounterTable.Count - 1]]))
            .WithCatalog(TestCatalog.StandIn(TestCatalog.Buildings()));
        var game = GameFactory.Create(tables, read.Layout!.BuildMap(), setup: read.Layout.Setup);
        read.Layout.Apply(game).Should().BeNull();

        return game;
    }

    static ThingEvent[] Sent(Game game) =>
        [.. game.History.Events.All.Where(e => e.Type == EventType.KnightSentToAttack)];

    [TestMethod]
    public void TheRotationOfAGameRunsTheAttackTaskAndItsAttackLaunchesKnightsAgainstTheEnemyMilitaryBuilding()
    {
        var game = World();
        game.Buildings.Single(b => b.Player == 0 && b.Type == BuildingType.GuardHut)
            .EnemyDistance.Should()
            .Be(3, because: "the hut is a target of the computer player");

        // The survey would score the hut for the attack goal in time, and the strength ratio is a word the morale step writes: the test lists the hut and
        // sets the ratio at 0x8000 or more, which attacks with no draw, before each tick, so that the task has a target whenever the rotation runs it.
        for (var tick = 0; tick < TicksToRun && Sent(game).Length == 0; tick++)
        {
            game.Players.GoalsOf(1)!.Record(GoalLists.FirstAttack, 0x100, HutX, HutY);
            game.Players.StrengthRatio[1] = 0x9000;
            game.Tick();
        }

        var sent = Sent(game);
        sent.Should()
            .NotBeEmpty(because: "the rotation's attack slot ran the task and its Attack command launched knights");
        sent.Select(e => e.Cause.Sender).Should().OnlyContain(sender => sender == AttackTask.Name);
        game.AppliedCommands.Should()
            .Contain(command =>
                command.Player == 1 && command.Kind == CommandKind.Attack && command.X == HutX && command.Y == HutY
            );
        game.Settlers.Any(settler => settler.Activity is LeavesToAttack).Should().BeTrue();
    }
}
