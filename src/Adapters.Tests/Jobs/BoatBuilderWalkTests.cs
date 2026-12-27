using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Tests.Storage;

namespace OpenSettlers.Tests.Jobs;

// The boat builder's work against the emulator (boat-builder-walks.txt, the verb goods of tools/GhidraDump/emulate.py): a finished boat
// builder, planks laid by hand, and the carriers that bring them in and take the boats away. The engine runs the same commands and must hold the
// same values at each listed pass (docs/rules/boat-builder.md). The recording's preamble states the fields.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class BoatBuilderWalkTests
{
    const string Fixture = "boat-builder-walks.txt";

    sealed record Scenario
    {
        public required string Command { get; init; }

        public required Dictionary<int, Dictionary<string, string>> Lines { get; init; }
    }

    sealed record Run
    {
        public required Game Game { get; init; }

        public required int Width { get; init; }

        public required int HutFlag { get; init; }

        public StorageItem? Store { get; init; }

        public int StoreFlag { get; init; }
    }

    static Scenario Load(string name)
    {
        var lines = RecordingLines
            .WithoutSlashComments(Fixture)
            .SkipWhile(line => !line.StartsWith($"# {name} ", StringComparison.Ordinal))
            .ToList();
        lines.Should().NotBeEmpty(because: name);

        return new Scenario
        {
            Command = lines[0].Split(' ', 3)[2],
            Lines = lines
                .Skip(1)
                .TakeWhile(line => !line.StartsWith("# ", StringComparison.Ordinal))
                .Select(line => line.Split(' ').Select(field => field.Split('=')).ToDictionary(p => p[0], p => p[1]))
                .ToDictionary(line => int.Parse(line["pass"], CultureInfo.InvariantCulture)),
        };
    }

    static int[] Numbers(string text) =>
        [.. text.Split(',').Select(number => int.Parse(number, CultureInfo.InvariantCulture))];

    // goods:N:SEED:L:cx,cy:FLAGS:ROADS:fx,fy,T:PASSES:WARM:LATEROADS:AT[:PUTS[:SETS]][#stores=...]
    // construct:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS[#stores=...], the goods verb's world with the goods hand-out and one click.
    static string[] Parts(string command) => command.Split('#')[0].Split(':');

    static Run Start(string command)
    {
        var parts = Parts(command);
        MapSize.TryFromValue(int.Parse(parts[1], CultureInfo.InvariantCulture), out var size, out _);
        var seed = parts[2].Split(',').Select(word => Convert.ToUInt16(word, 16)).ToArray();
        var map = MapGenerator.Generate(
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
            handsOutGoods: parts[0] == "construct",
            setup: parts[0] == "construct" ? GameStart.Replay with { WithoutSettlerDummy = true } : GameStart.Replay
        );
        var castle = Numbers(parts[4]);
        var flags = parts[5].Split(';').Select(Numbers).ToList();
        var hut = Numbers(parts[7]);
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
        // One command at a time, so the flags and the roads take their slots in the order the command names them.
        game.ApplyCommands();
        foreach (var flag in flags)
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
            game.ApplyCommands();
        }

        var store = command.Split('#').SingleOrDefault(part => part.StartsWith("stores=", StringComparison.Ordinal))
            is { } setting
            ? Storehouses.Stand(game, setting)
            : null;
        BuildRoads(game, parts[6]);
        var type = TestCatalog.BuildingOf(hut[2]);
        type.Should().Be(BuildingType.BoatBuilder);
        Huts.Place(game, hut[0] - 1, hut[1] - 1, type).Should().BeTrue();

        return new Run
        {
            Game = game,
            Width = map.Size.Width,
            HutFlag = flags.FindIndex(flag => flag[0] == hut[0] && flag[1] == hut[1]) + 1,
            Store = store,
            StoreFlag = store is null ? 0 : game.Flags.SlotAt(flags[^1][0], flags[^1][1]),
        };
    }

    static void BuildRoads(Game game, string roads)
    {
        foreach (var road in roads.Split(';').Select(text => text.Split(',')))
        {
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.BuildRoad,
                    X = int.Parse(road[0], CultureInfo.InvariantCulture),
                    Y = int.Parse(road[1], CultureInfo.InvariantCulture),
                    Directions = [.. road[2].Select(c => c - '0')],
                }
            );
            game.ApplyCommands();
        }
    }

    // What the command does before the pass: the late roads, the goods laid by hand, the player words, and the storage presses.
    static void Act(Run run, string command, int pass)
    {
        var (game, parts) = (run.Game, Parts(command));
        if (parts[0] == "construct")
        {
            // The one click u@x,y,A presses the storage panel's button before the pass AT.
            StorageSwitchRecordingTests.PressRecorded(game, $"#switch={parts[8]}@{parts[10][2..]}", pass);

            return;
        }

        if (parts[10].Length > 0 && pass == int.Parse(parts[11], CultureInfo.InvariantCulture))
        {
            BuildRoads(game, parts[10]);
        }

        // A put of three numbers lays on the boat builder's flag, a fourth names a slot of the original, one higher than the engine's.
        foreach (var put in Entries(parts, 12).Select(Numbers).Where(put => put[0] == pass))
        {
            game.LayGood(put.Length > 3 ? put[3] - 1 : run.HutFlag, put[1], TestCatalog.GoodOf(put[2]));
        }

        foreach (var set in Entries(parts, 13).Select(text => Numbers(text[3..])).Where(set => set[0] == pass))
        {
            game.SettingsOf(0).TrySetWord(DistributionSetting.AtOffset(set[1])!.Value, set[2]).Should().BeTrue();
        }
    }

    static IEnumerable<string> Entries(string[] parts, int index) =>
        parts.Length > index && parts[index].Length > 0 ? parts[index].Split(';') : [];

    static string Requests(Flag flag) =>
        string.Concat(
            new[] { RequestWord.First, RequestWord.Second }.Select(word =>
            {
                var request = flag.RequestOf(word);

                return (request.Asks is { } asked ? 1 << asked.Class : 0).ToString("X2", CultureInfo.InvariantCulture)
                    + request.Rank.ToString("X2", CultureInfo.InvariantCulture);
            })
        );

    // The building's 18 bytes with its fill word, which holds the progress of the boat, and without the flag pointer.
    static string HutHex(Building building, int width)
    {
        var hex = WorkerBytes.Hex(building, width);
        var fill = BuildingEncoder.Fill(building);

        return $"{hex[..16]}{fill & 0xff:X2}{fill >> 8:X2}{hex[20..]}";
    }

    // Bit 7 of the byte 4 of a flag's item (its other bits are the flag's roads and building) and its eight goods bytes.
    static string Goods(Game game, int slot) =>
        (game.Flags[slot].NeedsGoodsTurn ? "1/" : "0/")
        + string.Concat(
            game.Flags[slot].Places.Select(p => FlagEncoder.GoodWord(p, game.Tables.Catalog).ToString("X2"))
        );

    static string TurnBitAlone(string goods) => (Convert.ToInt32(goods[..2], 16) >> 7) + goods[2..];

    static void Check(Run run, string name, int pass, Dictionary<string, string> line)
    {
        var (game, when) = (run.Game, $"{name}: after pass {pass}");
        var hut = game.Buildings.Single(building => building.Type == BuildingType.BoatBuilder);
        foreach (var (key, value) in line)
        {
            var actual = key switch
            {
                "w" => WorkerBytes.Hex(game.Settlers.Single(settler => settler.Job is BoatBuilder), run.Width),
                "b" => HutHex(hut, run.Width),
                "g" => Goods(game, run.HutFlag),
                "sg" => Goods(game, run.StoreFlag),
                "out" => Storehouses.OutstandingBytes(run.Store!),
                "req" => Requests(game.Flags[run.HutFlag]),
                "boat" => game.CastleStock.Count(TestCatalog.GoodOf(9)).ToString(CultureInfo.InvariantCulture),
                "store" => run.Store!.Count(TestCatalog.GoodOf(9)).ToString(CultureInfo.InvariantCulture),
                "rng" => $"{game.RandomState.W0:X4},{game.RandomState.W1:X4},{game.RandomState.W2:X4}",
                _ => value,
            };
            var expected = key switch
            {
                "w" => FlagWords.InEngineNumbers(value, 24, game.Flags.Count),
                "b" => FlagWords.InEngineNumbers(value, 12, game.Flags.Count),
                "g" or "sg" => TurnBitAlone(value),
                _ => value,
            };

            actual.Should().Be(expected, because: $"{when}, {key}");
        }
    }

    // The digest holds the boat's progress (the building's byte 9), and two games of one command give one digest.
    [TestMethod]
    public void TwoRunsOfTheBoatBuildersWorkGiveOneDigestAndTheBoatsProgressIsPartOfIt()
    {
        var command = Load("two-planks").Command;
        var (first, second) = (Start(command), Start(command));
        var house = first.Game.Buildings.Single(b => b.Type == BuildingType.BoatBuilder);
        for (var pass = 0; house.BoatProgress < 3 && pass < 3000; pass++)
        {
            Act(first, command, pass);
            Act(second, command, pass);
            first.Game.Tick();
            second.Game.Tick();
        }

        house.BoatProgress.Should().Be(3);
        first.Game.Digest().Should().Be(second.Game.Digest());
        house.BoatProgress = 4;
        first.Game.Digest().Should().NotBe(second.Game.Digest());
    }

    [TestMethod]
    [DataRow("two-planks")]
    [DataRow("rank-falls")]
    [DataRow("rank-nothing")]
    [DataRow("flag-full")]
    [DataRow("flag-settler")]
    [DataRow("storage-nearest")]
    [DataRow("storage-emptied")]
    public void TheBoatBuilderWorksAsTheOriginalsPassesRunHim(string name)
    {
        var scenario = Load(name);
        var run = Start(scenario.Command);

        for (var pass = 0; pass <= scenario.Lines.Keys.Max(); pass++)
        {
            Act(run, scenario.Command, pass);
            run.Game.Tick();
            if (scenario.Lines.TryGetValue(pass, out var line))
            {
                Check(run, name, pass, line);
            }
        }
    }
}
