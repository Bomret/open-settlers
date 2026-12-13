using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// computer-attack.txt holds the output of the emulator verb aiattack (tools/GhidraDump/emulate.py, ADR 0008): the attack task 0x46c262 for player 1 on
// a world of one enemy military building, the player's own land, and goal lists the verb writes as the original's bytes. The task must send the recorded
// attack (the count of knights at the recorded node) or hand the turn to the survey, leave the recorded generator words, and leave the recorded entries
// in the goal lists. The chance word the first draw is held against is recorded too.
[TestClass]
public sealed class ComputerAttackTests
{
    const string Recording = "computer-attack.txt";

    const int Player = 1;

    // The attack goals the lists of the recording name by their number 0 to 8.
    const int FirstGoal = GoalLists.FirstAttack;

    sealed class StepDraws(RandomGenerator start) : IRandomDraws
    {
        public RandomGenerator Generator { get; private set; } = start;

        public ushort Draw()
        {
            Generator = Generator.Step();

            return Generator.W0;
        }
    }

    // The recordings of the original's defect at 0x46ca00 (docs/rules/computer-attack.md, "The target"): where the target holds no finished military
    // building, the original's scan reads on into the next goal's list or the map's first words. The engine does not copy it (ADR 0026), so these
    // recordings stay as records of the original and the task is not held to them.
    static readonly HashSet<string> Defect =
    [
        "jump-better-entry",
        "jump-equal-entry",
        "jump-lower-entry",
        "jump-reach-code-2",
        "jump-reach-code-4",
        "jump-reach-code-3-entry-4",
        "jump-chain",
        "jump-better-not-a-target",
        "jump-site",
        "jump-last-goal",
        "jump-middle-goal",
        "window-two-greater-second",
        "window-two-greater-first",
        "stray-reads-first-words",
        "stray-first-words-not-enemy-land",
        "stray-x-in-record-b",
        "stray-y-past-the-map",
        "stray-flat-position-attack",
        "stray-flat-position-none",
    ];

    public static IEnumerable<object[]> Cases =>
        Load()
            .Where(scenario =>
                scenario.Command.StartsWith("aiattack:", StringComparison.Ordinal) && !Defect.Contains(scenario.Name)
            )
            .Select(scenario => new object[] { scenario.Name });

    public static IEnumerable<object[]> ChanceCases =>
        Load()
            .Where(scenario =>
                scenario.Command.StartsWith("aiattack:", StringComparison.Ordinal)
                && scenario.Lines[0]["ev"].StartsWith('P')
            )
            .Select(scenario => new object[] { scenario.Name });

    static List<EmulatorFixture.Scenario> Load() => EmulatorFixture.Load(Recording);

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    // The building types of the original's numbers the recordings write (the stable types). The catalog entries carry no original code, as the
    // basic set's have none: the opponent knows the types by their stable names (INV-0014).
    static readonly (int Code, BuildingType Type)[] Types =
    [
        (10, new BuildingType { Name = "storehouse" }),
        (11, BuildingType.GuardHut),
        (21, BuildingType.Watchtower),
        (22, BuildingType.LargeCastle),
        (24, BuildingType.Castle),
    ];

    static ContentCatalog Catalog() =>
        new(
            [],
            Types.Select(type => new BuildingEntry
            {
                Name = type.Type.Name,
                TieRank = type.Code + 1,
                Size = BuildingSize.None,
                Needs = new BuildingNeeds { Planks = 0, Stones = 0 },
                StandingDoor = 0,
                ConstructingDoor = 0,
                EarlyBlowStep = 0,
                LateBlowStep = 0,
                SecondFigure = false,
                IsStorage = false,
            }),
            []
        );

    static BuildingType TypeOf(int code) => Types.FirstOrDefault(type => type.Code == code).Type;

    sealed class World
    {
        public required PlayerBlocks Players { get; init; }

        public required Map Map { get; init; }

        public required BuildingTable Buildings { get; init; }

        public required SettlerTable Settlers { get; init; }

        public required RuleTables Tables { get; init; }

        public required StepDraws Draws { get; init; }

        public required int Total { get; init; }
    }

