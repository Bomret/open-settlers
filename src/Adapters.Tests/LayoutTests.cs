using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static OpenSettlers.Testing.LayoutText;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class LayoutTests
{
    static Map Built(string text)
    {
        var read = Layout.Read(text, "test.jsonc");
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));

        return read.Layout!.BuildMap();
    }

    static int At(int x, int y) => y * 32 + x;

    [TestMethod]
    public void ADrawnMapOfGrassAHillALakeAndTreesLoadsIntoTheLayers()
    {
        var map = Built(
            Text(
                height: Grid('1', (4, Row('1', 5, '9')), (10, Row('1', 3, '0'))),
                terrain: Grid('g', (10, Row('g', 3, 'w'))),
                lower: Grid('g', (10, Row('g', 3, 'x'))),
                objects: """[{"x": 7, "y": 2, "code": 8}, {"x": 8, "y": 2, "code": 9}]"""
            )
        );

        map.Size.Width.Should().Be(32);
        map.At(5, 4).Height.Should().Be(9);
        map.At(3, 10).Height.Should().Be(0);
        (((Terrain, Terrain))((map.At(0, 0).Upper, map.At(0, 0).Lower)))
            .Should()
            .Be((new Terrain { Code = 5 }, new Terrain { Code = 5 }));
        (((Terrain, Terrain))((map.At(3, 10).Upper, map.At(3, 10).Lower)))
            .Should()
            .Be((new Terrain { Code = 0 }, new Terrain { Code = 1 }));
        map.Objects.Select(o => (o.X, o.Y, (int)o.Code)).ToArray().Should().Equal([(7, 2, 8), (8, 2, 9)]);
    }

    [TestMethod]
    public void ALowerTerrainDefaultsToTheUpperTerrain()
    {
        var map = Built(Text(terrain: Grid('g', (0, Row('g', 0, 'm')))));

        (((Terrain, Terrain))((map.At(0, 0).Upper, map.At(0, 0).Lower)))
            .Should()
            .Be((new Terrain { Code = 11 }, new Terrain { Code = 11 }));
    }

    [TestMethod]
    [DataRow(4, 128, 64)]
    [DataRow(8, 512, 256)]
    public void ALargeMapIsDrawnByItsSizeValue(int size, int width, int height)
    {
        static string Rows(string row, int count) =>
            "[" + string.Join(", ", Enumerable.Repeat($"\"{row}\"", count)) + "]";

        var map = Built(
            Text(
                size: $"{size}",
                height: Rows(new string('1', width), height),
                terrain: Rows(new string('g', width - 1) + 'm', height)
            )
        );

        ((map.Size.Width, map.Size.Height)).Should().Be((width, height));
        map.At(width - 1, height - 1).Upper.Should().Be(new Terrain { Code = 11 });
    }

    [TestMethod]
    public void ASizeThatIsNoNumberIsRefusedNamingTheSizes1To8()
    {
        Layout
            .Read(Text(size: "\"big\""), "t.jsonc")
            .Problems.Should()
            .Equal(["t.jsonc: size: must be a whole number from 1 to 8"]);
    }

    // The letters of docs/rules/map-form.md, in the order of the terrain codes 0 to 15.
    const string Letters = "wxyzbghijkpmnoqs";

    // A generated 32 by 32 map of the first seed word at or after first that holds water.
    static Map Generated(int first) =>
        Enumerable
            .Range(first, 200)
            .Select(word =>
                MapGenerator.Generate(
                    MadeProgram.Made(),
                    new MapSeed
                    {
                        W0 = (ushort)word,
                        W1 = 0xA0D2,
                        W2 = 0xB4FA,
                    },
                    MapSize.Offered[0]
                )
            )
            .First(map => Enumerable.Range(0, map.Count).Any(tile => map.At(tile).Upper.IsWater));

    // The generated map's heights and terrain, drawn again as a layout and built.
    static Map Redrawn(Map generated, bool withLakes = false)
    {
        string RowOf(int y, System.Func<int, char> letter) =>
            string.Concat(Enumerable.Range(0, 32).Select(x => letter(y * 32 + x)));
        string DrawnGrid(System.Func<int, char> letter) =>
            "[" + string.Join(", ", Enumerable.Range(0, 32).Select(y => $"\"{RowOf(y, letter)}\"")) + "]";

        return Built(
            Text(
                height: DrawnGrid(tile => "0123456789abcdefghijklmnopqrstuv"[generated.At(tile).Height]),
                terrain: DrawnGrid(tile => Letters[generated.At(tile).Upper.Code]),
                lower: DrawnGrid(tile => Letters[generated.At(tile).Lower.Code]),
                lakes: withLakes ? DrawnGrid(tile => generated.At(tile).LakeMark ? 'L' : '.') : null
            )
        );
    }

    [TestMethod]
    public void ADrawnTileCarriesTheLakeFlagTheGeneratorGivesATileOfTheSameHeightAndTerrain()
    {
        // Flags bit 6 also marks a large object (MapGen_ResolveObjectOverlap), which a layout does not derive, so
        // the comparison covers the tiles that hold no object. The drawn rule is a superset of the generator's: a
        // generated map also holds unmarked tiles at height 0 whose six neighbors are at height 0 (the state the
        // generator marks from is not drawn), so the test pins every generated lake tile and leaves those tiles out
        // (docs/rules/map-form.md).
        var lakes = 0;
        var missed = new System.Collections.Generic.List<string>();
        foreach (var first in Enumerable.Range(1, 150))
        {
            var generated = Generated(first);
            var map = Redrawn(generated);
            for (var tile = 0; tile < 1024; tile++)
            {
                if (generated.At(tile).Object.Exists)
                {
                    continue;
                }

                if (generated.At(tile).LakeMark)
                {
                    lakes++;
                    if (!map.At(tile).LakeMark)
                    {
                        missed.Add($"{first}:{tile % 32},{tile / 32}");
                    }
                }
            }
        }

        (lakes > 0).Should().BeTrue(because: "the generated maps hold lakes");
        missed
            .Count.Should()
            .Be(0, because: "generated lake tiles the drawn map does not mark: " + string.Join(" ", missed));
    }

    [TestMethod]
    public void ALakeGridSetsFlagsBit6OnEveryTileExactlyAsTheGeneratorDoes()
    {
        var marked = 0;
        var wrong = new System.Collections.Generic.List<string>();
        foreach (var first in Enumerable.Range(1, 150))
        {
            var generated = Generated(first);
            var map = Redrawn(generated, withLakes: true);
            for (var tile = 0; tile < 1024; tile++)
            {
                var want = generated.At(tile).LakeMark;
                marked += want ? 1 : 0;
                if (map.At(tile).LakeMark != want)
                {
                    wrong.Add($"{first}:{tile % 32},{tile / 32}");
                }
            }
        }

        (marked > 0).Should().BeTrue(because: "the generated maps hold marked tiles");
        wrong.Count.Should().Be(0, because: "tiles whose Flags bit 6 differs: " + string.Join(" ", wrong));
    }

    [TestMethod]
    public void ALakeGridReplacesTheDerivedRuleAndAnAbsentGridKeepsIt()
    {
        var flat = Grid('0');
        var lakes = Grid('.', (12, Row('.', 3, 'L')));
        var water = Grid('w');

        var drawn = Built(Text(height: flat, terrain: water, lakes: lakes));
        var derived = Built(Text(height: flat, terrain: water));

        drawn.At(3, 12).LakeMark.Should().BeTrue();
        drawn.At(12, 12).LakeMark.Should().BeFalse();
        derived.At(12, 12).LakeMark.Should().BeTrue();
    }

    [TestMethod]
    public void ALakeGridOfTheWrongShapeOrWithAnotherCharacterIsAProblemNamingTheFileAndTheEntry()
    {
        var read = Layout.Read(Text(lakes: Grid('.', (3, "..."), (4, Row('.', 5, 'x')))), "test.jsonc");

        read.Layout.Should().BeNull();
        read.Problems.ToArray()
            .Should()
            .Equal([
                "test.jsonc: lakes[3]: has 3 characters, the map is 32 wide",
                "test.jsonc: lakes[4]: column 5: 'x' is not a lake character, . or L",
            ]);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(13)]
    [DataRow(31)]
    public void ALakeGridRowWithANulCharacterIsAProblemNamingTheRowAndColumn(int column)
    {
        // The JSON escape \u0000 reads as one NUL character in the row.
        var row = new string('.', column) + "\\u0000" + new string('.', 31 - column);

        var read = Layout.Read(Text(lakes: Grid('.', (4, row))), "test.jsonc");

        read.Layout.Should().BeNull();
        read.Problems.ToArray()
            .Should()
            .Equal([$"test.jsonc: lakes[4]: column {column}: '\0' is not a lake character, . or L"]);
    }

    [TestMethod]
    public void ADrawnTileCarriesTheWaterMarkTheGeneratorGivesATileOfTheSameTerrain()
    {
        // The generated map's heights and terrain, drawn again: the object layer's bit 7 (MapGen_MarkWaterAdjacent)
        // is the one byte the layout derives from the terrain that the generated map also holds.
        var generated = Generated(1);
        var map = Redrawn(generated);

        var water = Enumerable.Range(0, 1024).Count(tile => generated.At(tile).WaterTriangle);
        (water > 0 && water < 1024).Should().BeTrue(because: "the generated map holds water and land");
        Enumerable
            .Range(0, 1024)
            .Select(tile => map.At(tile).WaterTriangle)
            .ToArray()
            .Should()
            .Equal([.. Enumerable.Range(0, 1024).Select(tile => generated.At(tile).WaterTriangle)]);
    }

    [TestMethod]
    public void AWaterTileKeepsTheWaterMarkBesideItsObjectCode()
    {
        var map = Built(Text(terrain: Grid('g', (2, Row('g', 2, 'z'))), objects: """[{"x": 2, "y": 2, "code": 8}]"""));

        ((int)map.At(2, 2).Object.Code).Should().Be(8);
        map.At(2, 2).WaterTriangle.Should().BeTrue();
    }

    [TestMethod]
    public void TheMiddleOfADrawnLakeCarriesTheLakeFlagAndItsShoreDoesNot()
    {
        var water = Enumerable
            .Range(0, 32)
            .Select(y =>
                y is >= 10 and <= 14 ? new string('g', 10) + "wwwww" + new string('g', 17) : new string('g', 32)
            );
        var lakeHeights = Enumerable
            .Range(0, 32)
            .Select(y =>
                y is >= 10 and <= 14 ? new string('1', 10) + "00000" + new string('1', 17) : new string('1', 32)
            );
        string Json(System.Collections.Generic.IEnumerable<string> rows) =>
            "[" + string.Join(", ", rows.Select(r => $"\"{r}\"")) + "]";

        var map = Built(Text(height: Json(lakeHeights), terrain: Json(water)));

        map.At(12, 12).LakeMark.Should().BeTrue();
        map.At(10, 12).LakeMark.Should().BeFalse();
        map.At(12, 10).LakeMark.Should().BeFalse();
    }

    static Game Played(string text, int ticks)
    {
        var game = GameFactory.Create(MadeProgram.Made(), Built(text));
        for (var i = 0; i < ticks; i++)
        {
            game.Tick();
        }

        return game;
    }

    [TestMethod]
    public void TwoLoadsOfOneLayoutGiveTheSameDigestAfterTheSameTicks()
    {
        var text = Text(objects: """[{"x": 7, "y": 2, "code": 8}]""");

        Played(text, 25).Digest().Should().Be(Played(text, 25).Digest());
    }

    [TestMethod]
    public void AnotherSeedGivesAnotherGameStateAndRandomSequence()
    {
        var first = Played(Text(), 5);
        var second = Played(Text(seed: "\"8765432187654321\""), 5);

        second.Digest().Should().NotBe(first.Digest());
        second.RandomState.Should().NotBe(first.RandomState);
    }

    [TestMethod]
    public void TheGamesRandomGeneratorStartsWhereTheMapGeneratorLeavesItForTheSeed()
    {
        OpenSettlers.Adapters.Simulation.Seed.TryParse(LayoutText.Seed, out var seed, out _);
        var words = seed.ToMapSeed();

        var game = GameFactory.Create(MadeProgram.Made(), Built(Text()));

        game.RandomState.Should()
            .Be(
                new RandomGenerator
                {
                    W0 = words.W0,
                    W1 = words.W1,
                    W2 = words.W2,
                }
                    .Step()
                    .Step()
            );
    }

    [TestMethod]
    public void AMissingFileIsAProblemNamingTheFile()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "layout-tests-no-such-dir", "none.jsonc");

        var read = Layout.ReadFile(path);

        read.Layout.Should().BeNull();
        read.Problems.Should().HaveCount(1);
        read.Problems[0].Should().StartWith(path + ": ");
    }

    [TestMethod]
    public void AnEmptyPathIsOneProblem()
    {
        var read = Layout.ReadFile("");

        read.Layout.Should().BeNull();
        read.Problems.ToArray().Should().Equal(["'': file: the path is empty"]);
    }

    [TestMethod]
    public void APathWithANulIsOneProblemNamingIt()
    {
        // The file system refuses a path with a NUL character (an ArgumentException), not an IOException.
        var read = Layout.ReadFile("a\0b");

        read.Layout.Should().BeNull();
        read.Problems.Should().HaveCount(1);
        read.Problems[0].Should().StartWith("a\0b: file: cannot be read: ");
    }

    [TestMethod]
    public void ADirectoryPathIsOneProblemNamingIt()
    {
        // A directory cannot be read as a file whoever runs the test, root included.
        var folder = System.IO.Directory.CreateTempSubdirectory("layout-tests").FullName;
        try
        {
            var read = Layout.ReadFile(folder);

            read.Layout.Should().BeNull();
            read.Problems.Should().HaveCount(1);
            read.Problems[0].Should().StartWith(folder + ": ");
        }
        finally
        {
            System.IO.Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public void AFileOnDiskLoadsAndItsProblemsNameItsPath()
    {
        var folder = System.IO.Directory.CreateTempSubdirectory("layout-tests").FullName;
        try
        {
            var good = System.IO.Path.Combine(folder, "good.jsonc");
            var bad = System.IO.Path.Combine(folder, "bad.jsonc");
            System.IO.File.WriteAllText(good, Text());
            System.IO.File.WriteAllText(bad, Text(size: "9"));

            Layout.ReadFile(good).Layout.Should().NotBeNull();
            Layout.ReadFile(bad).Problems[0].Should().StartWith(bad + ": size: ");
        }
        finally
        {
            System.IO.Directory.Delete(folder, true);
        }
    }

    static string Rows31 =>
        "[" + string.Join(", ", Enumerable.Range(0, 31).Select(_ => $"\"{new string('1', 32)}\"")) + "]";

    [TestMethod]
    public void AGoodLayoutWithCommentsAndTrailingCommasLoadsWithNoProblem()
    {
        // Text starts with a comment and ends its last entry with a comma.
        var read = Layout.Read(Text(), "x.jsonc");

        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
    }

    [TestMethod]
    [DataRow("{ \"size\": 1, ", "syntax")]
    [DataRow(
        "{ \"size\": 1, \"seed\": \"1234567812345678\", \"height\": [], \"terrain\": [], \"objects\": [], \"bogus\": 1 }",
        "bogus"
    )]
    [DataRow("{ \"size\": 1, \"seed\": \"1234567812345678\", \"height\": [], \"objects\": [] }", "terrain")]
    [DataRow("{ \"seed\": \"1234567812345678\", \"height\": [], \"terrain\": [], \"objects\": [] }", "size")]
    [DataRow("[1]", "layout")]
    public void ABrokenFileNamesTheFileAndTheEntryAndLoadsNothing(string text, string entry)
    {
        var read = Layout.Read(text, "layouts/broken.jsonc");

        read.Layout.Should().BeNull();
        read.Problems.Any(p => p.StartsWith("layouts/broken.jsonc: ") && p.Contains(entry))
            .Should()
            .BeTrue(because: string.Join("; ", read.Problems));
    }

    [TestMethod]
    public void AMissingOptionalEntryIsNoProblem()
    {
        var read = Layout.Read(Text().Replace("\"objects\": [],", ""), "x.jsonc");

        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
    }

    public static System.Collections.Generic.IEnumerable<object[]> BrokenEntries =>
        [
            ["size is a string", Text(size: "\"big\""), "size"],
            ["size not offered", Text(size: "9"), "size"],
            ["seed is a number", Text(seed: "5"), "seed"],
            ["seed is no seed", Text(seed: "\"abc\""), "seed"],
            ["height row too short", Text(height: Grid('1', (3, "111"))), "height[3]"],
            ["height row too long", Text(height: Grid('1', (7, new string('1', 33)))), "height[7]"],
            ["height has 31 rows", Text(height: Rows31), "height"],
            ["height outside 0-v", Text(height: Grid('1', (1, Row('1', 4, 'w')))), "height[1]"],
            ["height is no list", Text(height: "\"1\""), "height"],
            ["terrain letter unknown", Text(terrain: Grid('g', (2, Row('g', 9, 'Z')))), "terrain[2]"],
            ["terrain has 31 rows", Text(terrain: Rows31), "terrain"],
            ["lower row too short", Text(lower: Grid('g', (5, "g"))), "terrainLower[5]"],
            ["lower letter unknown", Text(lower: Grid('g', (6, Row('g', 0, '?')))), "terrainLower[6]"],
            ["object outside the map", Text(objects: """[{"x": 32, "y": 0, "code": 8}]"""), "objects[0]"],
            [
                "object below the map",
                Text(objects: """[{"x": 0, "y": 0, "code": 8}, {"x": 1, "y": -1, "code": 8}]"""),
                "objects[1]",
            ],
            ["object code 0", Text(objects: """[{"x": 0, "y": 0, "code": 0}]"""), "objects[0]"],
            ["object code 128", Text(objects: """[{"x": 0, "y": 0, "code": 128}]"""), "objects[0]"],
            ["object has an unknown key", Text(objects: """[{"x": 0, "y": 0, "code": 8, "z": 1}]"""), "objects[0]"],
            ["object lacks its code", Text(objects: """[{"x": 0, "y": 0}]"""), "objects[0]"],
            ["object is no object", Text(objects: "[3]"), "objects[0]"],
            [
                "two objects on one tile",
                Text(objects: """[{"x": 1, "y": 1, "code": 8}, {"x": 1, "y": 1, "code": 9}]"""),
                "objects[1]",
            ],
            ["a key twice", Text(extra: "").Replace("\"size\": 1,", "\"size\": 1, \"size\": 1,"), "size"],
        ];

    [TestMethod]
    [DynamicData(nameof(BrokenEntries))]
    public void AnEntryTheMapCannotDrawIsAProblemNamingTheEntry(string name, string text, string entry)
    {
        var read = Layout.Read(text, "layouts/broken.jsonc");

        read.Layout.Should().BeNull(because: name);
        read.Problems.Any(p =>
                p.StartsWith("layouts/broken.jsonc: " + entry) || p.StartsWith("layouts/broken.jsonc: " + entry + ":")
            )
            .Should()
            .BeTrue(because: name + ": " + string.Join("; ", read.Problems));
    }
}
