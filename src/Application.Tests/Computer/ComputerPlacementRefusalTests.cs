using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Computer;

// The placement's commands go through the game's sink, which refuses what the rules do not allow (INV-0020). The engine ends the placement where
// a call fails (a departure: the original tests no result of the call, docs/rules/computer-build.md): no follow-up, geologist, or road search over a
// node that holds no building or flag. The raise of +0x1b8 stays, as the original keeps it. The recorded placements
// (computer-placement.txt) supply the worlds of the buildings, and the flag goal's world is built here; the game's answer is made up.
[TestClass]
public sealed class ComputerPlacementRefusalTests
{
    static IEnumerable<string> Names() =>
        EmulatorFixture.Load("computer-placement.txt").Select(scenario => scenario.Name);

    // The scenarios whose accepted run starts with the given call (b building, f flag).
    static List<string> StartingWith(string call) =>
        [
            .. Names()
                .Where(name =>
                    ComputerPlacementTests.Replay(name).Calls.FirstOrDefault()?.StartsWith(call + " ") == true
                ),
        ];

    static int ThresholdOf(string command)
    {
        var words = command.Split(':')[10];

        return words
            .Split(';')
            .Select(item => item.Split('='))
            .Where(pair => pair[0] == "1b8")
            .Select(pair => int.Parse(pair[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture))
            .FirstOrDefault();
    }

    // The word +0x1b8 after the placement's raise (0x46def0), as the building call (0x46df0a) recorded it; the recorded start value where the placement
    // makes no building call.
    static int RaisedThresholdOf(EmulatorFixture.Scenario scenario)
    {
        var first = scenario.Lines.FirstOrDefault(line => line.ContainsKey("call"));

        return first is not null && first["call"] == "b"
            ? int.Parse(first["w"].Split(',')[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            : ThresholdOf(scenario.Command);
    }

    [TestMethod]
    public void ARefusedBuildingKeepsTheRaiseAndSearchesNoRoad()
    {
        var names = StartingWith("b");

        names.Should().NotBeEmpty("the recordings place buildings");
        foreach (var name in names)
        {
            var (scenario, calls, fields, _, sent) = ComputerPlacementTests.Replay(
                name,
                command => command.Kind != CommandKind.PlaceBuilding
            );

            sent.Should().ContainSingle(because: $"{name}: the placement stops where the building is refused");
            calls.Should().HaveCount(1, because: $"{name}: no follow-up and no road search");
            fields
                .BuildThreshold.Should()
                .Be(
                    (ushort)RaisedThresholdOf(scenario),
                    because: $"{name}: the original keeps the raise of +0x1b8 over a failed call"
                );
        }
    }

    [TestMethod]
    public void ARefusedFlagSearchesNoRoadAndSendsNoGeologist()
    {
        var names = StartingWith("f");

        names.Should().NotBeEmpty("the recordings place flags");
        foreach (var name in names)
        {
            var (_, calls, _, _, sent) = ComputerPlacementTests.Replay(
                name,
                command => command.Kind != CommandKind.PlaceFlag
            );

            sent.Should().ContainSingle(because: $"{name}: nothing follows a flag that is refused");
            calls.Should().HaveCount(1, because: $"{name}: no road search from a node with no flag");
        }
    }

    // A full building table, no land left, or no room for a flag: the game refuses every command of the placement.
    [TestMethod]
    public void AGameThatRefusesEveryCommandKeepsTheRaiseAndSendsAtMostOne()
    {
        foreach (var name in Names())
        {
            var (scenario, calls, fields, _, sent) = ComputerPlacementTests.Replay(name, _ => false);

            sent.Count.Should()
                .BeLessThanOrEqualTo(1, because: $"{name}: the first refused command ends the placement");
            calls
                .Count(call => call.StartsWith("r ") || call.StartsWith("k ") || call.StartsWith("d "))
                .Should()
                .Be(0, because: name);
            // A goal with no engine building type sends nothing and raises nothing (AGoalWithNoEngineTypeSendsNothing).
            var expected = sent.Count == 0 ? ThresholdOf(scenario.Command) : RaisedThresholdOf(scenario);
            fields.BuildThreshold.Should().Be((ushort)expected, because: name);
        }
    }

    [TestMethod]
    public void WithNoSiteInAnyListNothingIsSentAndTheThresholdStays()
    {
        var players = ComputerExecutorTests.Blocks([(1, 0)]);
        var (map, buildings) = RingSearchesTests.World(1, empty: true, ownedBy: 1);
        var tables = MadeProgram.MadeTables().WithCatalog(RingSearchesTests.Catalog());
        List<Command> sent = [];
        var placement = new ComputerPlacement(
            players,
            map,
            buildings,
            tables,
            _ => true,
            _ => 0,
            (command, _) =>
            {
                sent.Add(command);

                return true;
            },
            (_, _, _, _) => 0xffff
        );

        for (var goal = 1; goal <= 25; goal++)
        {
            placement.Place(1, goal);
        }

        sent.Should().BeEmpty();
        players.FieldsOf(1)!.BuildThreshold.Should().Be(0);
    }

    [TestMethod]
    public void AFlagThatWouldTakeTheFreeSiteModeIsNotPlacedWhereTheRoadSearchHasNoSuchMode()
    {
        var (sent, searches, _) = PlaceTheFlag(freeSiteRoads: false);
        var (originalSent, originalSearches, originalFields) = PlaceTheFlag(freeSiteRoads: true);

        // The world scores the flag 0x88b8 (the flag condition's water-mark case), which the original joins by a road search of the free-site mode.
        originalSent.Should().ContainSingle(command => command.Kind == CommandKind.PlaceFlag);
        originalSearches.Should().HaveCount(1);
        (originalFields.SiteBits & SiteBits.FreeSites).Should().NotBe(0, "the flag takes the free-site mode");
        sent.Should().BeEmpty("the flag would stay with no road");
        searches.Should().BeEmpty();
    }

    // The flag goal (25) in a world of the player's own land with water around the node 10,10: the flag condition scores it 0x88b8, and the game's
    // answer to a command is made up. Returns the commands sent and the modes of the road searches.
    static (List<Command> Sent, List<int> Searches, OpponentFields Fields) PlaceTheFlag(
        bool freeSiteRoads,
        Func<Command, bool>? accept = null
    )
    {
        var players = ComputerExecutorTests.Blocks([(1, 0)]);
        var (map, buildings) = RingSearchesTests.World(1, empty: true, ownedBy: 1);
        var tables = MadeProgram.MadeTables().WithCatalog(RingSearchesTests.Catalog());
        for (var index = 0; index < map.Count; index++)
        {
            map.At(index).Owner = Owner.Player(1);
            map.At(index).Height = 1;
            map.At(index).Upper = Terrain.Lowland;
            map.At(index).Lower = Terrain.Lowland;
        }

        for (var y = 8; y <= 12; y++)
        {
            for (var x = 8; x <= 12; x++)
            {
                if (x != 10 || y != 10)
                {
                    map.At(x, y).Upper = new Terrain { Code = 0 };
                    map.At(x, y).Lower = new Terrain { Code = 0 };
                }

                map.At(x, y).WaterTriangle = true;
            }
        }

        List<Command> sent = [];
        List<int> searches = [];
        var placement = new ComputerPlacement(
            players,
            map,
            buildings,
            tables,
            _ => true,
            _ => 0,
            (command, _) =>
            {
                sent.Add(command);

                return accept?.Invoke(command) ?? true;
            },
            (_, _, _, settings) =>
            {
                searches.Add(settings.Mode);

                return 0;
            }
        )
        {
            FreeSiteRoads = freeSiteRoads,
        };
        players.FieldsOf(1)!.Field368 = 1;
        players.GoalsOf(1)!.Record(0, 1, 10, 10);

        placement.Place(1, 25);

        return (sent, searches, players.FieldsOf(1)!);
    }

    [TestMethod]
    public void ARefusedFlagOfTheFlagGoalSearchesNoRoad()
    {
        var (sent, searches, _) = PlaceTheFlag(freeSiteRoads: true, command => command.Kind != CommandKind.PlaceFlag);

        sent.Should().ContainSingle();
        searches.Should().BeEmpty("no road search from a node with no flag");
    }

    [TestMethod]
    public void AGoalWhoseTypeTheSetLacksSendsNothing()
    {
        var names = Names()
            .Where(name =>
                ComputerPlacementTests.GoalOf(
                    EmulatorFixture.Load("computer-placement.txt").Single(s => s.Name == name)
                ) == 3
            )
            .ToList();
        var full = RingSearchesTests.Catalog();
        var catalog = new ContentCatalog(
            [],
            full.Buildings.Where(entry => entry.Name != BuildingType.BoatBuilder.Name),
            []
        );

        names.Should().NotBeEmpty("the recordings place the boat builder's goal");
        foreach (var name in names)
        {
            var (scenario, _, fields, _, sent) = ComputerPlacementTests.Replay(name, catalog: catalog);

            sent.Should().BeEmpty(because: $"{name}: the set has no boat builder");
            fields.BuildThreshold.Should().Be((ushort)ThresholdOf(scenario.Command), because: name);
        }
    }
}
