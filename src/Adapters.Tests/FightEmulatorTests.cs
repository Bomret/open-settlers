using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The lines of military-fight.txt are the output of the emulator verb fight (tools/GhidraDump/emulate.py, ADR 0008): two knights of different
// players, a defender in the guard hut of the second party and an attacker on its flag (or two knights that meet in the free walk), run
// through the original's turn routine at the passes of their slots, with the morale of both players and the generator's words given
// (docs/rules/military-fight.md). The engine stages the same two knights on the same map with the same generator, in table slots that
// stand at the same phase of the settler slice as the emulator's (a slot, modulo 16, picks the pass of a turn), and must give the same
// winner, the same 16 bytes of each knight at every pass (the link words are the slots of the other knight, translated), the same draws of the
// generator at the same passes, the same counts of the players' knights, and the same byte 8 of the building. The numbers are the program's
// own (INV-0001); a stand-in table plays no part here.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class FightEmulatorTests
{
    const string Recording = "military-fight.txt";

    // The knights' names in a line of the recording, in the order the tests list them: the attacker, then the defenders from the head of the building's list.
    static readonly string[] Names = ["a", "d", "d1", "d2"];

    static readonly ConcurrentDictionary<string, Timeline> Timelines = new();

    public static IEnumerable<object[]> Scenarios => Load().Select(scenario => new object[] { scenario.Name });

    static List<EmulatorFixture.Scenario> Load() => EmulatorFixture.Load(Recording);

    // What the engine did, pass by pass, after the staging: for each pass the 16-byte tokens of the knights (by name), the draws of the pass,
    // the players' counts of knights, and the byte 8 of the building.
    sealed record Timeline
    {
        public required List<Dictionary<string, string>> Tokens { get; init; }

        public required List<string> Draws { get; init; }

        public required List<string> Counts { get; init; }

        public required List<string> Byte8 { get; init; }

        // Bit 4 of byte 5: the occupied bit, which stays set while the defenders are out.
        public List<bool> Occupied { get; } = [];

        public required string Winner { get; init; }
    }

    // What the recording holds for each pass, carried forward from the start line and the pass lines.
    sealed record Expected
    {
        public required List<Dictionary<string, string>> Tokens { get; init; }

        public required List<string> Draws { get; init; }

        public required List<string> Counts { get; init; }

        public required List<string> Byte8 { get; init; }

        public List<bool> Occupied { get; } = [];

        public required string Winner { get; init; }
    }

    static bool OccupiedBit(string item) => (Convert.ToInt32(item[2..4], 16) & 0x10) != 0;

    static Expected ExpectedOf(EmulatorFixture.Scenario scenario)
    {
        var start = scenario.Lines.Single(line => line.ContainsKey("start"));
        var last = int.Parse(
            scenario.Lines.Single(line => line.ContainsKey("end"))["pass"],
            CultureInfo.InvariantCulture
        );
        var tokens = Names.Where(start.ContainsKey).ToDictionary(name => name, name => start[name]);
        var counts = start["counts"];
        var byte8 = start["b"][8..10];
        var occupied = OccupiedBit(start["b"]);
        var expected = new Expected
        {
            Tokens = [],
            Draws = [],
            Counts = [],
            Byte8 = [],
            Winner = scenario.Lines.Single(line => line.ContainsKey("end"))["winner"],
        };
        var passes = scenario
            .Lines.Where(line => line.ContainsKey("pass") && !line.ContainsKey("end"))
            .ToDictionary(line => int.Parse(line["pass"], CultureInfo.InvariantCulture));
        // Where the attacker wins every fight the recording goes on into the capture of the building (the conquest, which the fight does not
        // reach): the passes up to the attacker's next change after its last state 0x2c are the fight's.
        var through = last;
        if (!scenario.Name.StartsWith("field-", StringComparison.Ordinal) && expected.Winner == "attacker")
        {
            var attackerLines = passes.Where(pair => pair.Value.ContainsKey("a")).OrderBy(pair => pair.Key).ToList();
            var lastCall = attackerLines.FindLastIndex(pair =>
                pair.Value["a"].Split('.')[1].StartsWith("2C", StringComparison.Ordinal)
            );
            through = attackerLines[lastCall + 1].Key - 1;
        }

        for (var pass = 0; pass <= through; pass++)
        {
            var draws = "";
            if (passes.TryGetValue(pass, out var line))
            {
                foreach (var name in Names.Where(line.ContainsKey))
                {
                    tokens[name] = line[name];
                }

                counts = line.GetValueOrDefault("counts", counts);
                byte8 = line.TryGetValue("b", out var b) ? b[8..10] : byte8;
                occupied = line.TryGetValue("b", out var item) ? OccupiedBit(item) : occupied;
                draws = line.GetValueOrDefault("draws", "");
            }

            expected.Tokens.Add(tokens.ToDictionary());
            expected.Draws.Add(draws);
            expected.Counts.Add(counts);
            expected.Byte8.Add(byte8);
            expected.Occupied.Add(occupied);
        }

        return expected;
    }

    // The slots the emulator gave the knights, read from the recording: the defenders from the head of the building's list (the tail, the first
    // to come out, has the lowest slot and the slots of a building are consecutive), and the attacker's place in the settler slice. In the free
    // walk the walker's slot is the link word of the knight it met, and the other's place in the slice is the pass of its first turn.
    static (int AttackerPhase, int FirstDefenderPhase, List<int> Defenders, int Attacker) EmulatorSlots(
        EmulatorFixture.Scenario scenario
    )
    {
        var field = scenario.Command.Split(':').ElementAtOrDefault(9) == "field";
        var passes = scenario.Lines.Where(line => line.ContainsKey("pass") && !line.ContainsKey("end")).ToList();
        static int Link(string token) => Convert.ToInt32(token.Split('.')[2][2..4] + token.Split('.')[2][..2], 16);
        static bool In(Dictionary<string, string> line, string key, string state) =>
            line.TryGetValue(key, out var token) && token.Split('.')[1].StartsWith(state, StringComparison.Ordinal);
        if (field)
        {
            // The walker's slot is the link word of the knight it met (state 0x37); the met knight's first turn of its own is the pass that
            // takes it from 0x37 to 0x38.
            var walker = Link(passes.First(line => In(line, "d", "37"))["d"]);
            var met = int.Parse(passes.First(line => In(line, "d", "38"))["pass"], CultureInfo.InvariantCulture);

            return (walker & 15, (met + 1) & 15, [walker + 1], walker);
        }

        // The attacker's first turn is the first pass at which its bytes change, at the phase one above the pass.
        var first = int.Parse(passes.First(line => line.ContainsKey("a"))["pass"], CultureInfo.InvariantCulture);
        var tail = Link(passes.First(line => In(line, "a", "2D"))["a"]);
        var count = scenario.Command.Split(':')[7].Split(',')[1].Length;

        return (
            (first + 1) & 15,
            tail & 15,
            [.. Enumerable.Range(0, count).Select(index => tail + count - 1 - index)],
            -1
        );
    }

    sealed record Staged
    {
        public required Game Game { get; init; }

        // The engine slot of each knight, by name.
        public required Dictionary<string, int> Slots { get; init; }

        // The emulator's slot for each engine slot of a knight: what a link word is translated by.
        public required Dictionary<int, int> Emulator { get; init; }

        public required Building Hut { get; init; }

        // The morale word of both players, which the emulator holds: the engine's morale step at the last phase of a cycle would move it.
        public required int Morale { get; init; }
    }

    // Fills the settler table with settlers that take no turn until the next slot is at the phase of the slice the emulator's slot is.
    static void PadTo(Game game, int phase)
    {
        while (game.Settlers.Count % 16 != phase)
        {
            var slot = game.StandKnight(60, 60, 0);
            game.Settlers[slot].Activity = new RawState { StateCode = 0 };
        }
    }

    // fight:NAME:N:SEED:L:cx,cy:BX,BY,T:AL,DLS,MORALE:PASSES[:MODE[:W0,W1,W2]], as the verb takes it.
    static Staged Stage(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var command = scenario.Command.Split(':');
        MapSize.TryFromValue(int.Parse(command[2], CultureInfo.InvariantCulture), out var size, out _);
        var seed = command[3].Split(',').Select(word => Convert.ToUInt16(word, 16)).ToArray();
        var tables = TestProgram.Tables();
        var map = MapGenerator.Generate(
            tables,
            new MapSeed
            {
                W0 = seed[0],
                W1 = seed[1],
                W2 = seed[2],
            },
            size!
        );
        var words = scenario
            .Lines.Single(line => line.ContainsKey("start"))["rng"]
            .Split(',')
            .Select(word => Convert.ToUInt16(word, 16))
            .ToArray();
        // The generator the passes start from: nothing of the staging draws, which the end of it checks.
        var generator = new RandomGenerator
        {
            W0 = words[0],
            W1 = words[1],
            W2 = words[2],
        };
        map.Generator = generator;
        var game = GameFactory.Create(
            tables,
            map,
            int.Parse(command[4], CultureInfo.InvariantCulture),
            setup: Setups.ReplayWithSecondParty()
        );
        var field = command.ElementAtOrDefault(9) == "field";
        var building = command[6].Split(',').Select(int.Parse).ToArray();
        var fighters = command[7].Split(',');
        var level = int.Parse(fighters[0], CultureInfo.InvariantCulture);
        var levels = fighters[1].Select(digit => digit - '0').ToList();
        var (attackerPhase, defenderPhase, defenderSlots, attackerSlot) = EmulatorSlots(scenario);
        var types = new Dictionary<int, BuildingType>
        {
            [11] = BuildingType.GuardHut,
            [21] = BuildingType.Watchtower,
            [22] = BuildingType.LargeCastle,
        };
        game.PlaceFinishedBuilding(types[building[2]], building[0], building[1], 1).Should().BeTrue();
        // The knights from the tail of the list, which comes out first, to its head; the engine's list holds them oldest first.
        if (!field)
        {
            PadTo(game, defenderPhase);
            game.StandKnightsInBuilding(
                    building[0],
                    building[1],
                    [.. Enumerable.Range(0, levels.Count).Select(index => (Job)new Knight(levels[^(index + 1)]))]
                )
                .Should()
                .BeNull();
        }

        var hut = game.Buildings.Single(candidate => candidate.X == building[0] && candidate.Y == building[1]);
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 0,
                Y = 0,
            }
        );
        game.ApplyCommands();
        var flag = game.Flags[hut.Flag];
        var slots = new Dictionary<string, int>();
        var emulator = new Dictionary<int, int>();
        // The defenders from the head of the list are the last knights the engine made.
        for (var index = 0; !field && index < levels.Count; index++)
        {
            slots[Names[1 + index]] = hut.Knights[^(index + 1)];
            emulator[hut.Knights[^(index + 1)]] = defenderSlots[0] - index;
        }

        if (field)
        {
            // The walker's meeting: a knight of the second party stands east of the flag in the free walk with its vector west.
            PadTo(game, defenderPhase);
            var defender = game.StandKnight(flag.X + 1, flag.Y, 1);
            game.Settlers[defender].TakeUp(new Knight(levels[0]));
            game.Settlers[defender].Activity = new KnightWalks
            {
                Trip = new Trip
                {
                    Remaining = new Vector(-6, 0),
                    Purpose = new Attacks(),
                    Memory = 0x35,
                },
            };
            game.Settlers[defender].Timer = 0;
            slots["d"] = defender;
            emulator[defender] = defenderSlots[0];
        }

        PadTo(game, attackerPhase);
        var attacker = game.StandKnight(flag.X, flag.Y, 0);
        game.Settlers[attacker].TakeUp(new Knight(level));
        game.Settlers[attacker].Activity = field
            ? new KnightWalks
            {
                Trip = new Trip
                {
                    Remaining = new Vector(6, 0),
                    Purpose = new Attacks(),
                    Memory = 0x35,
                },
            }
            : new AtEnemyFlag
            {
                Trip = new Trip
                {
                    Remaining = new Vector(0, 0),
                    Purpose = new Attacks(),
                    Memory = 0x34,
                },
            };
        slots["a"] = attacker;
        emulator[attacker] = Math.Max(attackerSlot, 0);
        // The players hold exactly these knights: the weight of each, and the morale word of both.
        var players = game.Players;
        foreach (var player in new[] { 0, 1 })
        {
            Array.Clear(players.KnightsAt[player]);
            players.Strength[player] = 0;
            players.Morale[player] = new Morale { Value = Convert.ToInt32(fighters[2], 16) };
        }

        players.KnightsAt[0][level] = 1;
        players.Strength[0] = 1 << level;
        foreach (var made in levels)
        {
            players.KnightsAt[1][made]++;
            players.Strength[1] += 1 << made;
        }

        // The emulator runs the fight's knights alone: no other settler takes a turn that draws, and no node holds what the map's object pass
        // draws for.
        foreach (var slot in Enumerable.Range(0, game.Settlers.Count).Where(slot => !slots.ContainsValue(slot)))
        {
            game.Settlers[slot].Activity = new RawState { StateCode = 0 };
        }

        var map2 = game.Map;
        for (var index = 0; index < map2.Size.Width * map2.Size.Height; index++)
        {
            ref var node = ref map2.At(index);
            node.LakeDetail = 0;
            if (
                node.Object.Kind is MapObjectKind.Stump or MapObjectKind.FallingTree or MapObjectKind.Sapling
                || node.Object.AfterObjectPass is not null
                || node.Object.Code is >= MapObject.FirstDecayingCode and < MapObject.EndDecayingCode
            )
            {
                node.Object = MapObject.None;
            }
        }

        game.RandomState.Should().Be(generator, because: $"{name}: the staging draws nothing");

        return new Staged
        {
            Game = game,
            Slots = slots,
            Emulator = emulator,
            Hut = hut,
            Morale = Convert.ToInt32(fighters[2], 16),
        };
    }

    static string Token(Staged staged, int slot)
    {
        var hex = OpenSettlers.Adapters.Testing.WorkerBytes.Hex(staged.Game.Settlers[slot], staged.Game.Map.Size.Width);
        var link = Convert.ToInt32(hex[30..32] + hex[28..30], 16);
        var words = staged.Emulator.TryGetValue(link, out var emulatorSlot)
            ? $"{emulatorSlot & 0xff:X2}{emulatorSlot >> 8:X2}"
            : hex[28..32];

        return $"{hex[..4]}.{hex[20..28]}.{words}.{hex[8..16]}";
    }

    static string Counts(Game game) =>
        string.Join(
            ",",
            new[] { 0, 1 }.Select(player =>
                $"{game.Players.Strength[player]}/{string.Join(".", game.Players.KnightsAt[player])}"
            )
        );

    static Timeline Run(string name) =>
        Timelines.GetOrAdd(
            name,
            _ =>
            {
                var staged = Stage(name);
                var game = staged.Game;
                var scenario = Load().Single(candidate => candidate.Name == name);
                var last = int.Parse(
                    scenario.Lines.Single(line => line.ContainsKey("end"))["pass"],
                    CultureInfo.InvariantCulture
                );
                var timeline = new Timeline
                {
                    Tokens = [],
                    Draws = [],
                    Counts = [],
                    Byte8 = [],
                    Winner = "",
                };
                for (var pass = 0; pass <= last; pass++)
                {
                    var before = game.RandomState;
                    foreach (var player in new[] { 0, 1 })
                    {
                        game.Players.Morale[player] = new Morale { Value = staged.Morale };
                    }

                    game.Tick();
                    var after = game.RandomState;
                    var draws = new List<string>();
                    for (
                        var walk = before;
                        walk != after && draws.Count < 300;
                        draws.Add(walk.W0.ToString("X4", CultureInfo.InvariantCulture))
                    )
                    {
                        walk = walk.Step();
                    }

                    timeline.Draws.Add(string.Join(",", draws));
                    timeline.Tokens.Add(
                        staged
                            .Slots.Where(slot =>
                                slot.Value < game.Settlers.Count && game.Settlers[slot.Value].Activity.Code != 0
                            )
                            .ToDictionary(slot => slot.Key, slot => Token(staged, slot.Value))
                    );
                    timeline.Counts.Add(Counts(game));
                    timeline.Byte8.Add($"{staged.Hut.Knights.Count * 16 + staged.Hut.KnightsComing:X2}");
                    timeline.Occupied.Add(staged.Hut.Occupied);
                }

                return timeline with
                {
                    Winner =
                        game.Players.Strength[0] == 0 ? "defender"
                        : game.Players.Strength[1] == 0 ? "attacker"
                        : "none",
                };
            }
        );

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheWinnerIsTheEmulatorsWinner(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);

        Run(name).Winner.Should().Be(ExpectedOf(scenario).Winner, because: $"{name}: the winner");
    }

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheKnightsTakeTheEmulatorsBytesAtTheSamePasses(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var expected = ExpectedOf(scenario);
        var timeline = Run(name);

        for (var pass = 0; pass < expected.Tokens.Count; pass++)
        {
            foreach (var (knight, token) in timeline.Tokens[pass])
            {
                token
                    .Should()
                    .Be(expected.Tokens[pass][knight], because: $"{name}: the knight {knight} after pass {pass}");
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheFightDrawsTheEmulatorsGeneratorWordsAtTheSamePasses(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var expected = ExpectedOf(scenario);
        var timeline = Run(name);

        timeline
            .Draws.Take(expected.Draws.Count)
            .Should()
            .Equal(expected.Draws, because: $"{name}: the draws of each pass");
    }

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheLossesFallAtTheEmulatorsPassesAndTheBuildingKeepsTheEmulatorsByte8(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var expected = ExpectedOf(scenario);
        var timeline = Run(name);

        timeline
            .Counts.Take(expected.Counts.Count)
            .Should()
            .Equal(expected.Counts, because: $"{name}: the players' strength and counts of knights");
        if (!name.StartsWith("field-", StringComparison.Ordinal))
        {
            timeline
                .Byte8.Take(expected.Byte8.Count)
                .Should()
                .Equal(expected.Byte8, because: $"{name}: the building's byte 8");
            timeline
                .Occupied.Take(expected.Occupied.Count)
                .Should()
                .Equal(expected.Occupied, because: $"{name}: the building's occupied bit (byte 5 bit 4)");
        }
    }
}
