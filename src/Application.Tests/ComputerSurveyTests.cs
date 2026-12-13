using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// computer-survey.txt holds the output of the emulator verb update (tools/GhidraDump/emulate.py, ADR 0008): the whole survey Ai_UpdatePlayer (0x474da3)
// run several times in a row for one computer player on a world the verb builds from a number generator (the header of the verb in EmulateMapStart.java
// lists the world and the draws). Each recorded call lists the node the survey scored round, the evaluator's verdict, byte 3 of the block, and the
// generator after the call; the last line lists the counter arrays, the goal lists 0 to 34, and the object counter table and the size table.
// ComputerOpponent must pass the same nodes, leave the same generator words, and end with the same counters and goal lists.
[TestClass]
public sealed class ComputerSurveyTests
{
    const string Recording = "computer-survey.txt";

    sealed class StepDraws(RandomGenerator start) : IRandomDraws
    {
        public RandomGenerator Generator { get; private set; } = start;

        public ushort Draw()
        {
            Generator = Generator.Step();

            return Generator.W0;
        }
    }

    public static IEnumerable<object[]> Cases => Load().Select(scenario => new object[] { scenario.Name });

    static List<EmulatorFixture.Scenario> Load() => EmulatorFixture.Load(Recording);

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    static string Bytes(GoalLists goals, int goal) =>
        string.Concat(
            Enumerable
                .Range(0, GoalLists.Entries)
                .Select(entry => goals[goal, entry])
                .Select(e =>
                    $"{e.Score & 0xff:X2}{e.Score >> 8:X2}{e.X & 0xff:X2}{e.X >> 8:X2}{e.Y & 0xff:X2}{e.Y >> 8:X2}"
                )
        );

    static PlayerBlocks Blocks(int player, int character) =>
        new(
            new Dictionary<MilitarySetting, int>(),
            new GameStart
            {
                Players =
                [
                    new PlayerSetup { Player = 0 },
                    new PlayerSetup
                    {
                        Player = player,
                        Computer = new ComputerPlayer
                        {
                            Character = new Character { Value = character },
                            Intelligence = new Intelligence { Value = 10 },
                        },
                    },
                ],
            },
            characters: new CharacterTable([.. Enumerable.Range(0, 11).Select(_ => new ushort[CharacterTable.Words])])
        );

    sealed class Setup
    {
        public required PlayerBlocks Players { get; init; }

        public required int Player { get; init; }

        public required OpponentFields State { get; init; }

        public required StepDraws Draws { get; init; }

        public required ComputerOpponent Survey { get; init; }

        public required Dictionary<string, string> Final { get; init; }

        public required Map Map { get; init; }

        public required BuildingTable Buildings { get; init; }

        public required RuleTables Tables { get; init; }
    }