    // The scenario's world: the words of the block, the stock, the lists, the buildings, the nodes, and the settlers as the verb writes them.
    // The arguments are, from 1, the generator, the words, the stock, the lists, the buildings, the nodes, the settlers, and the count of knights.
    static World Build(string command)
    {
        var f = command.Split(':');
        var seed = f[1].Split(',').Select(Hex).ToArray();
        var w = f[2].Split(',').Select(Hex).ToArray();
        // The verb's threshold word is the one the intelligence gives: 13535 plus 1300 for each step.
        var intelligence = (w[7] - 13535) / 1300;
        var characters = new ushort[11][];
        for (var character = 0; character < characters.Length; character++)
        {
            characters[character] = new ushort[CharacterTable.Words];
        }

        characters[0] = [(ushort)w[0], (ushort)w[10], (ushort)w[8], (ushort)w[9], 0, 0];
        var players = new PlayerBlocks(
            new Dictionary<MilitarySetting, int>(),
            new GameStart
            {
                Players =
                [
                    new PlayerSetup { Player = 0 },
                    new PlayerSetup
                    {
                        Player = Player,
                        Computer = new ComputerPlayer
                        {
                            Character = new Character { Value = 1 },
                            Intelligence = new Intelligence { Value = intelligence },
                        },
                    },
                ],
            },
            characters: new CharacterTable(characters)
        );
        players.Threshold(Player).Should().Be(w[7], because: "the recording's threshold is an intelligence's");
        players.StrengthRatio[Player] = w[0];
        var fields = players.FieldsOf(Player)!;
        fields.MilitaryLevel = (ushort)w[1];
        for (var level = 0; level < 5; level++)
        {
            players.KnightsAt[Player][level] = w[2 + level];
        }

        players.Morale[Player] = new Morale { Value = w[11] };
        players.Strength[Player] = w[12];
        var stock = f[3].Split(',').Select(Hex).ToArray();
        (fields.Stock[9], fields.Stock[10], fields.Stock[12], fields.Stock[13]) = (
            (ushort)stock[0],
            (ushort)stock[1],
            (ushort)stock[2],
            (ushort)stock[3]
        );
        if (f[4] != "-")
        {
            foreach (var list in f[4].Split('/'))
            {
                var parts = list.Split('=');
                var entries = parts[1].Split(';');
                for (var entry = 0; entry < entries.Length; entry++)
                {
                    var v = entries[entry].Split(',').Select(Hex).ToArray();
                    players.GoalsOf(Player)!.Put(FirstGoal + Hex(parts[0]), entry, (ushort)v[2], v[0], v[1]);
                }
            }
        }

        var settlerBytes = f[7] is "-" or ""
            ? []
            : f[7]
                .Split(';')
                .ToDictionary(item => Hex(item.Split('=')[0]), item => Convert.FromHexString(item.Split('=')[1]));
        // Slot 0 holds none, as the original's tables do.
        var settlers = new SettlerTable { new Settler(new Jobless(), 0, 0, 0, 0, new WaitsInCastle()) };
        for (var slot = 1; slot <= settlerBytes.Keys.DefaultIfEmpty(0).Max(); slot++)
        {
            settlers.Add(new Settler(new Knight(settlerBytes[slot][0] / 4 - 22), 0, 0, 0, 0, new WaitsInCastle()));
        }

        var buildings = new BuildingTable { new Building(TypeOf(10), 0, 0, 0, constructing: false) };
        var items = f[5]
            .Split(';')
            .ToDictionary(item => Hex(item.Split('=')[0]), item => Convert.FromHexString(item.Split('=')[1]));
        for (var slot = 1; slot <= items.Keys.Max(); slot++)
        {
            var bytes = items[slot];
            var position = bytes[0] | (bytes[1] << 8);
            var building = new Building(
                TypeOf((bytes[4] >> 2) & 0x1f),
                (position >> 2) & 31,
                position >> 8,
                0,
                constructing: (bytes[4] & 0x80) != 0
            )
            {
                Player = bytes[4] & 3,
                EnemyDistance = bytes[5] & 3,
                Occupied = (bytes[5] & 0x10) != 0,
            };
            // The building's knights: the chain from the settler its word at 10 names, each settler naming the next at 14.
            for (
                var knight = bytes[10] | (bytes[11] << 8);
                knight != 0;
                knight = settlerBytes[knight][14] | (settlerBytes[knight][15] << 8)
            )
            {
                building.Knights.Add(knight);
            }

            buildings.Add(building);
        }

        var map = new Map(MapSize.Offered[0]);
        foreach (var item in f[6].Split(';'))
        {
            var p = item.Split(',').Select(Hex).ToArray();
            ref var node = ref map.At(p[0], p[1]);
            // The four bytes of record A as the map form holds them (docs/rules/map-form.md): the flags, the height with the owner bits, the terrain, and the object.
            node.Roads = new RoadSet { Bits = (byte)(p[2] & 0x3f) };
            node.LakeMark = (p[2] & 0x40) != 0;
            node.FlagMark = (p[2] & 0x80) != 0;
            node.Height = p[3] & 0x1f;
            node.Owner = new Owner { Code = p[3] >> 5 };
            node.Upper = new Terrain { Code = p[4] >> 4 };
            node.Lower = new Terrain { Code = p[4] & 0xf };
            node.Object = new MapObject { Code = (byte)(p[5] & 0x7f) };
            node.WaterTriangle = (p[5] & 0x80) != 0;
            if (p[6] != 0)
            {
                node.LinkTo(p[6]);
            }
        }

        return new World
        {
            Players = players,
            Map = map,
            Buildings = buildings,
            Settlers = settlers,
            Tables = MadeProgram.MadeTables().WithCatalog(Catalog()),
            Draws = new StepDraws(
                new RandomGenerator
                {
                    W0 = (ushort)seed[0],
                    W1 = (ushort)seed[1],
                    W2 = (ushort)seed[2],
                }
            ),
            Total = Hex(f[8].Split(',')[1]),
        };
    }

