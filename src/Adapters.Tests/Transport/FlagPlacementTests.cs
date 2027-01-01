using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Transport;

// The lines of flag-placements.txt are the output of the emulator verb flagput: (tools/GhidraDump/emulate.py), which
// places the castle on a generated map and then runs the flag button (0x442244, with the placement 0x4422c5 to its
// end) of the reference Siedler1.exe on each listed tile in turn, keeping the map between tiles (ADR 0008). Each line
// holds the map, the castle, the tile, whether the flag was placed, the evaluator's pair, the link word the tile
// holds afterwards, the total of resource 1, and the map bytes the attempt changed (position of the byte: 0 flags,
// 1 height, 2 terrain, 3 object, 4 the lake and resource byte).
[TestClass]
public sealed class FlagPlacementTests
{
    const long CastleTick = 0;

    public static IEnumerable<object[]> Runs =>
        RecordingLines
            .WithoutHashComments("flag-placements.txt")
            .Select(line => string.Join(' ', line.Split(' ').Take(4)))
            .Distinct()
            .Select(run => new object[] { run });

    [TestMethod]
    [DynamicData(nameof(Runs))]
    [TestCategory(Needs.Install)]
    public void TheFlagsAreAllowedAndWrittenAsTheEmulatorsFlagButtonDoes(string run)
    {
        var lines = File.ReadAllLines("flag-placements.txt").Where(line => line.StartsWith(run + ' ')).ToArray();
        var header = Fields(lines[0]);
        MapSize.TryFromValue(int.Parse(header["size"], CultureInfo.InvariantCulture), out var size, out _);
        var map = MapGenerator.Generate(TestProgram.Tables(), ParseSeed(header["seed"]), size!);
        var castle = header["castle"].Split(',').Select(int.Parse).ToArray();
        var game = GameFactory.Create(
            TestProgram.Tables(),
            map,
            int.Parse(header["level"], CultureInfo.InvariantCulture),
            setup: GameStart.Replay
        );
        game.Enqueue(
            new Command
            {
                Tick = CastleTick,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = castle[0],
                Y = castle[1],
            }
        );
        game.ApplyCommands();

        foreach (var line in lines)
        {
            var fields = Fields(line);
            var tile = fields["tile"].Split(',').Select(int.Parse).ToArray();
            var before = Snapshot(map);
            var flags = game.Flags.Count;

            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.PlaceFlag,
                    X = tile[0],
                    Y = tile[1],
                }
            );
            game.ApplyCommands();

            var placed = game.Flags.Count > flags;
            var actual =
                $"outcome={(placed ? "PLACED" : "REFUSED")} link={Layers.Of(map, MapLayer.Resource)[map.Size.Width * tile[1] + tile[0]]} "
                + $"resource1={map.Resource1Total} changes={Changes(before, Snapshot(map), map.Size.Width)}";
            var expected =
                $"outcome={fields["outcome"]} link={fields["link"]} resource1={fields["resource1"]} changes={line[(line.IndexOf(" changes=", StringComparison.Ordinal) + " changes=".Length)..]}";