    static Setup Build(EmulatorFixture.Scenario scenario, ContentCatalog catalog)
    {
        var arguments = scenario.Command.Split(':');
        var size = int.Parse(arguments[1], CultureInfo.InvariantCulture);
        var character = int.Parse(arguments[3], CultureInfo.InvariantCulture);
        var words = arguments[4].Split(',').Select(Hex).ToArray();
        var player = int.Parse(arguments[5], CultureInfo.InvariantCulture);
        var bytes = arguments[8].Split('/').Select(Hex).ToArray();
        var fields = arguments[9].Split(',').Select(Hex).ToArray();
        var final = scenario.Lines[^1];
        var (map, buildings) = RingSearchesTests.World(
            uint.Parse(arguments[6], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            empty: arguments[7] == "empty",
            ownedBy: player,
            size: size,
            mode: arguments[7]
        );
        var tables = MadeProgram
            .MadeTables(
                objectCounters: new ObjectCounterTable(Convert.FromHexString(final["table"])),
                objectSizes: Convert.FromHexString(final["sizes"])
            )
            .WithCatalog(catalog);
        var players = Blocks(player, character);
        var state = players.FieldsOf(player)!;
        state.Field368 = (ushort)fields[0];
        state.Field3ac = (ushort)fields[1];
        state.StartStock = (byte)fields[2];
        state.SiteBits = (byte)bytes[1];
        var draws = new StepDraws(
            new RandomGenerator
            {
                W0 = (ushort)words[0],
                W1 = (ushort)words[1],
                W2 = (ushort)words[2],
            }
        );
        var castle = (bytes[0] & 1) != 0;
        var flags = new FlagTable();

        return new Setup
        {
            Players = players,
            Player = player,
            State = state,
            Draws = draws,
            Survey = new ComputerOpponent(
                players,
                map,
                buildings,
                flags,
                tables,
                draws,
                _ => castle,
                RingSearchesTests.Fixture
            ),
            Final = final,
            Map = map,
            Buildings = buildings,
            Tables = tables,
        };
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheSurveyPassesTheOriginalsNodesDrawsAsItDrawsAndLeavesItsGoalLists(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var setup = Build(scenario, RingSearchesTests.Catalog());
        var (players, player, state, draws, survey, final) = (
            setup.Players,
            setup.Player,
            setup.State,
            setup.Draws,
            setup.Survey,
            setup.Final
        );

        foreach (var call in scenario.Lines.Where(line => line.ContainsKey("call")))
        {
            var node = survey.Survey(player);

            (node is { } at ? $"{at.X},{at.Y}" : "-").Should().Be(call["node"], because: $"call {call["call"]}");
            var generator = draws.Generator;
            $"{generator.W0:X4},{generator.W1:X4},{generator.W2:X4}"
                .Should()
                .Be(call["rng"], because: $"the draws of call {call["call"]}");
            state.SiteBits.Should().Be((byte)Hex(call["byte3"]), because: $"byte 3 after call {call["call"]}");
        }

        for (var array = 0; array < OpponentCounters.Arrays; array++)
        {
            Enumerable
                .Range(0, OpponentCounters.ArrayWords)
                .Select(word => (int)state.Counters[array, word])
                .Should()
                .Equal(final[$"a{array}"].Split(',').Select(Hex), because: $"array {array}");
        }

        var goals = players.GoalsOf(player)!;
        for (var goal = 0; goal < GoalLists.Goals; goal++)
        {
            Bytes(goals, goal).Should().Be(final[$"g{goal}"], because: $"goal {goal}");
        }
    }

    // 0x42920e to 0x429221: Sim_StepPhase skips the per-player update while the flag table's count is 50 or more, so the survey draws nothing.
    [TestMethod]
    public void TheSurveyDrawsNothingWhileTheFlagTableHoldsFiftyFlags()
    {
        var scenario = Load().Single(candidate => candidate.Name == "survey-size1-own-char3");
        var setup = Build(scenario, RingSearchesTests.Catalog());
        var flags = new FlagTable();
        var draws = new StepDraws(
            new RandomGenerator
            {
                W0 = 1,
                W1 = 2,
                W2 = 3,
            }
        );
        var survey = new ComputerOpponent(
            setup.Players,
            setup.Map,
            setup.Buildings,
            flags,
            setup.Tables,
            draws,
            _ => true
        );
        for (var flag = 0; flag < 49; flag++)
        {
            flags.Add(flag % 32, flag / 32, setup.Player);
        }

        var start = draws.Generator;
        survey.Survey(setup.Player);
        draws.Generator.Should().NotBe(start, because: "49 flags let the survey run");
        var before = draws.Generator;
        flags.Add(31, 31, setup.Player);

        survey.Survey(setup.Player).Should().BeNull();

        draws.Generator.Should().Be(before, because: "50 flags skip the survey before its first draw");
    }

    // The same survey on a catalog whose building types are no types of the original (a set's own, with no number): the building tests of the evaluator, the ring searches, and the
    // attack branch count none of them, so only the goals the flag, the geologist, and no building type name can hold an entry.
    [TestMethod]
    public void ABuildingTypeTheOriginalLacksNeverEntersAGoalListThroughTheSurvey()
    {
        var scenario = Load().Single(candidate => candidate.Name == "survey-size1-own-char3");
        var codeless = new ContentCatalog(
            [],
            [.. Enumerable.Range(0, 32).Select(code => Entry($"own-type-{code}", code + 1))],
            []
        );
        var setup = Build(scenario, codeless);
        var (players, player, survey) = (setup.Players, setup.Player, setup.Survey);

        for (var call = 0; call < 20; call++)
        {
            survey.Survey(player);
        }

        var goals = players.GoalsOf(player)!;
        var withEntries = Enumerable
            .Range(0, GoalLists.Goals)
            .Where(goal => Enumerable.Range(0, GoalLists.Entries).Any(entry => goals[goal, entry].Score != 0))
            .ToArray();
        withEntries.Should().NotBeEmpty();
        withEntries
            .Should()
            .OnlyContain(goal => goal == 0 || goal == 25, because: "no goal 1 to 24 names a type the original lacks");
    }

    // The same survey on a catalog of the stable types with no original code, as the basic set's: a goal 1 to 24 names the type of its number.
    [TestMethod]
    public void ABuildingTypeOfTheOriginalWithNoOriginalCodeEntersAGoalListThroughTheSurvey()
    {
        var scenario = Load().Single(candidate => candidate.Name == "survey-size1-own-char3");
        var codeless = new ContentCatalog(
            [],
            [.. Enumerable.Range(0, 32).Select(code => Entry(RingSearchesTests.TypeOf(code).Name, code + 1))],
            []
        );
        var setup = Build(scenario, codeless);
        var (players, player, survey) = (setup.Players, setup.Player, setup.Survey);

        for (var call = 0; call < 20; call++)
        {
            survey.Survey(player);
        }

        var goals = players.GoalsOf(player)!;
        Enumerable
            .Range(1, 24)
            .Where(goal => Enumerable.Range(0, GoalLists.Entries).Any(entry => goals[goal, entry].Score != 0))
            .Should()
            .NotBeEmpty(because: "a stable type names its goal whatever its entry's code");
    }

    static BuildingEntry Entry(string name, int rank) =>
        new()
        {
            Name = name,
            OriginalCode = null,
            TieRank = rank,
            Size = BuildingSize.None,
            Needs = new BuildingNeeds { Planks = 0, Stones = 0 },
            StandingDoor = 0,
            ConstructingDoor = 0,
            EarlyBlowStep = 0,
            LateBlowStep = 0,
            SecondFigure = false,
            IsStorage = false,
        };
}
