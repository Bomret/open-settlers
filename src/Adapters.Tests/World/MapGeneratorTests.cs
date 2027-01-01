using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.World;

// The expected digests in map-digests.txt are the output of the emulator harness (tools/GhidraDump/emulate.py,
// command gen:N:S0,S1,S2) running MapGen_Generate at 0x4216e9 of the reference Siedler1.exe (ADR 0008). Each
// line holds the size value, the map seed words, the pass, the generator words after the pass, and the FNV-1a
// digests of the flags, height, terrain, lake, object, and resource layers (docs/rules/map-form.md), and after
// CountResource1 the total of resource type 1. The seeds are 1234,5678,9ABC,
// 6359,A0D2,B4FA (the map seed of the typed screen seed 1234567812345678), and FFFF,0001,8001.
[TestClass]
public sealed class MapGeneratorTests
{
    static readonly string[] Seeds = ["1234,5678,9ABC", "6359,A0D2,B4FA", "FFFF,0001,8001"];

    public static IEnumerable<object[]> Passes => Enum.GetValues<MapPass>().Select(pass => new object[] { pass });

    [TestMethod]
    [DynamicData(nameof(Passes))]
    [TestCategory(Needs.Install)]
    public void EveryPassMatchesTheEmulatorForEverySizeAndSeed(MapPass pass)
    {
        var expected = ExpectedLines().Where(line => line.Pass == pass).ToList();

        var actual = new List<ExpectedLine>();
        foreach (var size in MapSize.Offered)
        {
            foreach (var seed in Seeds)
            {
                actual.Add(Observe(size, ParseSeed(seed)).Single(line => line.Pass == pass));
            }
        }

        actual.Select(line => line.Text).ToList().Should().Equal(expected.Select(line => line.Text).ToList());
    }

    [TestMethod]
    public void TheOfferedSizesAreThoseTheEmulatorFindsFromTheSizeValue()
    {
        // Emulator: the first line of gen:N:1234,5678,9ABC gives the width and the height of the size value N.
        MapSize
            .Offered.Select(size => (size.Value, size.Width, size.Height))
            .ToArray()
            .Should()
            .Equal([
                (1, 32, 32),
                (2, 64, 32),
                (3, 64, 64),
                (4, 128, 64),
                (5, 128, 128),
                (6, 256, 128),
                (7, 256, 256),
                (8, 512, 256),
            ]);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(9)]
    [DataRow(-1)]
    public void ASizeOutsideTheOriginalsSetIsRefusedWithAMessage(int value)
    {
        var accepted = MapSize.TryFromValue(value, out var size, out var problem);

        accepted.Should().BeFalse();
        size.Should().BeNull();
        problem.Should().Be($"the map size {value} is not one of the sizes the original offers: 1 to 8");
    }

