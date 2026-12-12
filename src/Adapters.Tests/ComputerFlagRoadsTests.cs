using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The lines of computer-flag-roads.txt are the output of the emulator verb roadtask: (tools/GhidraDump/emulate.py), without the leading "EMU ". The verb
// starts a game as road: does (a castle on a generated map, flags, roads), fills the captured list (+0x1bc), the sweep's cursor (+0x1a0), and the two
// waiting-settler words the task reads, and runs the roads-and-flags task 0x469db4 one or more times (docs/rules/computer-flag-roads.md). A "place" line is
// the flag the task puts between a captured flag and a far one, a "commit" line a road the task's searches built, and a "done" line the cursor, the list,
// and the changes of the run. The original's player is 0; the engine's computer players are 1 to 3, so the same world is built for player 1: the map and
// the roads do not depend on the player's number.
[TestClass]
public sealed class ComputerFlagRoadsTests
{
    const string Fixture = "computer-flag-roads.txt";

    public static IEnumerable<object[]> Runs =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Runs))]
    [TestCategory(Needs.Install)]
    public void TheTaskBuildsTheFlagsAndRoadsAndLeavesTheStateTheEmulatorsTaskDoes(string run)
    {
        var scenario = EmulatorFixture.Load(Fixture).Single(s => s.Name == run);
        var command = scenario.Command["roadtask:".Length..].Split(':');
        var lines = LinesOf(run);
        var header = Fields(lines[0]);
        MapSize.TryFromValue(int.Parse(header["size"], CultureInfo.InvariantCulture), out var size, out _);
        var map = MapGenerator.Generate(TestProgram.Tables(), RoadBuildingTests.ParseSeed(header["seed"]), size!);
        var castle = header["castle"].Split(',').Select(int.Parse).ToArray();
        var game = GameFactory.Create(
            TestProgram.Tables(),
            map,
            int.Parse(header["level"], CultureInfo.InvariantCulture),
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
                            Character = new Character { Value = 3 },
                            Intelligence = new Intelligence { Value = 20 },
                        },
                    },
                ],
            }
        );
        Setup(game, CommandKind.PlaceCastle, castle[0], castle[1]);
        foreach (var flag in command[4].Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var tile = flag.Split(',').Select(int.Parse).ToArray();
            Setup(game, CommandKind.PlaceFlag, tile[0], tile[1]);
        }

        foreach (var road in command[5].Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = road.Split(',');
            Setup(
                game,
                CommandKind.BuildRoad,
                int.Parse(fields[0]),
                int.Parse(fields[1]),
                [.. fields[2].Select(c => c - '0')]
            );
        }

        var setup = command[6].Split('/');
        var player = game.Players.FieldsOf(1)!;
        foreach (var entry in setup[0].Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var at = entry.Split(',').Select(int.Parse).ToArray();
            player.Captured.Add(at[0], at[1]);
        }

        player.ScanCursor = CursorOf(setup[1], game.Map.Size.Width);
        player.Waiting[0] = (ushort)Convert.ToInt32(setup[2], 16);
        player.Waiting[21] = (ushort)Convert.ToInt32(setup[3], 16);
        var surveyed = false;
        var task = new FlagRoads(
            game.Players,
            game.Map,
            p => game.StorageOf(p).FlagSlot,
            game.Tables,
            () => new ComputerRoads(game.Tables, game.Map, game.Buildings, game.Network, game.Flags),
            () => game.Sink,
            _ => surveyed = true
        );
        var width = game.Map.Size.Width;
        for (var number = 1; number <= int.Parse(setup[4], CultureInfo.InvariantCulture); number++)
        {
            var label = $"{run} run {number}";
            var recorded = lines
                .Where(line => Fields(line)["run"] == number.ToString(CultureInfo.InvariantCulture))
                .ToList();
            var before = RoadBuildingTests.Snapshot(game.Map);
            var sent = game.AppliedCommands.Count;
            surveyed = false;
            task.Run(1);
            var expected = recorded
                .Where(line => line.Contains(" place at=") || line.Contains(" BUILT "))
                .Select(line => line.Contains(" place at=") ? $"flag {Between(line, " place at=", "")}" : Road(line))
                .ToList();
            var placed = recorded
                .Where(line => line.Contains(" place at=", StringComparison.Ordinal))
                .Select(line => Between(line, " place at=", ""))
                .ToHashSet();
            Events([.. game.AppliedCommands.Skip(sent)], placed).Should().Equal(expected, because: label);

            var done = Fields(recorded.Single(line => line.Contains(" done ")));
            surveyed.Should().Be(done["ended"] == "survey", because: label);
            player.ScanCursor.Should().Be(CursorOf(done["cursor"], width, reversed: true), because: label);
            Enumerable
                .Range(0, CapturedFlags.Capacity)
                .Count(i => player.Captured[i] is not null)
                .Should()
                .Be(0, because: $"{label}: the task takes every entry it reads");
            RoadBuildingTests
                .Changes(before, RoadBuildingTests.Snapshot(game.Map), width)
                .Should()
                .Be(Between(recorded.Single(line => line.Contains(" done ")), " changes=", " items="), because: label);
        }
    }

    // The commands the task sent as the lines show them: a flag it placed for itself, a road from its start with its path. A flag put at the end of a
    // road before the road is the commit's own, so it is no line, unless the recording shows the task placing a flag on that node (placed): the
    // road from the entry then ends at the flag the task put.
    static List<string> Events(List<Command> commands, HashSet<string> placed)
    {
        var events = new List<string>();
        for (var i = 0; i < commands.Count; i++)
        {
            var command = commands[i];
            if (command.Kind == CommandKind.PlaceFlag)
            {
                if (
                    !placed.Contains($"{command.X},{command.Y}")
                    && i + 1 < commands.Count
                    && commands[i + 1] is { Kind: CommandKind.BuildRoad } road
                    && End(road) == (command.X, command.Y)
                )
                {
                    continue;
                }

                events.Add($"flag {command.X},{command.Y}");
            }
            else if (command.Kind == CommandKind.BuildRoad)
            {
                events.Add($"road {command.X},{command.Y} {string.Concat(command.Directions!)}");
            }
        }

        return events;
    }

    static (int X, int Y) End(Command road)
    {
        var (x, y) = (road.X, road.Y);
        foreach (var direction in road.Directions!)
        {
            x += Direction.Steps[direction].Dx;
            y += Direction.Steps[direction].Dy;
        }

        return (x, y);
    }

    static string Road(string line) => $"road {Between(line, " from=", " type=")} {Between(line, " path=", " from=")}";

    // The recorded cursor is a byte offset: the row in the bits from 8 up, the column in the bits 2 to 6, and as the harness prints the dword's bytes
    // from the lowest, "48030000" is 0x0348.
    static int CursorOf(string text, int width, bool reversed = false)
    {
        var value = reversed
            ? Convert.ToInt32(string.Concat(Enumerable.Range(0, 4).Reverse().Select(i => text.Substring(2 * i, 2))), 16)
            : Convert.ToInt32(text, 16);

        return (value >> 8) * width + ((value & 0x7c) >> 2);
    }

    static string[] LinesOf(string run)
    {
        var lines = new List<string>();
        var inside = false;
        foreach (var line in File.ReadAllLines(Fixture))
        {
            if (
                line.StartsWith("# ", StringComparison.Ordinal) && line.Contains(" roadtask:", StringComparison.Ordinal)
            )
            {
                inside = line.StartsWith($"# {run} ", StringComparison.Ordinal);
            }
            else if (inside && line.Length > 0 && line[0] != '#')
            {
                lines.Add(line);
            }
        }

        return [.. lines];
    }

    static void Setup(Game game, int kind, int x, int y, int[]? directions = null) =>
        game
            .Sink.Send(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 1,
                    Kind = kind,
                    X = x,
                    Y = y,
                    Directions = directions,
                },
                "setup"
            )
            .Should()
            .BeTrue(because: $"the setup's command {kind} at {x},{y}");

    static string Between(string line, string from, string to)
    {
        var begin = line.IndexOf(from, StringComparison.Ordinal) + from.Length;
        if (to.Length == 0)
        {
            var end = line.IndexOf(' ', begin);

            return end < 0 ? line[begin..] : line[begin..end];
        }

        return line[begin..line.IndexOf(to, begin, StringComparison.Ordinal)];
    }

    static Dictionary<string, string> Fields(string line) =>
        line.Split(' ')
            .Select(word => word.Split('=', 2))
            .Where(pair => pair.Length == 2)
            .GroupBy(pair => pair[0])
            .ToDictionary(group => group.Key, group => group.Last()[1]);
}
