using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;

namespace OpenSettlers.Tests.Computer;

// computer-placement.txt holds the output of the emulator verb place (tools/GhidraDump/emulate.py, ADR 0008): the build task's placement 0x46d832 run once on
// the world of the verb update with a goal word, player block words, and goal lists, the calls into the game recorded and skipped. A recorded call is a
// command of the engine's placement: Building_Place (b) a PlaceBuilding, Flag_Place (f) a PlaceFlag, the geologist's request (g) a SendGeologist,
// Flag_TakeDown (d) a RemoveFlag, and Building_Remove (k) a RemoveBuilding; the road search (r) and the follow-up 0x4655d4 (a) are the placement's two
// callbacks, and the follow-up of the water road mode's flag is a TakeInRoads command. The placement must make the same calls at the same nodes with the same words of the player block and leave the same goal lists.
[TestClass]
public sealed class ComputerPlacementTests
{
    const string Recording = "computer-placement.txt";

    internal static int GoalOf(EmulatorFixture.Scenario scenario) =>
        int.Parse(scenario.Command.Split(':')[13], CultureInfo.InvariantCulture);

    public static IEnumerable<object[]> Cases =>
        EmulatorFixture.Load(Recording).Select(scenario => new object[] { scenario.Name });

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

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void ThePlacementMakesTheRecordedCallsAndLeavesTheRecordedGoalLists(string name)
    {
        var (scenario, calls, _, goals, _) = Replay(name);
        var final = scenario.Lines[^1];
        var recorded = scenario
            .Lines.Where(line => line.ContainsKey("call"))
            .Select(line =>
            {
                var node = line["node"].Split(',');
                var w = line["w"].Split(',');

                return $"{line["call"]} {node[0]},{node[1]} {w[0]},{w[1]},{w[2]},{w[3]},{w[4]},{w[5]} {line["byte3"]}";
            });
        // The recorded search is skipped, so the word +0x19e stays as it was after it, while the engine's search leaves its result there.
        static IEnumerable<string> AfterTheSearch(IEnumerable<string> lines)
        {
            var searched = false;
            foreach (var line in lines)
            {
                var parts = line.Split(' ');
                var words = parts[2].Split(',');
                if (searched)
                {
                    words[4] = "*";
                }

                searched |= parts[0] == "r";
                yield return $"{parts[0]} {parts[1]} {string.Join(',', words)} {parts[3]}";
            }
        }

        AfterTheSearch(calls).Should().Equal(AfterTheSearch(recorded));
        for (var list = 0; list < 26; list++)
        {
            Bytes(goals, list)
                .Should()
                .Be(final.GetValueOrDefault($"g{list}", new string('0', 96)), because: $"goal {list}");
        }
    }

    [TestMethod]
    public void TheRecordedPlacementOfGoalThreeBuildsABoatBuilder()
    {
        var name = EmulatorFixture.Load(Recording).Single(scenario => GoalOf(scenario) == 3).Name;

        var (_, _, _, _, sent) = Replay(name);

        sent.Where(command => command.Kind == CommandKind.PlaceBuilding)
            .Should()
            .ContainSingle()
            .Which.Building.Should()
            .Be(BuildingType.BoatBuilder);
    }