    static string Lists(GoalLists goals) =>
        string.Join(
            ";",
            Enumerable
                .Range(0, AttackPlan.Goals)
                .SelectMany(goal =>
                    Enumerable
                        .Range(0, GoalLists.Entries)
                        .Select(entry => (goal, entry: goals[FirstGoal + goal, entry]))
                        .Where(item => item.entry.Score != 0)
                        .Select(item => $"{item.goal:x}:{item.entry.X:x},{item.entry.Y:x},{item.entry.Score:x}")
                )
        );

    // The task's two observable calls, in the recording's notation: the survey S and the attack A(count).
    static (string Calls, string Generator, string Lists, string Cause) Run(string command)
    {
        var world = Build(command);
        var before = Enumerable.Range(0, world.Map.Count).Select(index => world.Map.At(index)).ToArray();
        var calls = new List<string>();
        var causes = new List<string>();
        var sink = new CommandSink(
            world.Players,
            () => 0,
            (sent, cause) =>
            {
                calls.Add($"A({sent.Value:x})@{sent.X},{sent.Y}");
                causes.Add(cause);

                return sent.Kind == CommandKind.Attack;
            }
        );
        var opponent = new ComputerOpponent(
            world.Players,
            world.Map,
            world.Buildings,
            [],
            world.Tables,
            world.Draws,
            _ => true
        );
        var task = new AttackTask(
            world.Players,
            world.Map,
            world.Buildings,
            world.Settlers,
            opponent,
            world.Tables.AttackChances!.Words,
            (_, _, _) => world.Total,
            world.Draws,
            _ => calls.Add("S"),
            () => sink
        );

        task.Run(Player);

        Enumerable
            .Range(0, world.Map.Count)
            .Select(index => world.Map.At(index))
            .Should()
            .Equal(before, because: "the task writes no map byte");
        var generator = world.Draws.Generator;

        return (
            string.Join(" ", calls),
            $"{generator.W0:x},{generator.W1:x},{generator.W2:x}",
            Lists(world.Players.GoalsOf(Player)!),
            string.Join(",", causes.Distinct())
        );
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheTaskSendsTheRecordedAttackOrHandsTheTurnToTheSurveyAndLeavesTheRecordedState(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var expected = scenario.Lines[0];
        var recorded = expected["ev"].Split('+').Where(call => call[0] is 'S' or 'A').ToList();
        var target = expected["t"].Split(',').Select(Hex).ToArray();

        var (calls, generator, lists, cause) = Run(scenario.Command);

        // The recording's A(count) carries no node: the target is the node it left in the block's words +0xfc and +0xfe.
        var wanted = string.Join(
            " ",
            recorded.Select(call => call[0] == 'A' ? $"{call}@{target[0]},{target[1]}" : call)
        );
        calls.Should().Be(wanted, because: "the calls the task made");
        generator.Should().Be(expected["g"], because: "the draws");
        lists
            .Should()
            .Be(expected["l"] == "-" ? string.Empty : expected["l"], because: "the entries left in the goal lists");
        if (calls.Contains('A'))
        {
            cause.Should().Be(AttackTask.Name);
        }
    }

    [TestMethod]
    public void WhereTheTargetHoldsNoFinishedMilitaryBuildingTheScanStartsAgainFromTheGoalsList()
    {
        // Goal 0's best entry (10,10) holds a site of a guard hut (object code 2), its second (14,10) an enemy guard hut; goal 1's first entry
        // (12,10) is greater and lies within the site's object code and one past the list, where the original's scan goes on (triage #600).
        // The stand-in (ADR 0026): the site's entry is cleared, the scan starts again from goal 0's list, and goal 1's entry keeps its mark.
        const string Command =
            "aiattack:0001,0002,0003:9000,4,0,0,0,2,3,67a7,100,1,100,400,40:100,100,100,100:0=a,a,100;e,a,80/1=c,a,200:"
            + "1=280a0000ac13000000000100000000000000;2=300a00002c13000000000200000000000000;3=380a00002c13000000000300000000000000:"
            + "a,a,0,80,0,2,1,0;c,a,0,80,0,2,2,0;e,a,0,80,0,2,3,0;8,a,0,a0,0,0,0,0:"
            + "1=5c000000000000000000000000000000;2=5c000000000000000000000000000000;3=5c000000000000000000000000000000:1,20";

        var (calls, _, lists, _) = Run(Command);

        calls.Should().Be("A(1)@14,10", because: "the task attacks the goal's next best entry");
        lists.Should().Be("1:c,a,200", because: "the next goal's entry keeps its mark");
    }

    [TestMethod]
    public void WhereTheGoalsListHoldsNoMarkAfterSuchATargetTheTaskEndsWithNoSurveyAndNoCommand()
    {
        // Goal 0 holds only the site's entry; goal 1's greater entry lies where the original's scan goes on.
        const string Command =
            "aiattack:0001,0002,0003:9000,4,0,0,0,2,3,67a7,100,1,100,400,40:100,100,100,100:0=a,a,100/1=c,a,200:"
            + "1=280a0000ac13000000000100000000000000;2=300a00002c13000000000200000000000000:"
            + "a,a,0,80,0,2,1,0;c,a,0,80,0,2,2,0;8,a,0,a0,0,0,0,0:"
            + "1=5c000000000000000000000000000000;2=5c000000000000000000000000000000;3=5c000000000000000000000000000000:1,20";

        var (calls, _, lists, _) = Run(Command);

        calls.Should().BeEmpty(because: "the goal's list holds no mark left");
        lists.Should().Be("1:c,a,200", because: "the next goal's entry keeps its mark");
    }

    [TestMethod]
    public void TheRotationsSlots4And12RunTheAttackTaskAndNoOtherSlotDoes()
    {
        // The scenario with no target list hands every run of the task to the survey, which tells a run of the task from the executor's own surveys.
        var world = Build(Load().Single(scenario => scenario.Name == "pick-no-marks").Command);
        var fromTask = new List<int>();
        var turn = 0;
        var task = new AttackTask(
            world.Players,
            world.Map,
            world.Buildings,
            world.Settlers,
            new ComputerOpponent(world.Players, world.Map, world.Buildings, [], world.Tables, world.Draws, _ => true),
            world.Tables.AttackChances!.Words,
            (_, _, _) => 0,
            world.Draws,
            _ => fromTask.Add(turn),
            () => throw new InvalidOperationException("The task found no target, so it sends nothing.")
        );
        var executor = ComputerExecutor.Of(
            world.Players,
            _ => { },
            new Census(
                world.Players,
                [],
                [],
                new StorageTable(RingSearchesTests.Catalog()),
                RingSearchesTests.Catalog()
            ),
            new SitePruning(world.Map, world.Tables, world.Players),
            attack: task
        );
        world.Players.SetExecutorState(Player, ComputerExecutor.Rotating);
        world.Players.FieldsOf(Player)!.ExecutorCount = 0;

        for (turn = 1; turn <= 8 * ComputerExecutor.Slots * 2; turn++)
        {
            executor.Turn(Player);
        }

        // From the count 0 the task turns are the counts 8, 16, 24, ..., and the count 8 * s runs slot s.
        fromTask.Should().Equal(8 * 4, 8 * 12, 8 * (4 + 16), 8 * (12 + 16));
    }

    [TestMethod]
    [DynamicData(nameof(ChanceCases))]
    public void TheChanceIsTheWordTheOriginalHoldsTheFirstDrawAgainst(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var recorded = scenario.Lines[0]["ev"].Split('+')[0][1..].Split('/').Select(Hex).ToArray();
        var world = Build(scenario.Command);
        var fields = world.Players.FieldsOf(Player)!;
        var words = world.Players.WordsOf(Player);

        var chance = AttackPlan.Chance(
            world.Players.StrengthRatio[Player],
            fields.MilitaryLevel,
            world.Players.KnightsAt[Player],
            world.Players.Threshold(Player),
            words[2],
            world.Tables.AttackChances!.Words
        );

        chance.Should().Be((ushort)recorded[0]);
        world.Draws.Draw().Should().Be((ushort)recorded[1], because: "the first draw");
    }
}