            actual.Should().Be(expected, because: $"{run} tile {fields["tile"]}");
        }
    }

    [TestMethod]
    public void TheCastlesFlagIsTheFirstFlagAndAPlacedFlagTakesTheNextSlot()
    {
        var game = GameWithCastle();
        var (x, y) = FirstFlagSite(game);

        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = x,
                Y = y,
            }
        );
        game.Tick();

        (((int, int))((game.Flags[0].X, game.Flags[0].Y))).Should().Be((16, 6));
        (((int, int))((game.Flags[1].X, game.Flags[1].Y))).Should().Be((x, y));
        game.Map.At(x, y).Link.Should().Be(1);
        game.Map.At(x, y).Object.Kind.Should().Be(MapObjectKind.Flag);
    }

    [TestMethod]
    public void ARefusedFlagChangesNoState()
    {
        var game = GameWithCastle();
        var same = GameWithCastle();

        // The castle's own node holds a building: no flag goes there.
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 15,
                Y = 5,
            }
        );
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 16,
                Y = 6,
            }
        );
        game.Tick();
        same.Tick();

        game.Flags.Count.Should().Be(1);
        game.Digest().Should().Be(same.Digest());
    }

    [TestMethod]
    public void AFlagIsRefusedBeforeTheCastleStandsAndOutsideTheMapAndForAnotherPlayer()
    {
        var game = GameFactory.Create(
            MadeProgram.Made(),
            MapGenerator.Generate(MadeProgram.Made(), ParseSeed("1234,5678,9ABC"), MapSize.Offered[0])
        );
        var fresh = GameFactory.Create(
            MadeProgram.Made(),
            MapGenerator.Generate(MadeProgram.Made(), ParseSeed("1234,5678,9ABC"), MapSize.Offered[0])
        );
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 15,
                Y = 5,
            }
        );
        game.Tick();
        fresh.Tick();
        game.Digest().Should().Be(fresh.Digest());

        game = GameWithCastle();
        fresh = GameWithCastle();
        var (x, y) = FirstFlagSite(game);
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = -1,
                Y = y,
            }
        );
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = x,
                Y = 32,
            }
        );
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 1,
                Kind = CommandKind.PlaceFlag,
                X = x,
                Y = y,
            }
        );
        game.Tick();
        fresh.Tick();

        game.Digest().Should().Be(fresh.Digest());
    }

    [TestMethod]
    public void TheFlagTableAndItsSlotsAreInTheDigest()
    {
        var one = GameWithCastle();
        var two = GameWithCastle();
        var (x, y) = FirstFlagSite(two);
        two.Enqueue(
            new Command
            {
                Tick = two.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = x,
                Y = y,
            }
        );
        two.Tick();
        one.Tick();

        two.Digest().Should().NotBe(one.Digest());
    }

    [TestMethod]
    public void AFlagAtTheEdgeOfTheMapIsWrittenOnTheNodeAcrossTheWrap()
    {
        var game = GameWithCastle(17, 0, "6359,A0D2,B4FA");
        var width = game.Map.Size.Width;
        var (x, y) = Enumerable
            .Range(0, width)
            .Select(column => (X: column, Y: game.Map.Size.Height - 1))
            .First(node => Allows(game, node.X, node.Y));

        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = x,
                Y = y,
            }
        );
        game.Tick();

        game.Flags.Count.Should().Be(2);
        (((int, int))((game.Flags[1].X, game.Flags[1].Y))).Should().Be((x, y));
        game.Map.At(x, y).Object.Kind.Should().Be(MapObjectKind.Flag);
    }

    // The flag limit of the original (docs/rules/flags.md, "The limit"). The other flags stand for those of a long game, off the map.
    [TestMethod]
    public void TheLastSlotTakesAFlagAndAFlagPastTheLimitChangesNothing()
    {
        var game = GameWithCastle();
        var same = GameWithCastle();
        var (lastX, lastY) = FirstFlagSite(game);
        foreach (var each in new[] { game, same })
        {
            while (each.Flags.Count < 16389)
            {
                each.Flags.Add(each.Map.Size.Width + each.Flags.Count, 0);
            }

            Place(each, lastX, lastY);
        }

        game.Flags.SlotAt(lastX, lastY).Should().Be(16389);
        game.Map.At(lastX, lastY).Link.Should().Be(16389);
        Layers
            .Of(game.Map, MapLayer.Resource)[game.Map.Size.Width * lastY + lastX]
            .Should()
            .Be(0x05, because: "the layer keeps the low byte of the slot 0x4005");

        var (x, y) = FirstFlagSite(game);
        Place(game, x, y);

        game.Flags.Count.Should().Be(16390);
        game.Digest().Should().Be(same.Digest(), because: "the refused flag changes no state");

        static void Place(Game game, int x, int y)
        {
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.PlaceFlag,
                    X = x,
                    Y = y,
                }
            );
            game.ApplyCommands();
        }
    }

    static Game GameWithCastle(int x = 15, int y = 5, string seed = "1234,5678,9ABC")
    {
        var game = GameFactory.Create(
            MadeProgram.Made(),
            MapGenerator.Generate(MadeProgram.Made(), ParseSeed(seed), MapSize.Offered[0])
        );
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = x,
                Y = y,
            }
        );
        game.Tick();

        return game;
    }

    static bool Allows(Game game, int x, int y) =>
        BuildSite.Evaluate(MadeProgram.Made(), game.Map, x, y, 0, hasCastle: true).AllowsFlag;

    // The first node, in row-major order, where the flag button puts a flag.
    static (int X, int Y) FirstFlagSite(Game game) =>
        Enumerable
            .Range(0, game.Map.Size.Width * game.Map.Size.Height)
            .Select(node => (X: node % game.Map.Size.Width, Y: node / game.Map.Size.Width))
            .First(node => Allows(game, node.X, node.Y));

    static Dictionary<string, string> Fields(string line) =>
        line.Split(' ')
            .Select(word => word.Split('=', 2))
            .Where(pair => pair.Length == 2)
            .ToDictionary(pair => pair[0], pair => pair[1]);

    static byte[][] Snapshot(Map map) =>
        [
            .. new[] { MapLayer.Flags, MapLayer.Height, MapLayer.Terrain, MapLayer.Object, MapLayer.Resource }.Select(
                layer => Layers.Of(map, layer)
            ),
        ];

    // The changed bytes as the harness lists them: each changed tile in row-major order with "position=old>new".
    static string Changes(byte[][] before, byte[][] after, int width) =>
        string.Join(
            ' ',
            Enumerable
                .Range(0, before[0].Length)
                .Select(node =>
                    (
                        Node: node,
                        Diff: string.Join(
                            '/',
                            Enumerable
                                .Range(0, before.Length)
                                .Where(i => before[i][node] != after[i][node])
                                .Select(i => $"{i}={before[i][node]:X2}>{after[i][node]:X2}")
                        )
                    )
                )
                .Where(entry => entry.Diff.Length > 0)
                .Select(entry => $"{entry.Node % width},{entry.Node / width}:{entry.Diff}")
        );

    static MapSeed ParseSeed(string text)
    {
        var words = text.Split(',').Select(word => ushort.Parse(word, NumberStyles.HexNumber)).ToArray();

        return new MapSeed
        {
            W0 = words[0],
            W1 = words[1],
            W2 = words[2],
        };
    }
}