    [TestMethod]
    public void ASizeOutsideTheOriginalsSetGeneratesNothing()
    {
        var passes = 0;

        var generated = MapGenerator.TryGenerate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 1,
                W1 = 2,
                W2 = 3,
            },
            9,
            (_, _, _) => passes++,
            out var map,
            out var problem
        );

        generated.Should().BeFalse();
        map.Should().BeNull();
        problem.Should().NotBeNull();
        passes.Should().Be(0);
    }

    [TestMethod]
    public void GeneratingWithNoTablesIsRefusedNamingThem()
    {
        var refusal = FluentActions
            .Invoking(() =>
                MapGenerator.Generate(
                    null!,
                    new MapSeed
                    {
                        W0 = 1,
                        W1 = 2,
                        W2 = 3,
                    },
                    MapSize.Offered[0]
                )
            )
            .Should()
            .ThrowExactly<ArgumentNullException>()
            .Which;
        refusal.ParamName.Should().Be("tables");
    }

    [TestMethod]
    public void TryGeneratingWithNoTablesIsRefusedNamingThem()
    {
        var refusal = FluentActions
            .Invoking(() =>
                MapGenerator.TryGenerate(
                    null!,
                    new MapSeed
                    {
                        W0 = 1,
                        W1 = 2,
                        W2 = 3,
                    },
                    1,
                    null,
                    out _,
                    out _
                )
            )
            .Should()
            .ThrowExactly<ArgumentNullException>()
            .Which;
        refusal.ParamName.Should().Be("tables");
    }

    // The offered size 1 is 32 by 32 tiles (the emulator values of TheOfferedSizesAreThoseTheEmulatorFindsFromTheSizeValue).
    [TestMethod]
    public void ASizeTheOriginalOffersGeneratesTheMapOfThatSizeWithNoProblem()
    {
        var passes = 0;

        var generated = MapGenerator.TryGenerate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 1,
                W1 = 2,
                W2 = 3,
            },
            1,
            (_, _, _) => passes++,
            out var map,
            out var problem
        );

        generated.Should().BeTrue();
        problem.Should().BeNull();
        (((int, int, int))((map!.Size.Value, map.Size.Width, map.Size.Height))).Should().Be((1, 32, 32));
        passes.Should().Be(Enum.GetValues<MapPass>().Length);
    }

    // The map seed 0,0,0 leaves no land mass covering a quarter of the map, where the original's KeepMainLand scans
    // without end. The timeout abandons the test thread, so a regression that loops fails instead of hanging the run.
    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = false)]
    public void AMapSeedWithNoLandMassIsRefusedAtEveryOfferedSize()
    {
        var noLand = new MapSeed
        {
            W0 = 0,
            W1 = 0,
            W2 = 0,
        };

        foreach (var size in MapSize.Offered)
        {
            var refusal = FluentActions
                .Invoking(() => MapGenerator.Generate(MadeProgram.Made(), noLand, size))
                .Should()
                .ThrowExactly<InvalidOperationException>(because: $"size {size.Value}")
                .Which;
            refusal.Message.Should().Be("no land mass covers a quarter of the map", because: $"size {size.Value}");
        }
    }

    [TestMethod]
    [DataRow(-1, 0)]
    [DataRow(-1, -1)]
    [DataRow(0, -1)]
    public void ALargeObjectNextToAnOccupiedTileIsRemovedAndKeepsTheWaterBit(int dx, int dy)
    {
        ObjectAfterOverlap(objectClass: 2, dx, dy).Should().Be(0x80);
    }

    [TestMethod]
    public void AnObjectOfClassOneNextToAnOccupiedTileStays()
    {
        ObjectAfterOverlap(objectClass: 1, -1, 0).Should().Be(0x80 | MadeCode);
    }

    const int MadeCode = 5;

    // Generates with made tables that give MadeCode the class, puts that code with the water bit on one tile before the
    // overlap pass and marks its neighbor at (dx, dy) as occupied, and returns the tile's object byte after the pass.
    static int ObjectAfterOverlap(int objectClass, int dx, int dy)
    {
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[MadeCode] = (byte)objectClass;
        var tables = new RuleTables(classes, MadeProgram.MadeStartStock());
        var tile = -1;

        var map = MapGenerator.Generate(
            tables,
            new MapSeed
            {
                W0 = 1,
                W1 = 2,
                W2 = 3,
            },
            MapSize.Offered[0],
            (pass, map, _) =>
            {
                if (pass != MapPass.PlaceDeposits4)
                {
                    return;
                }

                tile = map.Index(10, 10);
                map.Bytes(MapLayer.Object)[tile] = 0x80 | MadeCode;
                map.Bytes(MapLayer.Flags)[map.Index(10 + dx, 10 + dy)] |= 0x40;
            }
        );

        return Layers.Of(map, MapLayer.Object)[tile];
    }

    [TestMethod]
    public void TheSameSeedAndSizeGiveTheSameMapEveryTime()
    {
        var seed = ParseSeed(Seeds[0]);
        var size = MapSize.Offered[1];

        var first = MapGenerator.Generate(MadeProgram.Made(), seed, size);
        var second = MapGenerator.Generate(MadeProgram.Made(), seed, size);

        foreach (var layer in Enum.GetValues<MapLayer>())
        {
            Layers.Of(second, layer).Should().Equal(Layers.Of(first, layer));
        }
    }

    [TestMethod]
    public void TheObserverSeesThePassesInTheOriginalsOrder()
    {
        var seen = new List<MapPass>();

        MapGenerator.Generate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 1,
                W1 = 2,
                W2 = 3,
            },
            MapSize.Offered[0],
            (pass, _, _) => seen.Add(pass)
        );

        seen.Should().Equal(Enum.GetValues<MapPass>());
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void EachPassDrawsAsManyValuesAsTheRulesState(int sizeValue)
    {
        MapSize.TryFromValue(sizeValue, out var size, out _);
        var tiles = size!.Width * size.Height;
        var draws = new Dictionary<MapPass, int>();
        var previous = default(RandomGenerator);
        var lakes = 0;

        MapGenerator.Generate(
            MadeProgram.Made(),
            ParseSeed(Seeds[0]),
            size,
            (pass, map, generator) =>
            {
                draws[pass] = pass == MapPass.Seed ? 0 : DrawsBetween(previous, generator);
                previous = generator;
                if (pass == MapPass.FillLakes)
                {
                    lakes = map.Layer(MapLayer.Flags).ToArray().Count(flags => (flags & 0x40) != 0);
                }
            }
        );

        draws[MapPass.SeedHeights].Should().Be(tiles / 256);
        draws[MapPass.SubdivideHeights].Should().Be(1 + 3 * (tiles / 256 + tiles / 64 + tiles / 16 + tiles / 4));
        draws[MapPass.FillLakes].Should().Be(lakes);
        (lakes > 0).Should().BeTrue();
        foreach (var pass in new[] { MapPass.ClearMap, MapPass.LimitSlopes, MapPass.LowerToWaterLevel })
        {
            draws[pass].Should().Be(0);
        }

        foreach (var pass in new[] { MapPass.ClassifyTerrain, MapPass.KeepMainLand, MapPass.ScaleHeights })
        {
            draws[pass].Should().Be(0);
        }
    }

    [TestMethod]
    public void TheSpiralTableMatchesTheEmulator()
    {
        // Emulator: tables:x builds the table with the original's builder at 0x41e726; this is the FNV-1a digest
        // of its first 256 entries, a byte each for the column and the row step.
        var hash = 0xcbf29ce484222325UL;
        foreach (var (dx, dy) in MapGenerator.SpiralOffsets)
        {
            foreach (var value in new[] { (byte)dx, (byte)dy })
            {
                hash = (hash ^ value) * 0x100000001b3UL;
            }
        }

        MapGenerator.SpiralOffsets.Count.Should().Be(256);
        hash.Should().Be(0x754DC58840EF0513UL);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheObjectsAndDepositsListTheTilesOfTheirLayersAsTheEmulatedMapHasThem()
    {
        // Seed 6359,A0D2,B4FA at size 3. The engine's layer digests and the type 1 total of this map equal the
        // emulator's (map-digests.txt); the entries are read from that engine map, which is therefore the
        // emulator's, and pinned here as column, row, and object code or deposit type and amount.
        MapSize.TryFromValue(3, out var size, out _);

        var map = MapGenerator.Generate(TestProgram.Tables(), ParseSeed(Seeds[1]), size!);

        map.Objects.Count.Should().Be(552);
        map.Objects.Take(3)
            .ToList()
            .Should()
            .Equal([
                new PlacedObject
                {
                    X = 9,
                    Y = 0,
                    Object = new MapObject { Code = 82 },
                },
                new PlacedObject
                {
                    X = 22,
                    Y = 0,
                    Object = new MapObject { Code = 73 },
                },
                new PlacedObject
                {
                    X = 45,
                    Y = 0,
                    Object = new MapObject { Code = 21 },
                },
            ]);
        map.Deposits.Count.Should().Be(1091);
        map.Deposits.Take(3)
            .ToList()
            .Should()
            .Equal([
                new ResourceDeposit
                {
                    X = 34,
                    Y = 0,
                    Type = 3,
                    Amount = 4,
                },
                new ResourceDeposit
                {
                    X = 35,
                    Y = 0,
                    Type = 3,
                    Amount = 8,
                },
                new ResourceDeposit
                {
                    X = 36,
                    Y = 0,
                    Type = 3,
                    Amount = 8,
                },
            ]);
        map.Deposits.First(deposit => deposit.Type == 1)
            .Should()
            .Be(
                new ResourceDeposit
                {
                    X = 18,
                    Y = 20,
                    Type = 1,
                    Amount = 4,
                }
            );
        map.Resource1Total.Should().Be(956);
    }

    static int DrawsBetween(RandomGenerator from, RandomGenerator to)
    {
        var steps = 0;
        for (var generator = from; generator != to; generator = generator.Step())
        {
            steps++;
            (steps < 20_000).Should().BeTrue(because: "the generator never reached the later state");
        }

        return steps;
    }

    static IEnumerable<ExpectedLine> Observe(MapSize size, MapSeed seed)
    {
        var lines = new List<ExpectedLine>();
        MapGenerator.Generate(
            TestProgram.Tables(),
            seed,
            size,
            (pass, map, generator) =>
                lines.Add(
                    new ExpectedLine
                    {
                        Pass = pass,
                        Text =
                            $"{size.Value} {Format(seed)} {pass} {generator.W0:X4},{generator.W1:X4},{generator.W2:X4}"
                            + (
                                pass == MapPass.Seed
                                    ? ""
                                    : " "
                                        + string.Join(
                                            " ",
                                            Enum.GetValues<MapLayer>().Select(layer => $"{map.Digest(layer):X16}")
                                        )
                            )
                            + (pass == MapPass.CountResource1 ? $" total={map.Resource1Total}" : ""),
                    }
                )
        );

        return lines;
    }

    static IEnumerable<ExpectedLine> ExpectedLines() =>
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "map-digests.txt"))
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .Select(line => new ExpectedLine { Pass = Enum.Parse<MapPass>(line.Split(' ')[2]), Text = line });

    static MapSeed ParseSeed(string words)
    {
        var parts = words.Split(',').Select(part => ushort.Parse(part, NumberStyles.HexNumber)).ToArray();

        return new MapSeed
        {
            W0 = parts[0],
            W1 = parts[1],
            W2 = parts[2],
        };
    }

    static string Format(MapSeed seed) => $"{seed.W0:X4},{seed.W1:X4},{seed.W2:X4}";

    sealed record ExpectedLine
    {
        public required MapPass Pass { get; init; }
        public required string Text { get; init; }
    }
}