    // The recorded placement runs against the recorded world, the game answering each command with accept (all applied by default) and each road
    // search by the recording's outcomes.
    internal static (
        EmulatorFixture.Scenario Scenario,
        List<string> Calls,
        OpponentFields Fields,
        GoalLists Goals,
        List<Command> Sent
    ) Replay(string name, Func<Command, bool>? accept = null, ContentCatalog? catalog = null)
    {
        var scenario = EmulatorFixture.Load(Recording).Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var player = int.Parse(arguments[5], CultureInfo.InvariantCulture);
        var bytes = arguments[8].Split('/').Select(Hex).ToArray();
        var fieldWords = arguments[9].Split(',').Select(Hex).ToArray();
        var outcomes = arguments[12] == "-" ? "" : arguments[12];
        var goal = int.Parse(arguments[13], CultureInfo.InvariantCulture);
        var final = scenario.Lines[^1];
        var (map, buildings) = RingSearchesTests.World(
            uint.Parse(arguments[6], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            empty: arguments[7] == "empty",
            ownedBy: player,
            size: int.Parse(arguments[1], CultureInfo.InvariantCulture),
            mode: arguments[7]
        );
        var tables = MadeProgram
            .MadeTables(
                objectCounters: new ObjectCounterTable(Convert.FromHexString(Table(final, "table"))),
                objectSizes: Convert.FromHexString(Table(final, "sizes"))
            )
            .WithCatalog(catalog ?? RingSearchesTests.Catalog());
        var players = new PlayerBlocks(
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
                            Character = new Character { Value = 1 },
                            Intelligence = new Intelligence { Value = 10 },
                        },
                    },
                ],
            },
            characters: new CharacterTable([.. Enumerable.Range(0, 11).Select(_ => new ushort[CharacterTable.Words])])
        );
        var fields = players.FieldsOf(player)!;
        fields.Field368 = (ushort)fieldWords[0];
        fields.Field3ac = (ushort)fieldWords[1];
        fields.StartStock = (byte)fieldWords[2];
        fields.SiteBits = (byte)bytes[1];
        var owned = 0;
        if (arguments[10] != "-")
        {
            foreach (var pair in arguments[10].Split(';').Select(item => item.Split('=')))
            {
                var value = Hex(pair[1]);
                switch (pair[0])
                {
                    case "112/d":
                        owned = value;
                        break;
                    case "1b8":
                        fields.BuildThreshold = (ushort)value;
                        break;
                    case "1a8":
                        fields.Road.Refill = value;
                        break;
                    case "19e":
                        fields.Road.Result = value;
                        break;
                    case "1ba":
                        fields.Road.Threshold = value;
                        break;
                    case "19c":
                        fields.Road.Limit = value;
                        break;
                }
            }
        }

        var goals = players.GoalsOf(player)!;
        if (arguments[11] != "-")
        {
            foreach (var list in arguments[11].Split('/').Select(item => item.Split('=')))
            {
                var entries = list[1].Split(';');
                for (var entry = 0; entry < entries.Length; entry++)
                {
                    var values = entries[entry].Split(',');
                    goals.Put(
                        int.Parse(list[0], CultureInfo.InvariantCulture),
                        entry,
                        (ushort)Hex(values[0]),
                        int.Parse(values[1], CultureInfo.InvariantCulture),
                        int.Parse(values[2], CultureInfo.InvariantCulture)
                    );
                }
            }
        }

        var calls = new List<string>();
        List<Command> sent = [];
        var next = 0;
        string Snapshot(string call, int x, int y) =>
            $"{call} {x},{y} {fields.BuildThreshold:X4},{(ushort)fields.Road.Mode:X4},{fields.Road.Threshold:X4},{fields.Road.Limit:X4},{fields.Road.Result:X4},{fields.Road.Refill:X4} {fields.SiteBits:x}";
        char Outcome() => next < outcomes.Length ? outcomes[next++] : 'o';
        var placement = new ComputerPlacement(
            players,
            map,
            buildings,
            tables,
            _ => (bytes[0] & 1) != 0,
            _ => owned,
            (command, _) =>
            {
                sent.Add(command);
                var (call, x, y) = command.Kind switch
                {
                    CommandKind.PlaceBuilding => ("b", command.X, command.Y),
                    CommandKind.PlaceFlag => ("f", command.X, command.Y),
                    CommandKind.SendGeologist => ("g", command.X, command.Y),
                    CommandKind.RemoveFlag => ("d", command.X, command.Y),
                    CommandKind.TakeInRoads => ("a", command.X, command.Y),
                    _ => ("k", (command.X + 1) & (map.Size.Width - 1), (command.Y + 1) & (map.Size.Height - 1)),
                };
                calls.Add(Snapshot(call, x, y));

                // The recording gives the follow-up a result of its own.
                return command.Kind == CommandKind.TakeInRoads ? Outcome() == 'o' : accept?.Invoke(command) ?? true;
            },
            (_, x, y, settings) =>
            {
                calls.Add(Snapshot("r", x, y));

                return Outcome() == 'f' ? 0xffff : 0;
            },
            RingSearchesTests.Fixture
        )
        {
            AfterFlagHit = (_, x, y) =>
            {
                calls.Add(Snapshot("a", x, y));

                return Outcome() == 'o';
            },
        };

        placement.Place(player, goal);

        return (scenario, calls, fields, goals, sent);
    }

    // The tables of a scenario's last line (the object counter table and the size table).
    static string Table(Dictionary<string, string> line, string key) => line[key];
}
