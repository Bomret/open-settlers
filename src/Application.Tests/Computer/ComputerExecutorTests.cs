using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Computer;

// computer-executor.txt holds the output of the emulator verbs executor and cycle (tools/GhidraDump/emulate.py, ADR 0008): the executor's entry 0x46986d
// run turn after turn with the survey and the tasks recorded and skipped, and whole passes of a game with computer players on an empty world. The
// executor must leave the recorded state and count and call the survey or the recorded slot's task on each turn, and the passes must leave the
// recorded phase, draw as the original draws (the survey's draws of phases 0 to 31 and the thresholds' draws of phases 33 to 48), and leave
// each player's recorded state and count.
[TestClass]
public sealed class ComputerExecutorTests
{
    const string Recording = "computer-executor.txt";

    // The entry of each slot of the rotation (the table at 0x46997a).
    static readonly string[] Entries =
    [
        "47378a",
        "474265",
        "469a7a",
        "46aaca",
        "46c262",
        "474265",
        "469a7a",
        "469db4",
        "46bab8",
        "474265",
        "469a7a",
        "469a7a",
        "46c262",
        "474265",
        "469a7a",
        "469db4",
    ];

    sealed class StepDraws(RandomGenerator start) : IRandomDraws
    {
        public RandomGenerator Generator { get; private set; } = start;

        public ushort Draw()
        {
            Generator = Generator.Step();

            return Generator.W0;
        }
    }

    public static IEnumerable<object[]> Cases(string verb) =>
        EmulatorFixture
            .Load(Recording)
            .Where(s => s.Command.StartsWith(verb, StringComparison.Ordinal))
            .Select(s => new object[] { s.Name });

    public static IEnumerable<object[]> ExecutorCases => Cases("executor:");

    public static IEnumerable<object[]> CycleCases => Cases("cycle:");

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    internal static PlayerBlocks Blocks(IEnumerable<(int Player, int Intelligence)> computers) =>
        new(
            new Dictionary<MilitarySetting, int>(),
            new GameStart
            {
                Players =
                [
                    new PlayerSetup { Player = 0 },
                    .. computers.Select(computer => new PlayerSetup
                    {
                        Player = computer.Player,
                        Computer = new ComputerPlayer
                        {
                            Character = new Character { Value = 1 },
                            Intelligence = new Intelligence { Value = computer.Intelligence },
                        },
                    }),
                ],
            },
            characters: new CharacterTable([.. Enumerable.Range(0, 11).Select(_ => new ushort[CharacterTable.Words])])
        );

    [TestMethod]
    [DynamicData(nameof(ExecutorCases))]
    public void TheExecutorLeavesTheRecordedStateAndCountAndRunsTheRecordedEntry(string name)
    {
        var scenario = EmulatorFixture.Load(Recording).Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var players = Blocks([(1, 0)]);
        players.SetExecutorState(1, Hex(arguments[1]));
        players.FieldsOf(1)!.ExecutorCount = (ushort)Hex(arguments[2]);
        if (arguments.Length > 4)
        {
            players.FieldsOf(1)!.BuildThreshold = (ushort)Hex(arguments[4]);
        }

        var ran = "";
        var executor = new ComputerExecutor(
            players,
            _ => ran = "survey",
            [.. Entries.Select(entry => new OpponentTask(entry, _ => ran = entry))]
        );

        foreach (var turn in scenario.Lines)
        {
            ran = "-";
            executor.Turn(1);

            players.ExecutorState[1].Should().Be(Hex(turn["state"]), because: $"the state after turn {turn["turn"]}");
            players
                .FieldsOf(1)!
                .ExecutorCount.Should()
                .Be((ushort)Hex(turn["count"]), because: $"the count after turn {turn["turn"]}");
            ran.Should().Be(turn["ran"], because: $"what ran in turn {turn["turn"]}");
            if (turn.TryGetValue("thr", out var threshold))
            {
                // 0x474bb8: the build task's threshold is reset to 0 where the count ends state 1.
                players
                    .FieldsOf(1)!
                    .BuildThreshold.Should()
                    .Be((ushort)Hex(threshold), because: $"the threshold after turn {turn["turn"]}");
            }
        }

        scenario.Lines.Count.Should().BeGreaterThanOrEqualTo(4);
    }

    [TestMethod]
    public void AnExecutorInStateThreeDoesNothing()
    {
        var players = Blocks([(1, 0)]);
        var calls = 0;
        var executor = new ComputerExecutor(
            players,
            _ => calls++,
            [.. Entries.Select(entry => new OpponentTask(entry, _ => calls++))],
            _ => calls++
        );
        players.SetExecutorState(1, 3);

        executor.Turn(1);

        calls.Should().Be(0);
        players.FieldsOf(1)!.ExecutorCount.Should().Be(0);
    }

