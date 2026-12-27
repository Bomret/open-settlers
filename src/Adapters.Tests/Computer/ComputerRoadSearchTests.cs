using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Tests.Transport;

namespace OpenSettlers.Tests.Computer;

// The lines of computer-roads.txt are the output of the emulator verb airoad: (tools/GhidraDump/emulate.py), without the leading "EMU ". The
// verb starts a game as road: does (a castle on a generated map, flags, roads) and runs the computer player's road code on it for the castle's
// player: the road search 0x46e00b (search kind r) or the flag search 0x46a599 (kind f), which ends in the road search. A line "list" holds the
// targets the search ended with as score/kind/path, a line "commit" each road the search handed to its commit 0x46f7cb with the map bytes and
// the flag items the commit changed, and a line "done" the player words the search left. ComputerRoads must list the same targets, hand over the
// same roads in the same order, and leave the same words; the commands the roads become (PlaceFlag and BuildRoad, ADR 0024) must change the map as
// the commit does.
[TestClass]
public sealed class ComputerRoadSearchTests
{
    const string Fixture = "computer-roads.txt";

    public static IEnumerable<object[]> Runs =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Runs))]
    [TestCategory(Needs.Install)]
    public void TheSearchesListTheTargetsAndBuildTheRoadsTheEmulatorsComputerPlayerDoes(string run)
    {
        var scenario = EmulatorFixture
            .Load(Fixture)
            .Single(scenario => scenario.Name == run)
            .Command["airoad:".Length..]
            .Split('#');
        var command = scenario[0].Split(':');
        var lines = LinesOf(run);
        var header = Fields(lines[0]);
        MapSize.TryFromValue(int.Parse(header["size"], CultureInfo.InvariantCulture), out var size, out _);
        var map = MapGenerator.Generate(TestProgram.Tables(), RoadBuildingTests.ParseSeed(header["seed"]), size!);
        var castle = header["castle"].Split(',').Select(int.Parse).ToArray();
        var game = GameFactory.Create(
            TestProgram.Tables(),
            map,
            int.Parse(header["level"], CultureInfo.InvariantCulture),
            setup: GameStart.Replay
        );
        Send(game, CommandKind.PlaceCastle, castle[0], castle[1]);
        // The scenario setting tr=, the lake of a scenario with water roads.
        RemovalGame.WriteTerrain(map, scenario.Length > 1 ? scenario[1]["tr=".Length..] : "");
        foreach (var flag in command[4].Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var tile = flag.Split(',').Select(int.Parse).ToArray();
            Send(game, CommandKind.PlaceFlag, tile[0], tile[1]);
        }

        foreach (var road in command[5].Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = road.Split(',');
            Send(
                game,
                CommandKind.BuildRoad,
                int.Parse(fields[0]),
                int.Parse(fields[1]),
                [.. fields[2].Select(c => c - '0')]
            );
        }

        // The finished buildings of the setup's last part (flag x,y,type), which stand north-west of their flags.
        foreach (var hut in command.ElementAtOrDefault(7)?.Split(';', StringSplitOptions.RemoveEmptyEntries) ?? [])
        {
            var fields = hut.Split(',').Select(int.Parse).ToArray();
            game.PlaceFinishedBuilding(TestCatalog.BuildingOf(fields[2]), fields[0] - 1, fields[1] - 1)
                .Should()
                .BeTrue(because: $"{run}: the hut at the flag {fields[0]},{fields[1]} has its site");
        }

        var roads = new ComputerRoads(game.Tables, game.Map, game.Buildings, game.Network, game.Flags);
        var storage = game.Flags.SlotAt(castle[0] + 1, castle[1] + 1);
        var width = game.Map.Size.Width;
        foreach (var group in lines.Where(line => line.Contains(" search=")).GroupBy(line => Fields(line)["search"]))
        {
            var spec = group.First(line => line.Contains('@')).Split(' ').First(word => word.Contains('@'));
            var label = $"{run} search {spec}";
            var kind = spec[0];
            var at = spec[2..].Split('/')[0].Split(',').Select(int.Parse).ToArray();
            var words = spec[2..].Split('/').Skip(1).Select(word => Convert.ToInt32(word, 16)).ToArray();
            var settings = new RoadSearchSettings
            {
                Mode = (short)words[0],
                Limit = words[2],
                Threshold = words[3],
                Refill = words[4],
                FreeSites = words[5] != 0,
            };
            var expected = group.Where(line => line.Contains(" BUILT ")).ToList();
            var built = 0;

            if (kind == 'r')
            {
                var recorded = group.Single(line => line.Contains(" list=")).Split(" list=")[1];
                string.Join(
                        ' ',
                        roads
                            .Candidates(0, at[0], at[1], settings)
                            .Select(c => $"{c.Score}/{(c.IsSite ? 1 : 0)}/{string.Concat(c.Directions)}")
                    )
                    .Should()
                    .Be(recorded, because: label);
            }

            bool Build(RoadPlan plan)
            {
                settings
                    .FreeSites.Should()
                    .BeFalse(because: $"{label}: the road command does not give the free-site commit's writes");
                var commit = Fields(expected[built]);
                var before = RoadBuildingTests.Snapshot(game.Map);
                $"{at[0]},{at[1]} {string.Concat(plan.Directions)} {plan.Score}"
                    .Should()
                    .Be($"{commit["from"]} {commit["path"]} {commit["score"]}", because: label);
                if (plan.EndsAtNewFlag)
                {
                    Send(game, CommandKind.PlaceFlag, plan.EndX, plan.EndY);
                }

                // A flag on a road splits it, so the count is taken after the flag.
                var count = game.Network.Roads.Count;
                Send(game, CommandKind.BuildRoad, at[0], at[1], [.. plan.Directions]);
                game.Network.Roads.Count.Should().Be(count + 1, because: label);
                var line = expected[built++];
                RoadBuildingTests
                    .Changes(before, RoadBuildingTests.Snapshot(game.Map), width)
                    .Should()
                    .Be(Between(line, " changes=", " items="), because: label);
                RoadBuildingTests.AssertItems(
                    label,
                    game.Network.Roads[^1],
                    line,
                    plan.EndsAtNewFlag ? game.Flags.SlotAt(plan.EndX, plan.EndY) : -1
                );

                return true;
            }

            var done = Fields(group.Single(line => line.Contains(" done=")));
            var result = settings;
            if (kind == 'r')
            {
                roads.Run(0, at[0], at[1], settings, Build);
            }
            else
            {
                result = roads.ConnectFlag(0, at[0], at[1], slot => slot == storage, Build) ?? settings;
            }

            if (settings.FreeSites)
            {
                // With bit 4 set the original's commit leaves the +4 bits of the flag items alone, which the road command's roads
                // never do for a land road, and it calls 0x4655d4 for a site in node state 7: the engine hands none of these roads over.
                built.Should().Be(0, because: label);
                expected
                    .Select(line => line[(line.IndexOf(" items=", StringComparison.Ordinal) + " items=".Length)..])
                    .Should()
                    .AllSatisfy(items => items.Should().NotContain(":4=", because: $"{label}: byte 4 of a flag item"));

                continue;
            }

            built.Should().Be(expected.Count, because: label);
            $"{result.Result:X4} {(ushort)result.Mode:X4} {result.Limit:X4} {result.Threshold:X4}"
                .Should()
                .Be($"{done["done"]} {done["a4"]} {done["lim"]} {done["thr"]}", because: label);
        }
    }

    // The recorded lines of a scenario: those between its "# name airoad:..." line and the next scenario's.
    static string[] LinesOf(string run)
    {
        var lines = new List<string>();
        var inside = false;
        foreach (var line in File.ReadAllLines(Fixture))
        {
            if (line.StartsWith("# ", StringComparison.Ordinal) && line.Contains(" airoad:", StringComparison.Ordinal))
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

    static void Send(Game game, int kind, int x, int y, int[]? directions = null)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = kind,
                X = x,
                Y = y,
                Directions = directions,
            }
        );
        game.ApplyCommands();
    }

    static string Between(string line, string from, string to)
    {
        var begin = line.IndexOf(from, StringComparison.Ordinal) + from.Length;

        return line[begin..line.IndexOf(to, begin, StringComparison.Ordinal)];
    }

    static Dictionary<string, string> Fields(string line) =>
        line.Split(' ')
            .Select(word => word.Split('=', 2))
            .Where(pair => pair.Length == 2)
            .GroupBy(pair => pair[0])
            .ToDictionary(group => group.Key, group => group.Last()[1]);
}
