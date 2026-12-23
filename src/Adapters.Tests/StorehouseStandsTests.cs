using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The lines of storehouse-stands.txt are the output of the emulator verb goods (tools/GhidraDump/emulate.py, ADR 0008). A finished storehouse
// stands
// at the flag 15,9 on a game started as the original's game start leaves its tables, run for 400 passes. The scenario site-keeper keeps the
// building's 18 bytes (b=), the storehouse's own item (sh=) from its allocation, and the keeper's 16 bytes (s3=). The scenario
// site-table-full runs the same game with the table's limit at 1 and keeps the table's counts (sl=) alone: the building never changes. The
// scenario stand-stock holds the flag's 70 bytes after the keeper's start, and stand-table-full the flag of a storehouse with no item.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class StorehouseStandsTests
{
    const string Fixture = "storehouse-stands.txt";
    const int KeeperSlot = 3;
    const int BuildingSlot = 1;

    static EmulatorFixture.Scenario Scenario(string name) =>
        EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == name);

    // The building's first 14 bytes with its two fill bytes, which the shared hex of the walk tests leaves out. The last four bytes of the
    // recording's 18 are the building's pointer to its item (the word at +0xe). It is a memory address of the original, which the engine has no
    // byte for.
    static string BuildingHex(Building building, int width)
    {
        var hex = WorkerBytes.Hex(building, width);

        return hex[..16] + building.FillLow.ToString("X2") + building.FillHigh.ToString("X2") + hex[20..28];
    }

    static int Word(string hex, int offset) =>
        Convert.ToInt32(hex.Substring(offset * 2 + 2, 2) + hex.Substring(offset * 2, 2), 16);

    // goods:N:SEED:L:cx,cy:FLAGS:ROADS:fx,fy,T:PASSES[:WARM[:LATEROADS:AT[:PUTS]]][#slots=N]
    static Game Start(string command, out Map map, out int passes)
    {
        var settings = command.Split('#');
        var parts = settings[0].Split(':');
        MapSize.TryFromValue(int.Parse(parts[1], CultureInfo.InvariantCulture), out var size, out _);
        var seed = parts[2].Split(',').Select(word => Convert.ToUInt16(word, 16)).ToArray();
        map = MapGenerator.Generate(
            TestProgram.Tables(),
            new MapSeed
            {
                W0 = seed[0],
                W1 = seed[1],
                W2 = seed[2],
            },
            size!
        );
        var game = GameFactory.Create(
            TestProgram.Tables(),
            map,
            int.Parse(parts[3], CultureInfo.InvariantCulture),
            setup: GameStart.Replay
        );
        var points = (string list) =>
            list.Split(';').Select(point => point.Split(',').Select(int.Parse).ToArray()).ToList();
        var castle = points(parts[4]).Single();
        var hut = parts[7].Split(',').Select(int.Parse).ToArray();
        passes = int.Parse(parts[8], CultureInfo.InvariantCulture);
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = castle[0],
                Y = castle[1],
            }
        );
        foreach (var flag in points(parts[5]))
        {
            game.Enqueue(
                new Command
                {
                    Tick = 0,
                    Player = 0,
                    Kind = CommandKind.PlaceFlag,
                    X = flag[0],
                    Y = flag[1],
                }
            );
        }

        foreach (var road in parts[6].Split(';').Select(text => text.Split(',')))
        {
            game.Enqueue(
                new Command
                {
                    Tick = 0,
                    Player = 0,
                    Kind = CommandKind.BuildRoad,
                    X = int.Parse(road[0]),
                    Y = int.Parse(road[1]),
                    Directions = [.. road[2].Select(c => c - '0')],
                }
            );
        }

        game.ApplyCommands();
        hut[2]
            .Should()
            .Be(TestCatalog.CodeOf(BuildingType.Storehouse), because: "the fixture's building is a storehouse");
        Huts.Place(game, hut[0] - 1, hut[1] - 1, BuildingType.Storehouse)
            .Should()
            .BeTrue(because: "the fixture's building has its site");
        if (settings.Length > 1 && settings[1].StartsWith("slots=", StringComparison.Ordinal))
        {
            game.Storages.Limit = int.Parse(settings[1]["slots=".Length..], CultureInfo.InvariantCulture);
        }

        return game;
    }

    [TestMethod]
    public void AFinishedStorehouseTakesItsItemAsksForItsKeeperAndMakesHimTheStoragesSettlerAsTheOriginalsPassesRunIt()
    {
        var scenario = Scenario("site-keeper");
        var game = Start(scenario.Command, out var map, out var passes);
        var width = map.Size.Width;
        var last = scenario.Lines.Max(line => int.Parse(line["pass"], CultureInfo.InvariantCulture));
        string? listed = null;
        var started = false;

        for (var pass = 0; pass <= Math.Min(last, passes - 1); pass++)
        {
            game.Tick();
            var line = scenario.Lines.SingleOrDefault(candidate =>
                candidate["pass"] == pass.ToString(CultureInfo.InvariantCulture)
            );
            if (line is null)
            {
                continue;
            }

            if (line.TryGetValue("sl", out var counts))
            {
                game.Storages.Count.Should()
                    .Be(int.Parse(counts.Split('/')[0]), because: $"the table's slots in use after pass {pass}");
            }

            if (line.TryGetValue("sh", out var item))
            {
                var stored = game.Storages[BuildingSlot];
                stored
                    .Player.Should()
                    .Be(Convert.ToInt32(item[..2], 16), because: $"the item's owner after pass {pass}");
                (stored.FlagSlot + 1).Should().Be(Word(item, 2), because: "the item's flag, numbered from 1");
                stored.BuildingSlot.Should().Be(Word(item, 4), because: "the item's building");
            }

            if (line.TryGetValue("b", out var bytes))
            {
                listed = bytes;
                BuildingHex(game.Buildings[BuildingSlot], width)
                    .Should()
                    .Be(
                        FlagWords.InEngineNumbers(bytes, 12, game.Flags.Count)[..28],
                        because: $"the building after pass {pass}"
                    );
            }

            // The keeper's turns in state 12 (the timer counting down) are not compared: the lines compare up to his start.
            if (line.TryGetValue("s3", out var keeper) && !started)
            {
                started = keeper[20..22] == "0C";
                WorkerBytes
                    .Hex(game.Settlers[KeeperSlot], width)
                    .Should()
                    .Be(
                        FlagWords.InEngineNumbers(keeper, 24, game.Flags.Count),
                        because: $"the keeper after pass {pass}"
                    );
            }
        }

        listed.Should().NotBeNull();
        game.Buildings[BuildingSlot]
            .Worker.Should()
            .Be(KeeperSlot, because: "the recording's keeper is the settler of the worker link");
        // site-keeper keeps no flag token, so the flag's two bytes stand on the stand-stock capture.
        var mark = FlagEncoder.StorageMark(game.Flags[game.Buildings[BuildingSlot].Flag]);
        var stood = Scenario("stand-stock").Lines.Single()["flag"];
        (mark.At42, mark.At44)
            .Should()
            .Be(
                (Convert.ToByte(stood.Substring(0x42 * 2, 2), 16), Convert.ToByte(stood.Substring(0x44 * 2, 2), 16)),
                because: "the keeper's mark of the flag"
            );
    }

    [TestMethod]
    public void AFinishedStorehouseWithNoFreeItemChangesNothingAsTheOriginalsPassesRunIt()
    {
        var scenario = Scenario("site-table-full");
        var game = Start(scenario.Command, out var map, out var passes);
        var width = map.Size.Width;
        var building = game.Buildings[BuildingSlot];
        var counts = scenario.Lines.Single()["sl"].Split('/');
        string? first = null;

        for (var pass = 0; pass < passes; pass++)
        {
            game.Tick();
            first ??= BuildingHex(building, width);
            game.Storages.Count.Should()
                .Be(int.Parse(counts[0]), because: $"the table's slots in use after pass {pass}");
        }

        game.Storages.Limit.Should().Be(int.Parse(counts[1]));
        scenario.Lines.Should().ContainSingle(because: "the recording lists no change of the building and no keeper");
        BuildingHex(building, width)
            .Should()
            .Be(first, because: "the building keeps its bytes as the recording lists no change");
        building.Worker.Should().Be(0);
        var stood = Scenario("stand-table-full").Lines.Single()["flag"];
        var mark = FlagEncoder.StorageMark(game.Flags[building.Flag]);
        (mark.At42, mark.At44)
            .Should()
            .Be((Convert.ToByte(stood.Substring(0x42 * 2, 2), 16), Convert.ToByte(stood.Substring(0x44 * 2, 2), 16)));
    }
}