    [TestMethod]
    public void TheRotationCallsTheCensusInSlots1And5And9And13AndThePruningInSlot8()
    {
        var players = Blocks([(1, 0)]);
        players.SetExecutorState(1, ComputerExecutor.Rotating);
        players.FieldsOf(1)!.ExecutorCount = ushort.MaxValue;
        // Each census adds the planks the castle's placement set aside to the plank sum; the pruning empties a marked entry on a node nobody owns.
        players.Emergency(1).Arm(1, 0);
        var fields = players.FieldsOf(1)!;
        fields.Sites.All[0].Entries[0].Mark = 1;
        var executor = ComputerExecutor.Of(
            players,
            _ => { },
            new Census(players, [], [], new StorageTable(RingSearchesTests.Catalog()), RingSearchesTests.Catalog()),
            new SitePruning(new Map(MapSize.Offered[0]), MadeProgram.MadeTables(), players)
        );

        List<int> censusTurns = [];
        var pruningTurn = 0;
        var planks = 0;
        for (var turn = 1; turn <= 8 * ComputerExecutor.Slots; turn++)
        {
            executor.Turn(1);
            if (fields.PlankSum != planks)
            {
                censusTurns.Add(turn);
                planks = fields.PlankSum;
            }

            if (pruningTurn == 0 && fields.Sites.All[0].Entries[0].Mark == 0)
            {
                pruningTurn = turn;
            }
        }

        // The first turn of the count 0xffff is the task turn of slot 0, so slot s runs on turn 8 s + 1.
        censusTurns.Should().Equal(new[] { 9, 41, 73, 105 }, because: "slots 1, 5, 9, and 13");
        pruningTurn.Should().Be(65, because: "slot 8");
    }

    static Game CycleGame(string command, RandomGenerator start, out StepDraws draws, out int[] players)
    {
        var arguments = command.Split(':');
        var computers = arguments[6].Split(';').Select(spec => spec.Split('/')).ToArray();
        players = [.. computers.Select(spec => int.Parse(spec[0], CultureInfo.InvariantCulture))];
        var (map, _) = RingSearchesTests.World(
            0,
            empty: true,
            ownedBy: 1,
            size: int.Parse(arguments[1], CultureInfo.InvariantCulture),
            mode: "empty"
        );
        var stepped = new StepDraws(start);
        draws = stepped;
        Game? game = null;
        ComputerOpponent? opponent = null;
        var tables = MadeProgram.MadeTables(objectCounters: new ObjectCounterTable(new byte[ObjectCounterTable.Count]));
        game = GameBench.Create(
            tables,
            map,
            setup: new GameStart
            {
                Players =
                [
                    new PlayerSetup { Player = 0 },
                    .. computers.Select(spec => new PlayerSetup
                    {
                        Player = int.Parse(spec[0], CultureInfo.InvariantCulture),
                        Computer = new ComputerPlayer
                        {
                            Character = new Character { Value = 1 },
                            Intelligence = new Intelligence
                            {
                                Value = int.Parse(spec[1], CultureInfo.InvariantCulture),
                            },
                        },
                    }),
                ],
            },
            survey: player =>
                (
                    opponent ??= new ComputerOpponent(
                        game!.Players,
                        game.Map,
                        [],
                        tables,
                        stepped,
                        p => game.Players.HasCastle(p),
                        RingSearchesTests.Fixture
                    )
                ).Survey(player),
            passDraws: stepped
        );
        foreach (var spec in computers)
        {
            var player = int.Parse(spec[0], CultureInfo.InvariantCulture);
            game.Players.SetExecutorState(player, Hex(spec[2]));
            game.Players.FieldsOf(player)!.ExecutorCount = (ushort)Hex(spec[3]);
        }

        // FLAGS is the count word of the original's flag table, whose first slot holds a dummy from the game's start on (0x421530), so the engine's table
        // takes one flag less: 48 flags stand at the count 49, and 49 at the count 50. The map holds none of these flags, as in the verb.
        var standing = arguments.Length > 7 ? int.Parse(arguments[7], CultureInfo.InvariantCulture) - 1 : 0;
        for (var flag = 0; flag < standing; flag++)
        {
            game.Flags.Add(flag % 32, flag / 32);
        }

        return game;
    }

    [TestMethod]
    [DynamicData(nameof(CycleCases))]
    public void AGameWithComputerPlayersDrawsAndStepsAsTheOriginalOverACycleAndItsWrap(string name)
    {
        var scenario = EmulatorFixture.Load(Recording).Single(candidate => candidate.Name == name);
        var rng = scenario.Command.Split(':')[3].Split(',').Select(Hex).ToArray();
        var game = CycleGame(
            scenario.Command,
            new RandomGenerator
            {
                W0 = (ushort)rng[0],
                W1 = (ushort)rng[1],
                W2 = (ushort)rng[2],
            },
            out var draws,
            out var players
        );

        foreach (var pass in scenario.Lines)
        {
            game.Tick();

            game.PassPhase.Should()
                .Be(
                    int.Parse(pass["phase"], CultureInfo.InvariantCulture),
                    because: $"the phase after pass {pass["pass"]}"
                );
            var generator = draws.Generator;
            $"{generator.W0:X4},{generator.W1:X4},{generator.W2:X4}"
                .Should()
                .Be(pass["rng"], because: $"the draws up to pass {pass["pass"]}");
            foreach (var player in players)
            {
                $"{game.Players.ExecutorState[player]:x}/{game.Players.FieldsOf(player)!.ExecutorCount:x}"
                    .Should()
                    .Be(pass[$"p{player}"], because: $"player {player}'s executor after pass {pass["pass"]}");
            }
        }

        scenario.Lines.Should().Contain(pass => pass["phase"] == "0", because: "the cycle wraps");
    }
}
