using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Computer;

// The settings task (0x47378a, docs/rules/computer-settings.md) on a game: it reaches the game only through the computer player's commands, so
// the history names the task as the cause of each change. The arithmetic of its halves is pinned against the emulator in ComputerSettingsTests.
[TestClass]
public sealed class ComputerSettingsTaskTests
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

    static readonly RuleTables Tables = MadeProgram.MadeTables();

    // Player 0 is a person, players 1 and 3 are computer players; each has a castle.
    static Game GameOf()
    {
        var game = GameBench.Create(
            Tables,
            GameBench.Flat(MapSize.Offered[2]),
            setup: new GameStart
            {
                Players = [new PlayerSetup { Player = 0 }, Computer(1), new PlayerSetup { Player = 2 }, Computer(3)],
            }
        );
        foreach (var (player, y) in new[] { (0, 5), (1, 21), (2, 37), (3, 53) })
        {
            game.Sink.Send(Castle(player, y), "goal-test");
        }

        return game;
    }

    static Command Castle(int player, int y) =>
        new()
        {
            Tick = 0,
            Player = player,
            Kind = CommandKind.PlaceCastle,
            X = 15,
            Y = y,
        };

    static SettingsTask TaskOf(Game game) =>
        new(
            game.Players,
            game.Buildings,
            game.Settlers,
            game.Storages.OfPlayer,
            game.OwnedNodes,
            game.Draws,
            () => game.Sink
        );

    // The cause of each event of the player's castle: the task named by the sink, or the rule area.
    static string[] Causes(Game game, int player)
    {
        var castle = game.StorageOf(player).BuildingSlot;

        return
        [
            .. game
                .History.EventsOf(game.History.BuildingId(castle))
                .Where(e => e.Type == EventType.SettingSet)
                .Select(e => e.Cause.ToString()),
        ];
    }

    [TestMethod]
    public void TheTaskSetsTheMilitarySettingsOfAComputerPlayerThroughItsCommandsAndNamesItselfInTheHistory()
    {
        var game = GameOf();
        var level = Math.Min(game.Players.WordsOf(1)[0], (ushort)16);
        level.Should().Be(16, because: "the made-up character's cap is above the table");

        TaskOf(game).Run(1);

        var military = game.Players.Military[1];
        Enumerable.Range(0, 4).Select(military.OccupationOf).Should().Equal(4, 4, 4, 4);
        Enumerable.Range(0, 4).Select(military.KeptOf).Should().Equal(0, 1, 2, 3);
        military.WantedDefenders.Should().Be(3, because: "no knight stands, so the castle wants the least");
        game.Players.FieldsOf(1)!.MilitaryLevel.Should().Be(16);
        Causes(game, 1).Should().NotBeEmpty().And.OnlyContain(cause => cause.EndsWith("by settings"));
    }

    [TestMethod]
    public void TheTaskGivesAPersonAndTheOtherComputerPlayerNoChange()
    {
        var game = GameOf();
        var person = game.Players.Military[0].Changed().ToList();
        var other = game.Players.Military[3].Changed().ToList();
        var causes = Causes(game, 0);

        TaskOf(game).Run(1);

        game.Players.Military[0].Changed().Should().Equal(person);
        game.Players.Military[3].Changed().Should().Equal(other);
        Causes(game, 0).Should().Equal(causes);
        Causes(game, 3).Should().BeEmpty();
    }

    [TestMethod]
    public void TheTaskWritesTheDistributionWordsOfTheComputerPlayerAsExactWords()
    {
        var game = GameOf();
        var owned = game.OwnedNodes(1);
        var front = 4;
        var stock = game.Players.FieldsOf(1)!.Stock;

        TaskOf(game).Run(1);

        foreach (var (setting, word) in ComputerDistribution.Words(owned, front, stock))
        {
            game.SettingsOf(1).Word(setting).Should().Be(word, because: setting.Name);
        }
    }

    [TestMethod]
    public void WhereJoblessSettlersWaitAndSwordsAndShieldsRemainTheTaskRecruitsKnightsAndCountsThem()
    {
        var game = GameOf();
        for (var i = 0; i < 12; i++)
        {
            ((SettlerTable)game.Settlers).Add(new Settler(new Jobless(), 1, 0, 0, 0, new WaitsInCastle()));
        }

        game.StorageOf(1).Add(Good.Sword, 12);
        game.StorageOf(1).Add(Good.Shield, 12);
        var jobless = game.Settlers.Count(s => s.Player == 1 && s.Job is Jobless && s.Activity is WaitsInCastle);
        var makeable = Math.Min(
            jobless,
            Math.Min(game.StorageOf(1).Count(Good.Sword), game.StorageOf(1).Count(Good.Shield))
        );
        var left = jobless - makeable;
        var expected = left >= 10 ? makeable : Math.Max(makeable - (10 - left), 0);
        expected.Should().BeGreaterThan(0, because: "the setup leaves knights to make");
        var knights = game.Players.KnightsAt[1].Sum();
        var knightSettlers = game.Settlers.Count(s => s.Player == 1 && s.Job is Knight);

        TaskOf(game).Run(1);

        game.Players.KnightsAt[1].Sum().Should().Be(knights + expected);
        game.Players.FieldsOf(1)!.KnightTotal.Should().Be((ushort)(knights + expected));
        game.Settlers.Count(s => s.Player == 1 && s.Job is Knight).Should().Be(knightSettlers + expected);
        var recruited = Enumerable
            .Range(1, game.Settlers.Count - 1)
            .SelectMany(slot => game.History.EventsOf(game.History.SettlerId(slot)))
            .Where(e => e.Type == EventType.KnightRecruited)
            .ToList();
        recruited.Should().HaveCount(expected);
        recruited.Select(e => e.Cause.ToString()).Should().OnlyContain(cause => cause.EndsWith("by settings"));
    }

    // The castle's first settlers without a job take a job, so that the storages hold only the settlers the test adds.
    static void NoJobless(Game game, int player)
    {
        foreach (var settler in game.Settlers.Where(s => s.Player == player && s.Job is Jobless))
        {
            settler.TakeUp(new Carrier());
        }
    }

    // A waiting settler without a job of the player in the storage, as the supply and the castle's first settlers leave one.
    static void Wait(Game game, StorageItem storage, int count)
    {
        for (var i = 0; i < count; i++)
        {
            ((SettlerTable)game.Settlers).Add(
                new Settler(new Jobless(), storage.Player, 0, 0, 0, new WaitsInCastle { Storage = storage.Slot })
            );
        }
    }

    // The recording settings-recruit-two-storages: player 1's castle holds 4 swords, 4 shields, and 12 waiting settlers without a job, and the
    // item of player 2 holds 9 swords, 9 shields, and 8 such settlers; the emulator recruits 2 knights, so only the player's own storages count.
    [TestMethod]
    public void TheTaskCountsOnlyTheStoragesOfTheComputerPlayerWhenItRecruits()
    {
        var game = GameOf();
        NoJobless(game, 1);
        var castle = game.StorageOf(1);
        var other = game.Storages.Allocate(2);
        castle.Add(Good.Sword, 4);
        castle.Add(Good.Shield, 4);
        Wait(game, castle, 12);
        other.Add(Good.Sword, 9);
        other.Add(Good.Shield, 9);
        Wait(game, other, 8);
        var knights = game.Players.KnightsAt[1].Sum();

        TaskOf(game).Run(1);

        game.Players.KnightsAt[1].Sum().Should().Be(knights + 2);
    }

    // The sums over a player's storages: the castle holds 1 sword, 1 shield, and 8 settlers without a job, a storehouse's item 5 swords, 5 shields,
    // and 4 such settlers. The first storage alone gives 8 (under 10: none), every settler counted in every summary gives 6, and the sums give 2
    // (12 settlers, 5 makeable, 7 left: 5 - (10 - 7)).
    [TestMethod]
    public void TheTaskSumsTheSettlersAndWeaponsOverEveryStorageOfTheComputerPlayerWhenItRecruits()
    {
        var game = GameOf();
        NoJobless(game, 1);
        var castle = game.StorageOf(1);
        var storehouse = game.Storages.Allocate(1);
        castle.Add(Good.Sword, 1);
        castle.Add(Good.Shield, 1);
        Wait(game, castle, 8);
        storehouse.Add(Good.Sword, 5);
        storehouse.Add(Good.Shield, 5);
        Wait(game, storehouse, 4);
        var knights = game.Players.KnightsAt[1].Sum();

        TaskOf(game).Run(1);

        game.Players.KnightsAt[1].Sum().Should().Be(knights + 2);
    }

    // The surge scenarios of the recorded military half (settings-surge-waiting and settings-surge-blocked-by-countdown, character 9): the
    // waiting words 1, 1, 1, 2, 5 at the end, and the knights 3, 2, 1, 0, 0.
    static Game SurgeGame(int firstCountdown)
    {
        var game = GameBench.Create(
            Tables,
            GameBench.Flat(MapSize.Offered[2]),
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
                            Character = new Character { Value = 9 },
                            Intelligence = new Intelligence { Value = 0 },
                        },
                    },
                ],
            }
        );
        game.Sink.Send(Castle(1, 21), "goal-test");
        var fields = game.Players.FieldsOf(1)!;
        ushort[] waiting = [1, 1, 1, 2, 5];
        for (var i = 0; i < waiting.Length; i++)
        {
            fields.Waiting[fields.Waiting.Length - waiting.Length + i] = waiting[i];
        }

        int[] knights = [3, 2, 1, 0, 0];
        for (var level = 0; level < knights.Length; level++)
        {
            game.Players.KnightsAt[1][level] = knights[level];
        }

        game.Players.Countdowns(1).First = firstCountdown;

        return game;
    }

    [TestMethod]
    public void WhereBothCountdownsAreZeroAndTheSumsFallBelowTheirLimitsTheTaskStartsTheSurge()
    {
        var game = SurgeGame(0);

        TaskOf(game).Run(1);

        var countdowns = game.Players.Countdowns(1);
        countdowns.Surge.Should().Be(0x4b0);
        countdowns.First.Should().Be(0x3a98);
        countdowns.SurgeRuns.Should().BeTrue();
        countdowns.SurgeEarly.Should().BeTrue();
        countdowns.SurgeLate.Should().BeFalse();
    }

    [TestMethod]
    public void WhereACountdownRunsTheTaskLeavesTheSurgeAlone()
    {
        var game = SurgeGame(5);

        TaskOf(game).Run(1);

        var countdowns = game.Players.Countdowns(1);
        countdowns.Surge.Should().Be(0);
        countdowns.First.Should().Be(5);
        countdowns.SurgeRuns.Should().BeFalse();
        countdowns.SurgeEarly.Should().BeFalse();
    }

    // The planks word of the boat builder has two writers: the settings task (0x473ebc) and goal 3 of the build task (0x471401). With two boats in
    // stock the settings task writes 0x3000 and goal 3 writes 0x1fff (computer-settings.txt, computer-needs.txt), and the later turn's word stays.
    [TestMethod]
    [DataRow(true, (ushort)0x1fff, DisplayName = "the settings turn, then the build turn")]
    [DataRow(false, (ushort)0x3000, DisplayName = "the build turn, then the settings turn")]
    public void ThePlanksWordOfTheBoatBuilderIsTheLaterWriters(bool settingsFirst, ushort expected)
    {
        var game = GameOf();
        var fields = game.Players.FieldsOf(1)!;
        // Tools in stock keep the toolmaker's request low, so the settings task serves the boat builder; a settler and a hammer make the worker.
        for (var tool = 15; tool < 24; tool++)
        {
            fields.Stock[tool] = 100;
        }

        fields.Stock[8] = 2;
        fields.Waiting[21] = 3;
        fields.GoalTimers[2] = ushort.MaxValue;
        List<int> placed = [];
        var build = new ComputerBuildTask(
            game.Players,
            [],
            // The boat builder alone, so no other need outweighs goal 3.
            new ContentCatalog(
                [],
                RingSearchesTests.Catalog().Buildings.Where(entry => entry.Name == BuildingType.BoatBuilder.Name),
                []
            ),
            game.OwnedNodes,
            (_, goal) => placed.Add(goal),
            _ => { },
            game.Sink.Send
        );

        Action[] turns = [() => TaskOf(game).Run(1), () => build.Run(1)];
        foreach (var turn in settingsFirst ? turns : turns.Reverse())
        {
            turn();
        }

        placed.Should().Equal(3);
        game.Players.Distribution[1].Word(DistributionSetting.BoatBuilderPlanks).Should().Be(expected);
    }
}
