using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class OpenSettlersSourceTests
{
    // A content set folder in the temp folder. A PNG file holds "<width>x<height>:<fill>", which FakeDecoder turns
    // into an image; any other text does not decode.
    sealed class ContentFolder : IDisposable
    {
        public ContentFolder()
        {
            Root = Path.Combine(Path.GetTempPath(), "open-settlers-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            Entries = [];
            foreach (var key in Keys)
            {
                Entries[key] = Entry("a.png", "0, 0");
            }

            foreach (var key in FlamesKeys)
            {
                Entries[key] = Flames("small, 0, 0");
            }

            Png("a.png", "2x2:9");
        }

        public string Root { get; }

        // The manifest's entries by key, the raw JSON of each value; a test replaces one.
        public Dictionary<string, string> Entries { get; }

        public string? Extra { get; set; }

        public void Png(string path, string text) => Text(path, text);

        public void Text(string path, string text)
        {
            var full = Path.Combine(Root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text);
        }

        public static string Entry(string image, string anchor) =>
            $$"""{ "image": "{{image}}", "anchor": [{{anchor}}] }""";

        // A flame placement entry from flames written as "size, x, y".
        public static string Flames(params string[] flames) =>
            "{ \"flames\": ["
            + string.Join(
                ", ",
                flames
                    .Select(flame => flame.Split(", "))
                    .Select(part => $$"""{ "size": "{{part[0]}}", "at": [{{part[1]}}, {{part[2]}}] }""")
            )
            + "] }";

        public OpenSettlersSource Load()
        {
            var lines = Entries.Select(entry => $"\"{entry.Key}\": {entry.Value}").Concat(Extra is null ? [] : [Extra]);
            Text(OpenSettlersSource.ManifestFile, "{\n" + string.Join(",\n", lines) + "\n}");

            return OpenSettlersSource.Load(Root, new FakeDecoder());
        }

        public void Dispose() => Directory.Delete(Root, true);
    }

    sealed class FakeDecoder : IImageDecoder
    {
        public DecodedImage? Decode(string path)
        {
            var text = File.ReadAllText(path);
            var colon = text.IndexOf(':');
            var cross = text.IndexOf('x');
            if (colon < 0 || cross < 0)
            {
                return null;
            }

            var width = int.Parse(text[..cross]);
            var height = int.Parse(text[(cross + 1)..colon]);
            var rgba = new byte[width * height * 4];
            if (text[(colon + 1)..] == "mark")
            {
                // The first pixel carries the mark colour, every other pixel is (10, 20, 30).
                for (var pixel = 0; pixel < width * height; pixel++)
                {
                    byte[] value = pixel == 0 ? [255, 0, 255, 255] : [10, 20, 30, 255];
                    value.CopyTo(rgba, pixel * 4);
                }
            }
            else
            {
                Array.Fill(rgba, byte.Parse(text[(colon + 1)..]));
            }

            return new DecodedImage
            {
                Width = width,
                Height = height,
                Rgba = rgba,
            };
        }
    }

    static readonly string[] BuildingKeys =
    [
        "building/castle",
        "building/woodcutter",
        "building/stonecutter",
        "building/forester",
        "building/sawmill",
        "building/fisher",
        "building/farm",
        "building/baker",
        "building/mill",
        "building/pig-farm",
        "building/butcher",
        "building/guard-hut",
        "building/watchtower",
        "building/large-castle",
        "building/storehouse",
        "building/granite-mine",
        "building/coal-mine",
        "building/iron-mine",
        "building/gold-mine",
        "building/iron-smelter",
        "building/gold-smelter",
        "building/toolmaker",
        "building/weaponsmith",
        "building/boat-builder",
        "building/charcoal-burner",
        "building/site-small",
        "building/site-large",
        "building/stage-small",
        "building/stage-large",
    ];

    static IEnumerable<string> Keys =>
        Enumerable
            .Range(0, 16)
            .SelectMany(code => new[] { $"terrain/{code}/upper", $"terrain/{code}/lower" })
            .Concat(
                from direction in new[] { "east", "south-east", "south" }
                from difference in Enumerable.Range(-4, 9)
                select $"road/{direction}/{difference}"
            )
            .Concat(["object/flag"])
            .Concat(Enumerable.Range(8, 120).Select(code => $"object/{code}"))
            .Concat(BuildingKeys)
            .Concat(StandInRulesReader.GoodNames.Select(OpenSettlersSource.GoodKey))
            .Concat(["marker/flag", "marker/mine", "marker/small", "marker/large"])
            .Concat(["road-marker/end", "road-marker/blocked", "road-marker/way-back"])
            .Concat(Enumerable.Range(-4, 9).Select(difference => $"road-marker/slope/{difference}"))
            .Concat(["border/pole", "border/water"])
            .Concat(
                from size in new[] { "small", "large" }
                from phase in Enumerable.Range(0, 8)
                select $"flame/{size}/{phase}"
            )
            .Concat(
                from distance in Enumerable.Range(0, 4)
                from phase in Enumerable.Range(0, 4)
                select $"mark/{distance}/{phase}"
            )
            .Concat(["attack-cross", "settler/knight/fights", "settler/knight/defends", "settler/knight/dying"])
            .Concat(
                from pose in new[] { "walks", "rows", "rows-loaded", "waits" }
                select $"settler/boatman/{pose}"
            )
            .Concat(
                from job in new[]
                {
                    "carrier",
                    "woodcutter",
                    "stonecutter",
                    "fisher",
                    "builder",
                    "forester",
                    "digger",
                    "sawmiller",
                    "miller",
                    "baker",
                    "farmer",
                    "butcher",
                    "pig-farmer",
                    "knight",
                    "miner",
                    "smelter-worker",
                    "toolmaker",
                    "weaponsmith",
                    "boat-builder",
                    "geologist",
                    "converter-worker",
                    "castle-settler",
                }
                from kind in new[] { "walks", "carries", "cuts", "door", "hands-over", "waits" }
                select $"settler/{job}/{kind}"
            );

    // The types a placement builds: the construction milestone's, the six food buildings, and the three military buildings.
    static readonly BuildingType[] Placed =
    [
        BuildingType.Woodcutter,
        BuildingType.Stonecutter,
        BuildingType.Forester,
        BuildingType.Sawmill,
        BuildingType.Fisher,
        BuildingType.Farm,
        BuildingType.Butcher,
        BuildingType.PigFarm,
        BuildingType.Mill,
        BuildingType.Baker,
        BuildingType.GuardHut,
        BuildingType.Watchtower,
        BuildingType.LargeCastle,
        BuildingType.Storehouse,
        BuildingType.GraniteMine,
        BuildingType.CoalMine,
        BuildingType.IronMine,
        BuildingType.GoldMine,
        BuildingType.IronSmelter,
        BuildingType.GoldSmelter,
        BuildingType.Toolmaker,
        BuildingType.Weaponsmith,
        BuildingType.BoatBuilder,
        new BuildingType { Name = "charcoal-burner" },
    ];

    static readonly string[] FlamesKeys = ["flames/small", "flames/large", "flames/early-site"];

    static TerrainTriangle Triangle(int code, bool upper) =>
        new()
        {
            Column = 0,
            Row = 0,
            Upper = upper,
            Terrain = new Terrain { Code = code },
            Apex = 0,
            Left = 0,
            Right = 0,
            X = 100,
            Y = 50,
        };

    [TestMethod]
    public void ATerrainTriangleDrawsTheImageOfItsTerrainAndOrientationHungFromItsAnchor()
    {
        using var folder = new ContentFolder();
        folder.Png("five-upper.png", "4x3:5");
        folder.Entries["terrain/5/upper"] = ContentFolder.Entry("five-upper.png", "-2, -1");

        var image = folder.Load().Draw(Triangle(5, upper: true))!;

        (((int, int, int, int))((image.Width, image.Height, image.OffsetX, image.OffsetY))).Should().Be((4, 3, -2, -1));
        image.Rgba.Length.Should().Be(4 * 3 * 4);
        ((int)image.Rgba[0]).Should().Be(5);
    }

    [TestMethod]
    public void TheLowerTriangleOfATerrainDrawsItsOwnImage()
    {
        using var folder = new ContentFolder();
        folder.Png("five-lower.png", "6x1:6");
        folder.Entries["terrain/5/lower"] = ContentFolder.Entry("five-lower.png", "0, 0");

        var image = folder.Load().Draw(Triangle(5, upper: false))!;

        (((int, int))((image.Width, image.Height))).Should().Be((6, 1));
    }

    [TestMethod]
    [DataRow(RoadDirection.East, 0, "road/east/0", 3)]
    [DataRow(RoadDirection.SouthEast, -4, "road/south-east/-4", 4)]
    [DataRow(RoadDirection.South, 4, "road/south/4", 5)]
    public void ARoadStripDrawsTheImageOfItsDirectionAndDifference(
        RoadDirection direction,
        int difference,
        string key,
        int width
    )
    {
        using var folder = new ContentFolder();
        folder.Png("strip.png", $"{width}x1:1");
        folder.Entries[key] = ContentFolder.Entry("strip.png", "1, 2");

        var image = folder.Load().Draw(Strip(direction, difference))!;

        (((int, int, int, int))((image.Width, image.Height, image.OffsetX, image.OffsetY)))
            .Should()
            .Be((width, 1, 1, 2));
    }

    [TestMethod]
    [DataRow(5)]
    [DataRow(-5)]
    public void ARoadStripOfADifferenceBeyondFourDrawsNothing(int difference)
    {
        using var folder = new ContentFolder();

        folder.Load().Draw(Strip(RoadDirection.East, difference)).Should().BeNull();
    }

    static RoadStrip Strip(RoadDirection direction, int difference) =>
        new()
        {
            X = 10,
            Y = 20,
            Direction = direction,
            Difference = difference,
            Slope = 0,
            Ground = new Terrain { Code = 5 },
        };

    [TestMethod]
    public void TermsThatShareAFileAndAnAnchorShareOneImageInstance()
    {
        using var folder = new ContentFolder();
        var source = folder.Load();

        source.Draw(Triangle(7, false)).Should().BeSameAs(source.Draw(Triangle(4, true)));
        source.Draw(Triangle(4, true)).Should().BeSameAs(source.Draw(Triangle(4, true)));
    }

    [TestMethod]
    public void TheSameFileWithAnotherAnchorIsAnotherImage()
    {
        using var folder = new ContentFolder();
        folder.Entries["terrain/4/upper"] = ContentFolder.Entry("a.png", "1, 1");
        var source = folder.Load();

        source.Draw(Triangle(7, true)).Should().NotBeSameAs(source.Draw(Triangle(4, true)));
    }

    [TestMethod]
    public void ATerrainCodeTheSetHasNoKeyForDrawsNothing()
    {
        using var folder = new ContentFolder();

        folder.Load().Draw(Triangle(16, true)).Should().BeNull();
    }

    [TestMethod]
    public void AMapObjectDrawsTheImageOfItsCodeWithNoShadowWhateverItsStep()
    {
        using var folder = new ContentFolder();
        folder.Png("tree.png", "5x7:4");
        folder.Entries["object/13"] = ContentFolder.Entry("tree.png", "-2, -6");
        var source = folder.Load();

        var drawing = source.Draw(
            new MapObjectDraw
            {
                Row = 0,
                X = 0,
                Y = 0,
                Object = new MapObject { Code = 13 },
                Step = 0,
            }
        )!;

        drawing.Shadow.Should().BeNull();
        (
            ((int, int, int, int))(
                (drawing.Image!.Width, drawing.Image.Height, drawing.Image.OffsetX, drawing.Image.OffsetY)
            )
        )
            .Should()
            .Be((5, 7, -2, -6));
        source
            .Draw(
                new MapObjectDraw
                {
                    Row = 5,
                    X = 9,
                    Y = 9,
                    Object = new MapObject { Code = 13 },
                    Step = 77,
                }
            )!
            .Image.Should()
            .BeSameAs(drawing.Image);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(2)]
    [DataRow(4)]
    [DataRow(7)]
    [DataRow(128)]
    public void ACodeTheGameDrawsNoObjectForDrawsNothing(int code)
    {
        using var folder = new ContentFolder();

        folder
            .Load()
            .Draw(
                new MapObjectDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Object = new MapObject { Code = (byte)code },
                    Step = 0,
                }
            )
            .Should()
            .BeNull();
    }

    [TestMethod]
    public void TheFlagsClothTakesTheColourOfItsPlayer()
    {
        using var folder = new ContentFolder();
        folder.Png("flag.png", "2x1:mark");
        folder.Entries["object/flag"] = ContentFolder.Entry("flag.png", "0, -3");
        var source = folder.Load();

        Rgba(source, player: 1).Should().Equal([.. Pixel(1), 10, 20, 30, 255]);
        Rgba(source, player: 0).Should().Equal([.. Pixel(0), 10, 20, 30, 255]);

        static byte[] Pixel(int player) =>
            [
                OpenSettlersSource.PlayerColour(player).R,
                OpenSettlersSource.PlayerColour(player).G,
                OpenSettlersSource.PlayerColour(player).B,
                255,
            ];

        static byte[] Rgba(OpenSettlersSource source, int player) =>
            source
                .Draw(
                    new MapObjectDraw
                    {
                        Row = 0,
                        X = 0,
                        Y = 0,
                        Object = MapObject.Flag,
                        Step = 0,
                        Player = player,
                    }
                )!
                .Image!.Rgba;
    }

    [TestMethod]
    public void TheFlagDrawsItsOwnImage()
    {
        using var folder = new ContentFolder();
        folder.Png("flag.png", "3x4:2");
        folder.Entries["object/flag"] = ContentFolder.Entry("flag.png", "0, -3");

        var image = folder
            .Load()
            .Draw(
                new MapObjectDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Object = MapObject.Flag,
                    Step = 8,
                }
            )!
            .Image!;

        (((int, int, int, int))((image.Width, image.Height, image.OffsetX, image.OffsetY))).Should().Be((3, 4, 0, -3));
    }

    [TestMethod]
    [DataRow("object/flag")]
    [DataRow("object/8")]
    [DataRow("object/127")]
    public void AnObjectKeyTheManifestLacksIsRefusedByFileAndKey(string key)
    {
        using var folder = new ContentFolder();
        folder.Entries.Remove(key);

        Refuses(folder, "manifest.json", key);
    }

    [TestMethod]
    [DataRow("flames/small")]
    [DataRow("flames/large")]
    [DataRow("flames/early-site")]
    [DataRow("flame/small/0")]
    [DataRow("flame/large/7")]
    public void AManifestWithoutAFlameEntryIsRefusedNamingIt(string key)
    {
        using var folder = new ContentFolder();
        folder.Entries.Remove(key);

        Refuses(folder, "manifest.json", key);
    }

    [TestMethod]
    [DataRow("{ \"flames\": 3 }")]
    [DataRow("{ \"flames\": [{ \"size\": \"small\", \"at\": [1] }] }")]
    [DataRow("{ \"flames\": [{ \"size\": \"huge\", \"at\": [1, 2] }] }")]
    public void AMalformedFlamePlacementIsRefusedNamingItsKey(string value)
    {
        using var folder = new ContentFolder();
        folder.Entries["flames/large"] = value;

        Refuses(folder, "manifest.json", "flames/large");
    }

    [TestMethod]
    public void ASmallBuildingsFlamesAreTheSmallPlacementsInOrderAndAnEarlySiteTakesTheEarlySitesWhateverItsType()
    {
        using var folder = new ContentFolder();
        folder.Entries["flames/small"] = ContentFolder.Flames("small, -3, -10", "large, 4, -12");
        folder.Entries["flames/early-site"] = ContentFolder.Flames("large, 1, -5");

        var source = folder.Load();

        source
            .Flames(BuildingType.Woodcutter, earlySite: false)
            .ToArray()
            .Should()
            .Equal([
                new Flame
                {
                    Size = FlameSize.Small,
                    X = -3,
                    Y = -10,
                },
                new Flame
                {
                    Size = FlameSize.Large,
                    X = 4,
                    Y = -12,
                },
            ]);
        source
            .Flames(BuildingType.Mill, earlySite: true)
            .ToArray()
            .Should()
            .Equal([
                new Flame
                {
                    Size = FlameSize.Large,
                    X = 1,
                    Y = -5,
                },
            ]);
        source.Flames(BuildingType.Castle, earlySite: false).Should().BeEmpty();
    }

    [TestMethod]
    public void ALargeBuildingsFlamesAreTheLargePlacements()
    {
        using var folder = new ContentFolder();
        folder.Entries["flames/large"] = ContentFolder.Flames("large, 2, -20");

        folder
            .Load()
            .Flames(BuildingType.Sawmill, earlySite: false)
            .ToArray()
            .Should()
            .Equal([
                new Flame
                {
                    Size = FlameSize.Large,
                    X = 2,
                    Y = -20,
                },
            ]);
    }

    [TestMethod]
    [DataRow(FlameSize.Small, 0, "flame/small/0")]
    [DataRow(FlameSize.Small, 5, "flame/small/5")]
    [DataRow(FlameSize.Large, 7, "flame/large/7")]
    public void EachFlameDrawsTheImageOfItsSizeAndPhase(FlameSize size, int phase, string key)
    {
        using var folder = new ContentFolder();
        folder.Entries[key] = ContentFolder.Entry("f.png", "-2, -8");
        folder.Png("f.png", "4x9:7");

        var image = folder
            .Load()
            .Draw(
                new FlameDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Size = size,
                    Phase = phase,
                }
            )!;

        (((int, int, int, int))((image.Width, image.Height, image.OffsetX, image.OffsetY))).Should().Be((4, 9, -2, -8));
    }

    [TestMethod]
    [DataRow(0, 0, "mark/0/0")]
    [DataRow(2, 3, "mark/2/3")]
    [DataRow(3, 1, "mark/3/1")]
    public void AMarkDrawsTheImageOfItsEnemyDistanceAndPhase(int distance, int phase, string key)
    {
        using var folder = new ContentFolder();
        folder.Entries[key] = ContentFolder.Entry("m.png", "0, -10");
        folder.Png("m.png", "6x11:7");

        var image = folder
            .Load()
            .Draw(
                new DistanceMarkDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Distance = distance,
                    Phase = phase,
                }
            )!;

        (((int, int, int, int))((image.Width, image.Height, image.OffsetX, image.OffsetY)))
            .Should()
            .Be((6, 11, 0, -10));
    }

    // A set holds no image of a boat under construction (content-format.md): the boat's good image grows from the bottom with the progress, by
    // one eighth of its height for each step.
    [TestMethod]
    [DataRow(1, 2)]
    [DataRow(4, 5)]
    [DataRow(7, 8)]
    public void TheGrowingBoatShowsTheBottomOfTheBoatsGoodImage(int progress, int rows)
    {
        using var folder = new ContentFolder();
        folder.Entries["good/boat"] = ContentFolder.Entry("b.png", "-4, -8");
        folder.Png("b.png", "8x8:7");

        var image = folder
            .Load()
            .Draw(
                new BoatDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Progress = progress,
                }
            )!;

        (((int, int, int, int))((image.Width, image.Height, image.OffsetX, image.OffsetY)))
            .Should()
            .Be((8, rows, -4, -rows));
    }

    [TestMethod]
    public void TheCrossOfAnAttackableBuildingDrawsItsImage()
    {
        using var folder = new ContentFolder();
        folder.Entries["attack-cross"] = ContentFolder.Entry("c.png", "-6, -1");
        folder.Png("c.png", "13x13:7");

        var image = folder
            .Load()
            .Draw(
                new AttackCrossDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                }
            )!;

        (((int, int, int, int))((image.Width, image.Height, image.OffsetX, image.OffsetY)))
            .Should()
            .Be((13, 13, -6, -1));
    }

    // Every type a placement builds is drawn finished and at each stage of its site (INV-0015): the progress word alone picks the stage.
    [TestMethod]
    public void TheCheckedInContentSetDrawsEveryPlacedTypeFinishedAndAtEachSiteStage()
    {
        var source = OpenSettlersSource.Load(RepoPath("content/basic"), new HeaderDecoder());

        foreach (var type in Placed)
        {
            var finished = source.Draw(
                new BuildingDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Type = type,
                }
            );
            (finished?.Image).Should().NotBeNull(because: $"{type} finished");
            foreach (var progress in new ushort[] { 0, 1, 0x0100, 0x3000, 0x8000, 0xc000 })
            {
                var drawing = source.Draw(
                    new BuildingDraw
                    {
                        Row = 0,
                        X = 0,
                        Y = 0,
                        Type = type,
                        SiteProgress = progress,
                    }
                );
                (drawing?.Image).Should().NotBeNull(because: $"{type} site at {progress:x4}");
            }
        }
    }

    [TestMethod]
    public void TheCheckedInContentSetGivesFlamesForEveryBuildingTheGameCanTakeDownAndForAnEarlySite()
    {
        var source = OpenSettlersSource.Load(RepoPath("content/basic"), new HeaderDecoder());

        foreach (var (type, earlySite) in Placed.Select(type => (type, false)).Append((BuildingType.Woodcutter, true)))
        {
            var flames = source.Flames(type, earlySite);
            flames.Should().NotBeEmpty(because: $"{type} early site {earlySite}");
            foreach (var flame in flames)
            {
                for (var phase = 0; phase < 8; phase++)
                {
                    source
                        .Draw(
                            new FlameDraw
                            {
                                Row = 0,
                                X = 0,
                                Y = 0,
                                Size = flame.Size,
                                Phase = phase,
                            }
                        )
                        .Should()
                        .NotBeNull();
                }
            }
        }
    }

    [TestMethod]
    [DataRow(BuildMarker.Flag, "marker/flag")]
    [DataRow(BuildMarker.Mine, "marker/mine")]
    [DataRow(BuildMarker.Small, "marker/small")]
    [DataRow(BuildMarker.Large, "marker/large")]
    public void EachBuildMarkerDrawsTheImageOfItsKey(BuildMarker marker, string key)
    {
        using var folder = new ContentFolder();
        folder.Entries[key] = ContentFolder.Entry("m.png", "-2, -5");
        folder.Png("m.png", "3x6:7");

        var image = folder.Load().Draw(marker)!;

        (((int, int, int, int))((image.Width, image.Height, image.OffsetX, image.OffsetY))).Should().Be((3, 6, -2, -5));
    }

    [TestMethod]
    [DataRow("marker/flag")]
    [DataRow("marker/mine")]
    [DataRow("marker/small")]
    [DataRow("marker/large")]
    public void AMarkerKeyTheManifestLacksIsRefusedByFileAndKey(string key)
    {
        using var folder = new ContentFolder();
        folder.Entries.Remove(key);

        Refuses(folder, "manifest.json", key);
    }

    static BorderPost Post(int ground, int slope = 0) =>
        new()
        {
            Column = 0,
            Row = 0,
            X = 0,
            Y = 0,
            Direction = RoadDirection.East,
            Slope = slope,
            Ground = new Terrain { Code = ground },
        };

    [TestMethod]
    public void ALandPostDrawsThePoleAndAWaterPostTheWaterPostTheSameInstanceForEqualPicks()
    {
        using var folder = new ContentFolder();
        folder.Entries["border/pole"] = ContentFolder.Entry("pole.png", "-1, -9");
        folder.Entries["border/water"] = ContentFolder.Entry("water.png", "-2, -6");
        folder.Png("pole.png", "3x10:4");
        folder.Png("water.png", "5x7:6");
        var source = folder.Load();

        var pole = source.Draw(Post(5))!;
        var water = source.Draw(Post(3))!;

        (((int, int, int, int))((pole.Width, pole.Height, pole.OffsetX, pole.OffsetY))).Should().Be((3, 10, -1, -9));
        (((int, int, int, int))((water.Width, water.Height, water.OffsetX, water.OffsetY))).Should().Be((5, 7, -2, -6));
        // The slope does not change the pick, nor does the ground on land.
        source.Draw(Post(15, slope: -20)).Should().BeSameAs(pole);
        source.Draw(Post(0, slope: 7)).Should().BeSameAs(water);
    }

    [TestMethod]
    [DataRow("border/pole")]
    [DataRow("border/water")]
    public void ABorderKeyTheManifestLacksIsRefusedByFileAndKey(string key)
    {
        using var folder = new ContentFolder();
        folder.Entries.Remove(key);

        Refuses(folder, "manifest.json", key);
    }

    [TestMethod]
    [DataRow(RoadMarkerKind.End, 0, "road-marker/end")]
    [DataRow(RoadMarkerKind.Blocked, 0, "road-marker/blocked")]
    [DataRow(RoadMarkerKind.WayBack, 0, "road-marker/way-back")]
    [DataRow(RoadMarkerKind.Slope, -4, "road-marker/slope/-4")]
    [DataRow(RoadMarkerKind.Slope, 0, "road-marker/slope/0")]
    [DataRow(RoadMarkerKind.Slope, 4, "road-marker/slope/4")]
    public void EachRoadMarkerDrawsTheImageOfItsKey(RoadMarkerKind kind, int difference, string key)
    {
        using var folder = new ContentFolder();
        folder.Entries[key] = ContentFolder.Entry("r.png", "-4, -3");
        folder.Png("r.png", "8x6:7");

        var image = folder.Load().Draw(new RoadMarker { Kind = kind, Difference = difference })!;

        (((int, int, int, int))((image.Width, image.Height, image.OffsetX, image.OffsetY))).Should().Be((8, 6, -4, -3));
    }

    [TestMethod]
    [DataRow(-5)]
    [DataRow(5)]
    public void ASlopeBeyondFourEitherWayDrawsNothing(int difference)
    {
        using var folder = new ContentFolder();

        folder.Load().Draw(new RoadMarker { Kind = RoadMarkerKind.Slope, Difference = difference }).Should().BeNull();
    }

    [TestMethod]
    [DataRow("road-marker/end")]
    [DataRow("road-marker/way-back")]
    [DataRow("road-marker/slope/-4")]
    public void ARoadMarkerKeyTheManifestLacksIsRefusedByFileAndKey(string key)
    {
        using var folder = new ContentFolder();
        folder.Entries.Remove(key);

        Refuses(folder, "manifest.json", key);
    }

    [TestMethod]
    public void TheWaterRippleDrawsNothing()
    {
        using var folder = new ContentFolder();

        folder
            .Load()
            .Draw(
                new WaterRipple
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Tile = 0,
                    Step = 0,
                }
            )
            .Should()
            .BeNull();
    }

    [TestMethod]
    [DataRow(0x18, "building/castle")]
    [DataRow(2, "building/woodcutter")]
    [DataRow(4, "building/stonecutter")]
    [DataRow(9, "building/forester")]
    [DataRow(0x11, "building/sawmill")]
    [DataRow(1, "building/fisher")]
    [DataRow(0xc, "building/farm")]
    [DataRow(0xd, "building/butcher")]
    [DataRow(0xe, "building/pig-farm")]
    [DataRow(0xf, "building/mill")]
    [DataRow(0x10, "building/baker")]
    [DataRow(0xb, "building/guard-hut")]
    [DataRow(0x15, "building/watchtower")]
    [DataRow(0x16, "building/large-castle")]
    public void ABuildingDrawsItsOwnImageWithNoShadow(int type, string key)
    {
        using var folder = new ContentFolder();
        folder.Png("building.png", "9x8:6");
        folder.Entries[key] = ContentFolder.Entry("building.png", "-4, -7");

        var drawing = folder
            .Load()
            .Draw(
                new BuildingDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Type = TestCatalog.BuildingOf(type),
                }
            )!;

        drawing.Shadow.Should().BeNull();
        (
            ((int, int, int, int))(
                (drawing.Image!.Width, drawing.Image.Height, drawing.Image.OffsetX, drawing.Image.OffsetY)
            )
        )
            .Should()
            .Be((9, 8, -4, -7));
    }

    [TestMethod]
    [DataRow(0, "building/site-large")]
    [DataRow(1, "building/site-small")]
    public void ABuildingSiteDrawsTheImageOfItsProgressWhateverItsType(int progress, string key)
    {
        using var folder = new ContentFolder();
        folder.Png("site.png", "9x8:6");
        folder.Entries[key] = ContentFolder.Entry("site.png", "-4, -7");
        var source = folder.Load();

        var drawing = source.Draw(
            new BuildingDraw
            {
                Row = 0,
                X = 0,
                Y = 0,
                Type = BuildingType.Sawmill,
                SiteProgress = (ushort)progress,
            }
        )!;

        drawing.Shadow.Should().BeNull();
        (((int, int))((drawing.Image!.Width, drawing.Image.Height))).Should().Be((9, 8));
        source
            .Draw(
                new BuildingDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Type = BuildingType.Woodcutter,
                    SiteProgress = (ushort)progress,
                }
            )!
            .Image.Should()
            .BeSameAs(drawing.Image);
    }

    [TestMethod]
    public void ASiteGrowsItsScaffoldOverItsBaseAsItsProgressRises()
    {
        using var folder = new ContentFolder();
        folder.Png("base.png", "9x2:6");
        folder.Png("scaffold.png", "9x8:5");
        folder.Entries["building/site-small"] = ContentFolder.Entry("base.png", "-4, -1");
        folder.Entries["building/stage-small"] = ContentFolder.Entry("scaffold.png", "-4, -7");
        var source = folder.Load();

        // Twice the progress word is the fraction of the scaffold's height that shows from the bottom: (0x200 * 8 >> 16) + 1 = 1 row, and
        // (0x6000 * 8 >> 16) + 1 = 4 rows; the base is 2 rows high and its bottom row is the scaffold's.
        var low = source
            .Draw(
                new BuildingDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Type = BuildingType.Forester,
                    SiteProgress = 0x0100,
                }
            )!
            .Image!;
        var high = source
            .Draw(
                new BuildingDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Type = BuildingType.Forester,
                    SiteProgress = 0x3000,
                }
            )!
            .Image!;

        (((int, int))((low.Height, low.OffsetY))).Should().Be((2, -1));
        (((int, int))((high.Height, high.OffsetY))).Should().Be((4, -3));
        ((int)high.Rgba[0]).Should().Be(5, because: "the scaffold shows in the rows above the base");
    }

    [TestMethod]
    public void ASiteInTheSecondHalfDrawsTheWholeScaffoldAndTheFinishedBuildingGrowingOverIt()
    {
        using var folder = new ContentFolder();
        folder.Png("scaffold.png", "9x8:5");
        folder.Png("hut.png", "9x8:4");
        folder.Entries["building/stage-small"] = ContentFolder.Entry("scaffold.png", "-4, -7");
        folder.Entries["building/forester"] = ContentFolder.Entry("hut.png", "-4, -7");
        var source = folder.Load();

        var first = source
            .Draw(
                new BuildingDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Type = BuildingType.Forester,
                    SiteProgress = 0x8000,
                }
            )!
            .Image!;
        var later = source
            .Draw(
                new BuildingDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Type = BuildingType.Forester,
                    SiteProgress = 0xc000,
                }
            )!
            .Image!;

        // The whole scaffold alone at 0x8000; then the building's bottom (0x8000 * 8 >> 16) + 1 = 5 rows over it.
        ((int)first.Rgba[0])
            .Should()
            .Be(5);
        ((int)later.Rgba[0]).Should().Be(5, because: "the rows above the grown building still show the scaffold");
        ((int)later.Rgba[(7 * 9) * 4])
            .Should()
            .Be(4, because: "the building's rows cover the scaffold's at the bottom");
    }

    // The castle under construction grows the set's castle by its progress word, with no site layer under it; the set's castle has no
    // shadow, so its image draws alone.
    [TestMethod]
    public void TheCastleUnderConstructionGrowsTheSetsCastleByItsProgressWord()
    {
        using var folder = new ContentFolder();
        folder.Png("base.png", "9x2:6");
        folder.Png("castle.png", "9x8:4");
        folder.Entries["building/site-small"] = ContentFolder.Entry("base.png", "-4, -1");
        folder.Entries["building/site-large"] = ContentFolder.Entry("base.png", "-4, -1");
        folder.Entries[OpenSettlersSource.CastleKey] = ContentFolder.Entry("castle.png", "-4, -7");
        var source = folder.Load();
        ObjectDrawing Castle(ushort? progress) =>
            source.Draw(
                new BuildingDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Type = BuildingType.Castle,
                    SiteProgress = progress,
                }
            )!;

        // (0x8000 * 8 >> 16) + 1 = 5 rows of 8; a progress of 0 shows the bottom row, with no ground under it.
        (((int, int))((Castle(0).Image!.Height, Castle(0).Image!.OffsetY)))
            .Should()
            .Be((1, 0));
        (((int, int))((Castle(0x8000).Image!.Height, Castle(0x8000).Image!.OffsetY))).Should().Be((5, -4));
        ((int)Castle(0x8000).Image!.Rgba[0]).Should().Be(4, because: "the castle's own pixels");
        Castle(null).Image!.Height.Should().Be(8, because: "the castle that stands, whole");
        Castle(0x8000).Shadow.Should().BeNull();
    }

    [TestMethod]
    public void ABuildingTypeTheGameDrawsNoBuildingForDrawsNothing()
    {
        using var folder = new ContentFolder();

        folder
            .Load()
            .Draw(
                new BuildingDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Type = BuildingType.None,
                }
            )
            .Should()
            .BeNull();
    }

    [TestMethod]
    [DataRow("building/castle")]
    [DataRow("building/woodcutter")]
    [DataRow("building/stonecutter")]
    [DataRow("building/forester")]
    [DataRow("building/sawmill")]
    [DataRow("building/fisher")]
    [DataRow("building/farm")]
    [DataRow("building/baker")]
    [DataRow("building/mill")]
    [DataRow("building/pig-farm")]
    [DataRow("building/butcher")]
    [DataRow("building/guard-hut")]
    [DataRow("building/watchtower")]
    [DataRow("building/large-castle")]
    [DataRow("building/site-small")]
    [DataRow("building/site-large")]
    [DataRow("building/stage-small")]
    [DataRow("building/stage-large")]
    public void ABuildingKeyTheManifestLacksIsRefusedByFileAndKey(string key)
    {
        using var folder = new ContentFolder();
        folder.Entries.Remove(key);

        Refuses(folder, "manifest.json", key);
    }

    [TestMethod]
    public void AGoodDrawsTheImageOfItsStableNameWithNoShadow()
    {
        using var folder = new ContentFolder();
        folder.Png("log.png", "4x2:7");
        folder.Entries["good/log"] = ContentFolder.Entry("log.png", "-2, -2");
        var source = folder.Load();

        var drawing = source.Draw(AtFlag(Good.Log))!;

        drawing.Shadow.Should().BeNull();
        (
            ((int, int, int, int))(
                (drawing.Image!.Width, drawing.Image.Height, drawing.Image.OffsetX, drawing.Image.OffsetY)
            )
        )
            .Should()
            .Be((4, 2, -2, -2));
    }

    [TestMethod]
    public void AGoodWithNoImageDrawsNothingAndTheSetStillLoads()
    {
        using var folder = new ContentFolder();
        folder.Png("log.png", "4x2:7");
        folder.Entries["good/log"] = ContentFolder.Entry("log.png", "0, 0");
        var source = folder.Load();

        source.Draw(AtFlag(new Good { Name = "wine" })).Should().BeNull(because: "no good draws another's image");
        source.Draw(AtFlag(Good.None)).Should().BeNull();
    }

    [TestMethod]
    public void ACarriedGoodWithNoImageIsNotDrawnCarried()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("carries.png", "2x2:3");
        folder.Entries["settler/woodcutter/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/woodcutter/carries"] = ContentFolder.Entry("carries.png", "0, 0");
        var source = folder.Load();

        var log = source.Draw(Settler(new Woodcutter(), Walking(), carried: Good.Log))!;
        var wine = source.Draw(Settler(new Woodcutter(), Walking(), carried: new Good { Name = "wine" }))!;

        ((log.Image!.Rgba[0], wine.Image!.Rgba[0])).Should().Be((3, 1));
    }

    [TestMethod]
    public void AGoodWithNoImageLaidDownOrSteppedOutWithIsNotDrawnCarried()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("carries.png", "2x2:2");
        folder.Entries["settler/sawmiller/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/sawmiller/carries"] = ContentFolder.Entry("carries.png", "0, 0");
        var source = folder.Load();
        var wine = new Good { Name = "wine" };

        var putsDown = source.Draw(Settler(new Sawmiller(), new PutsDownGood { Good = wine }))!.Image!;
        var stepsOut = source
            .Draw(Settler(new Sawmiller(), new WaitsOutStep { Then = new PutsDownGood { Good = wine } }))!
            .Image!;
        var plank = source.Draw(Settler(new Sawmiller(), new PutsDownGood { Good = Good.Plank }))!.Image!;

        ((putsDown.Rgba[0], stepsOut.Rgba[0], plank.Rgba[0])).Should().Be((1, 1, 2));
    }

    [TestMethod]
    [DataRow("good/fish")]
    [DataRow("good/shield")]
    public void AGoodKeyTheManifestLacksIsRefusedByFileAndKey(string key)
    {
        using var folder = new ContentFolder();
        folder.Entries.Remove(key);

        Refuses(folder, "manifest.json", key);
    }

    static GoodAtFlag AtFlag(Good good) =>
        new()
        {
            Row = 0,
            X = 0,
            Y = 0,
            Good = good,
        };

    static SettlerDraw Settler(
        Job job,
        Activity activity,
        SettlerPart part = SettlerPart.Figure,
        Heading? heading = null,
        int frame = 0,
        int step = 0,
        int player = 0,
        Good? carried = null
    ) =>
        new()
        {
            Row = 0,
            X = 0,
            Y = 0,
            Part = part,
            Job = job,
            Activity = activity,
            Heading = heading,
            Frame = frame,
            Step = step,
            Player = player,
            Carried = carried ?? Good.None,
        };

    static Activity Walking(Heading? heading = null) =>
        new WalksRoad { Load = null, Heading = heading ?? new Heading { Value = 0 } };

    static Activity Cutting() =>
        new Cuts
        {
            Back = new Vector(0, 0),
            SecondVariant = false,
            Count = 0,
            Memory = 0,
        };

    [TestMethod]
    public void AWoodcutterWalkingCuttingAndCarryingEachDrawsItsOwnFrame()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("cuts.png", "2x2:2");
        folder.Png("carries.png", "2x2:3");
        folder.Entries["settler/woodcutter/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/woodcutter/cuts"] = ContentFolder.Entry("cuts.png", "0, 0");
        folder.Entries["settler/woodcutter/carries"] = ContentFolder.Entry("carries.png", "0, 0");
        var source = folder.Load();

        var walks = source.Draw(Settler(new Woodcutter(), Walking()))!.Image!;
        var cuts = source.Draw(Settler(new Woodcutter(), Cutting()))!.Image!;
        var carries = source.Draw(Settler(new Woodcutter(), Walking(), carried: Good.Log))!.Image!;

        ((walks.Rgba[0], cuts.Rgba[0], carries.Rgba[0])).Should().Be((1, 2, 3));
    }

    [TestMethod]
    public void AWoodcuttersWayBackWithALogIsDrawnInTheCarriesPose()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("carries.png", "2x2:3");
        folder.Entries["settler/woodcutter/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/woodcutter/carries"] = ContentFolder.Entry("carries.png", "0, 0");
        var source = folder.Load();

        var withLog = source
            .Draw(
                Settler(
                    new Woodcutter(),
                    new WalksFree
                    {
                        Trip = new Trip
                        {
                            Remaining = new Vector(2, 1),
                            Purpose = new BackToHut { Carrying = true },
                        },
                    }
                )
            )!
            .Image!;
        var withoutLog = source
            .Draw(
                Settler(
                    new Woodcutter(),
                    new WalksFree
                    {
                        Trip = new Trip
                        {
                            Remaining = new Vector(2, 1),
                            Purpose = new BackToHut { Carrying = false },
                        },
                    }
                )
            )!
            .Image!;

        ((withLog.Rgba[0], withoutLog.Rgba[0])).Should().Be((3, 1));
    }

    [TestMethod]
    public void TheFrameOfAJobAndActivityStaysTheSameAcrossStepsFramesAndHeadings()
    {
        using var folder = new ContentFolder();
        var source = folder.Load();

        var first = source
            .Draw(Settler(new Woodcutter(), Walking(new Heading { Value = 0 }), frame: 7, step: 0))!
            .Image;
        var other = source
            .Draw(Settler(new Woodcutter(), Walking(new Heading { Value = 3 }), frame: 31, step: 40))!
            .Image;
        var waiting = source.Draw(Settler(new Woodcutter(), new WaitsOutStep { Then = Walking() }, step: 5))!.Image;

        other.Should().BeSameAs(first);
        waiting.Should().BeSameAs(first);
    }

    // A knight in the blows of a fight (state 0x30 at a flag, 0x3c in the field, 0x31 for the defender, 0x3d for the walker) is drawn in a frame of its
    // own, and so is the dying figure (the job of the loser, 0x1b, whatever the state it keeps); the other knights' states keep the walking frame.
    // The basic set draws one frame for each, a stand-in (docs/rules/military-fight.md, "Drawing the fight").
    static IEnumerable<object[]> FightingActivities =>
        new Activity[]
        {
            new Fights
            {
                InField = false,
                Opponent = 3,
                Position = 0,
                Won = true,
                Blow = 0,
            },
            new Fights
            {
                InField = true,
                Opponent = 3,
                Position = 0,
                Won = false,
                Blow = 0,
            },
            new DefenderFights(),
            new WalkerInFight
            {
                StateCode = 0x3d,
                Remaining = new Vector(0, 0),
                Word = 0,
            },
        }.Select(activity => new object[] { activity });

    [TestMethod]
    [DynamicData(nameof(FightingActivities))]
    public void AKnightInTheBlowsOfAFightIsDrawnInTheFrameOfItsSide(Activity activity)
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("fights.png", "2x2:2");
        folder.Png("defends.png", "2x2:4");
        folder.Entries["settler/knight/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/knight/fights"] = ContentFolder.Entry("fights.png", "0, 0");
        folder.Entries["settler/knight/defends"] = ContentFolder.Entry("defends.png", "0, 0");
        var source = folder.Load();

        // The knight that began the fight (state 0x30 or 0x3c) has the first frame, the defender (0x31) and the walker (0x3d) the second.
        var expected = activity is Fights ? 2 : 4;
        source.Draw(Settler(new Knight(2), activity))!.Image!.Rgba[0].Should().Be((byte)expected);
    }

    [TestMethod]
    public void AKnightThatWaitsOrWalksOnTheWayToAFightIsDrawnInTheWalkingFrame()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("fights.png", "2x2:2");
        folder.Entries["settler/knight/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/knight/fights"] = ContentFolder.Entry("fights.png", "0, 0");
        var source = folder.Load();
        Activity[] activities =
        [
            new AttackerCalls(),
            new AttackerAwaits { Defender = 3 },
            new DefenderStands(),
            new AttackerWon { Defender = 3 },
            new KnightWalks
            {
                Trip = new Trip
                {
                    Remaining = new Vector(1, 0),
                    Purpose = new Attacks(),
                    Memory = 8,
                },
            },
        ];

        activities
            .Select(activity => source.Draw(Settler(new Knight(0), activity))!.Image!.Rgba[0])
            .Should()
            .OnlyContain(r => r == 1);
    }

    [TestMethod]
    [DynamicData(nameof(FightingActivities))]
    public void TheDyingFigureIsDrawnInTheDyingFrameWhateverTheActivityItKeeps(Activity activity)
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("dying.png", "2x2:3");
        folder.Entries["settler/knight/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/knight/dying"] = ContentFolder.Entry("dying.png", "0, 0");
        var source = folder.Load();

        source.Draw(Settler(new UnportedJob(0x1b), activity))!.Image!.Rgba[0].Should().Be(3);
        source.Draw(Settler(new UnportedJob(0x1b), new Dying()))!.Image!.Rgba[0].Should().Be(3);
    }

    [TestMethod]
    public void AnotherUnportedJobDrawsNothing()
    {
        using var folder = new ContentFolder();
        var source = folder.Load();

        source.Draw(Settler(new UnportedJob(28), new Dying())).Should().BeNull();
    }

    [TestMethod]
    public void TheFightingAndTheDyingFramesTakeThePlayersColour()
    {
        using var folder = new ContentFolder();
        var source = folder.Load();
        Activity fights = new DefenderFights();

        foreach (var job in new Job[] { new Knight(1), new UnportedJob(0x1b) })
        {
            var first = source.Draw(Settler(job, fights, player: 0))!.Image!;
            var second = source.Draw(Settler(job, fights, player: 1))!.Image!;
            second.Should().NotBeSameAs(first, because: job.ToString());
            source.Draw(Settler(job, fights, player: 1))!.Image.Should().BeSameAs(second, because: job.ToString());
        }
    }

    [TestMethod]
    public void ASettlerDrawsItsFigureOnlyAndNoShadow()
    {
        using var folder = new ContentFolder();
        var source = folder.Load();

        source.Draw(Settler(new Carrier(), Walking()))!.Shadow.Should().BeNull();
        source.Draw(Settler(new Carrier(), Walking(), SettlerPart.Overlay)).Should().BeNull();
        source.Draw(Settler(new Carrier(), Walking(), SettlerPart.SecondFigure)).Should().BeNull();
    }

    [TestMethod]
    public void AStonecutterWalkingCuttingAndCarryingTheStoneEachDrawsItsOwnFrame()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("cuts.png", "2x2:2");
        folder.Png("carries.png", "2x2:3");
        folder.Entries["settler/stonecutter/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/stonecutter/cuts"] = ContentFolder.Entry("cuts.png", "0, 0");
        folder.Entries["settler/stonecutter/carries"] = ContentFolder.Entry("carries.png", "0, 0");
        var source = folder.Load();
        var outbound = new WalksFree
        {
            Trip = new Trip
            {
                Remaining = new Vector(2, 1),
                Purpose = new ToHeap { Back = new Vector(-2, -1) },
            },
            EyesHeaps = true,
        };
        var back = new WalksFree
        {
            Trip = new Trip
            {
                Remaining = new Vector(2, 1),
                Purpose = new BackToHut { Carrying = true },
            },
        };

        var walks = source.Draw(Settler(new Stonecutter(), outbound))!.Image!;
        var cuts = source
            .Draw(
                Settler(
                    new Stonecutter(),
                    new CutsStone
                    {
                        Back = new Vector(0, 0),
                        Phase = 1,
                        Quarter = 0,
                    }
                )
            )!
            .Image!;
        var carries = source.Draw(Settler(new Stonecutter(), back))!.Image!;

        ((walks.Rgba[0], cuts.Rgba[0], carries.Rgba[0])).Should().Be((1, 2, 3));
    }

    [TestMethod]
    public void AForesterWalkingAndPlantingEachDrawsItsOwnFrame()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("cuts.png", "2x2:2");
        folder.Entries["settler/forester/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/forester/cuts"] = ContentFolder.Entry("cuts.png", "0, 0");
        var source = folder.Load();
        var outbound = new WalksFree
        {
            Trip = new Trip
            {
                Remaining = new Vector(2, 1),
                Purpose = new ToSpot { Back = new Vector(-2, -1) },
            },
        };

        var walks = source.Draw(Settler(new Forester(), outbound))!.Image!;
        var plants = source
            .Draw(
                Settler(
                    new Forester(),
                    new Plants
                    {
                        Back = new Vector(-2, -1),
                        Planted = false,
                        Memory = 8,
                    }
                )
            )!
            .Image!;

        ((walks.Rgba[0], plants.Rgba[0])).Should().Be((1, 2));
    }

    [TestMethod]
    public void AJobTheGameDrawsNoFigureForDrawsNothing()
    {
        using var folder = new ContentFolder();

        folder.Load().Draw(Settler(new Jobless(), Walking())).Should().BeNull();
    }

    [TestMethod]
    [DataRow("carrier")]
    [DataRow("woodcutter")]
    [DataRow("stonecutter")]
    [DataRow("fisher")]
    [DataRow("builder")]
    [DataRow("forester")]
    [DataRow("digger")]
    [DataRow("sawmiller")]
    [DataRow("miller")]
    [DataRow("baker")]
    [DataRow("farmer")]
    [DataRow("butcher")]
    [DataRow("pig-farmer")]
    [DataRow("knight")]
    [DataRow("castle-settler")]
    public void EachJobDrawsAnImageForEveryActivityKind(string job)
    {
        using var folder = new ContentFolder();
        var source = folder.Load();
        var jobs = new Dictionary<string, Job>
        {
            ["carrier"] = new Carrier(),
            ["woodcutter"] = new Woodcutter(),
            ["stonecutter"] = new Stonecutter(),
            ["fisher"] = new Fisher(),
            ["builder"] = new Builder(),
            ["forester"] = new Forester(),
            ["digger"] = new Digger(),
            ["sawmiller"] = new Sawmiller(),
            ["miller"] = new Miller(),
            ["baker"] = new Baker(),
            ["farmer"] = new Farmer(),
            ["butcher"] = new Butcher(),
            ["pig-farmer"] = new PigFarmer(),
            ["knight"] = new Knight(),
            ["castle-settler"] = new CastleSettler(),
        };
        Activity[] activities =
        [
            new CutsStone
            {
                Back = new Vector(0, 0),
                Phase = 1,
                Quarter = 0,
            },
            new Plants
            {
                Back = new Vector(0, 0),
                Planted = true,
                Memory = 8,
            },
            new Digs
            {
                Pass = 15,
                Target = 10,
                Node = 6,
                Phase = 1,
            },
            new Saws { Sawing = true },
            new Smelts { Phase = 1, Remaining = 2 },
            new MakesTools { Stroke = 2 },
            new TendsPigs { Phase = 1 },
            new WaitsOutStep { Then = new PutsDownGood { Good = Good.Plank } },
            Walking(),
            new Walks
            {
                Errand = new ToStorage(),
                Heading = new Heading { Value = 0 },
            },
            new Door { TimeLeft = 0 },
            new HandsOver
            {
                Load = null,
                Heading = new Heading { Value = 0 },
            },
            Cutting(),
            new WalksFree
            {
                Trip = new Trip
                {
                    Remaining = new Vector(0, 0),
                    Purpose = new BackToHut { Carrying = false },
                },
            },
            new SearchesHome(),
            new WaitsAtFlag
            {
                Flag = 0,
                Direction = 0,
                Approach = new Heading { Value = 0 }.Retried,
            },
        ];

        foreach (var activity in activities)
        {
            (source.Draw(Settler(jobs[job], activity))?.Image).Should().NotBeNull(because: activity.ToString());
        }
    }

    [TestMethod]
    public void ACarrierWaitingOffTheRoadDrawsTheWaitsFrameAndNotTheWalksFrame()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("waits.png", "2x2:2");
        folder.Entries["settler/carrier/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/carrier/waits"] = ContentFolder.Entry("waits.png", "0, 0");
        var source = folder.Load();

        var walks = source.Draw(Settler(new Carrier(), Walking()))!.Image!;
        var waits = source
            .Draw(
                Settler(
                    new Carrier(),
                    new WaitsAtFlag
                    {
                        Flag = 0,
                        Direction = 0,
                        Approach = new Heading { Value = 0 }.Retried,
                    }
                )
            )!
            .Image!;

        ((walks.Rgba[0], waits.Rgba[0])).Should().Be((1, 2));
    }

    [TestMethod]
    public void TheBoatmanDrawsHisOwnFrameOnLandInHisBoatLoadedAndWaiting()
    {
        using var folder = new ContentFolder();
        folder.Png("land.png", "2x2:1");
        folder.Png("rows.png", "2x2:2");
        folder.Png("loaded.png", "2x2:3");
        folder.Png("waits.png", "2x2:4");
        folder.Entries["settler/boatman/walks"] = ContentFolder.Entry("land.png", "0, 0");
        folder.Entries["settler/boatman/rows"] = ContentFolder.Entry("rows.png", "0, 0");
        folder.Entries["settler/boatman/rows-loaded"] = ContentFolder.Entry("loaded.png", "0, 0");
        folder.Entries["settler/boatman/waits"] = ContentFolder.Entry("waits.png", "0, 0");
        var source = folder.Load();
        var heading = new Heading { Value = 0 };
        var log = new Load { Good = TestCatalog.GoodOf(7), Destination = null };
        var ashore = new RowsToShore
        {
            Trip = new Trip
            {
                Remaining = new Vector(1, 0),
                Purpose = new Home(),
            },
        };
        var waiting = new WaitsAtFlag
        {
            Flag = 0,
            Direction = 0,
            Approach = heading.Retried,
        };

        int Frame(Activity activity, Good? carried = null) =>
            source.Draw(Settler(new Boatman(), activity, carried: carried))!.Image!.Rgba[0];

        var walks = new Walks
        {
            Errand = new ToStorage(),
            Heading = heading,
            Tries = 0,
        };
        Activity[] onLand = [walks, new HandsOver { Load = log, Heading = heading }];
        Activity[] rowing = [new WalksRoad { Load = null, Heading = heading }, new SeeksShore(), ashore];

        onLand.Select(activity => Frame(activity, TestCatalog.GoodOf(7))).Should().Equal(1, 1);
        rowing.Select(activity => Frame(activity)).Should().Equal(2, 2, 2);
        Frame(new WalksRoad { Load = log, Heading = heading }, log.Good).Should().Be(3);
        Frame(waiting).Should().Be(4);
    }

    // The content check of the set: the source refuses a manifest that lacks a key it draws.
    [TestMethod]
    [DataRow("settler/boatman/walks")]
    [DataRow("settler/boatman/rows")]
    [DataRow("settler/boatman/rows-loaded")]
    [DataRow("settler/boatman/waits")]
    public void ASetWithoutOneOfTheBoatmansFramesIsRefused(string key)
    {
        using var folder = new ContentFolder();
        folder.Entries.Remove(key);

        var load = () => folder.Load();

        load.Should().Throw<InvalidDataException>().WithMessage($"*{key}*");
    }

    [TestMethod]
    public void ASawmillerSawingDrawsTheCutsFrameAndOneWhoStepsOutWithAPlankTheCarriesFrame()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("carries.png", "2x2:2");
        folder.Png("cuts.png", "2x2:3");
        folder.Entries["settler/sawmiller/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/sawmiller/carries"] = ContentFolder.Entry("carries.png", "0, 0");
        folder.Entries["settler/sawmiller/cuts"] = ContentFolder.Entry("cuts.png", "0, 0");
        var source = folder.Load();

        var sawing = source.Draw(Settler(new Sawmiller(), new Saws { Sawing = true }))!.Image!;
        var carrying = source
            .Draw(Settler(new Sawmiller(), new WaitsOutStep { Then = new PutsDownGood { Good = Good.Plank } }))!
            .Image!;
        var walking = source
            .Draw(
                Settler(
                    new Sawmiller(),
                    new Walks
                    {
                        Errand = new ToStorage(),
                        Heading = new Heading { Value = 0 },
                    }
                )
            )!
            .Image!;

        ((sawing.Rgba[0], carrying.Rgba[0], walking.Rgba[0])).Should().Be((3, 2, 1));
    }

    [TestMethod]
    public void AMillerGrindingDrawsTheCutsFrameAndOneWhoStepsOutWithFlourTheCarriesFrame()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("carries.png", "2x2:2");
        folder.Png("cuts.png", "2x2:3");
        folder.Entries["settler/miller/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/miller/carries"] = ContentFolder.Entry("carries.png", "0, 0");
        folder.Entries["settler/miller/cuts"] = ContentFolder.Entry("cuts.png", "0, 0");
        var source = folder.Load();

        var grinding = source.Draw(Settler(new Miller(), new Grinds { Phase = 3 }))!.Image!;
        var carrying = source
            .Draw(Settler(new Miller(), new WaitsOutStep { Then = new PutsDownGood { Good = Good.Flour } }))!
            .Image!;

        ((grinding.Rgba[0], carrying.Rgba[0])).Should().Be((3, 2));
    }

    [TestMethod]
    public void ASmelterWorkerWorkingDrawsTheCutsFrame()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("carries.png", "2x2:2");
        folder.Png("cuts.png", "2x2:3");
        folder.Entries["settler/smelter-worker/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/smelter-worker/carries"] = ContentFolder.Entry("carries.png", "0, 0");
        folder.Entries["settler/smelter-worker/cuts"] = ContentFolder.Entry("cuts.png", "0, 0");
        var source = folder.Load();

        var working = source.Draw(Settler(new SmelterWorker(), new Smelts { Phase = 1, Remaining = 4 }))!.Image!;

        ((int)working.Rgba[0]).Should().Be(3);
    }

    [TestMethod]
    public void AToolmakerWorkingDrawsTheCutsFrame()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("carries.png", "2x2:2");
        folder.Png("cuts.png", "2x2:3");
        folder.Entries["settler/toolmaker/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/toolmaker/carries"] = ContentFolder.Entry("carries.png", "0, 0");
        folder.Entries["settler/toolmaker/cuts"] = ContentFolder.Entry("cuts.png", "0, 0");
        var source = folder.Load();

        var working = source.Draw(Settler(new Toolmaker(), new MakesTools { Stroke = 2 }))!.Image!;

        ((int)working.Rgba[0]).Should().Be(3);
    }

    [TestMethod]
    public void ABoatBuilderWorkingDrawsTheCutsFrame()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("carries.png", "2x2:2");
        folder.Png("cuts.png", "2x2:3");
        folder.Entries["settler/boat-builder/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/boat-builder/carries"] = ContentFolder.Entry("carries.png", "0, 0");
        folder.Entries["settler/boat-builder/cuts"] = ContentFolder.Entry("cuts.png", "0, 0");
        var source = folder.Load();

        var working = source.Draw(Settler(new BoatBuilder(), new MakesBoats { Stroke = 1 }))!.Image!;

        ((int)working.Rgba[0]).Should().Be(3);
    }

    [TestMethod]
    public void AWeaponsmithMakingWeaponsDrawsTheCutsFrame()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("carries.png", "2x2:2");
        folder.Png("cuts.png", "2x2:3");
        folder.Entries["settler/weaponsmith/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/weaponsmith/carries"] = ContentFolder.Entry("carries.png", "0, 0");
        folder.Entries["settler/weaponsmith/cuts"] = ContentFolder.Entry("cuts.png", "0, 0");
        var source = folder.Load();

        var working = source.Draw(Settler(new Weaponsmith(), new MakesWeapons { Stroke = 1 }))!.Image!;

        ((int)working.Rgba[0]).Should().Be(3);
    }

    [TestMethod]
    public void ABakerBakingDrawsTheCutsFrameAndOneWhoStepsOutWithBreadTheCarriesFrame()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("carries.png", "2x2:2");
        folder.Png("cuts.png", "2x2:3");
        folder.Entries["settler/baker/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/baker/carries"] = ContentFolder.Entry("carries.png", "0, 0");
        folder.Entries["settler/baker/cuts"] = ContentFolder.Entry("cuts.png", "0, 0");
        var source = folder.Load();

        var baking = source.Draw(Settler(new Baker(), new Bakes { Phase = 1 }))!.Image!;
        var carrying = source
            .Draw(Settler(new Baker(), new WaitsOutStep { Then = new PutsDownGood { Good = Good.Bread } }))!
            .Image!;

        ((baking.Rgba[0], carrying.Rgba[0])).Should().Be((3, 2));
    }

    [TestMethod]
    public void AButcherWorkingDrawsTheCutsFrameAndOneWhoStepsOutWithMeatTheCarriesFrame()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("carries.png", "2x2:2");
        folder.Png("cuts.png", "2x2:3");
        folder.Entries["settler/butcher/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/butcher/carries"] = ContentFolder.Entry("carries.png", "0, 0");
        folder.Entries["settler/butcher/cuts"] = ContentFolder.Entry("cuts.png", "0, 0");
        var source = folder.Load();

        var working = source.Draw(Settler(new Butcher(), new Butchers { Working = true }))!.Image!;
        var carrying = source
            .Draw(Settler(new Butcher(), new WaitsOutStep { Then = new PutsDownGood { Good = Good.Meat } }))!
            .Image!;

        ((working.Rgba[0], carrying.Rgba[0])).Should().Be((3, 2));
    }

    [TestMethod]
    public void APigFarmerWorkingDrawsTheCutsFrameAndOneWhoStepsOutWithAPigTheCarriesFrame()
    {
        using var folder = new ContentFolder();
        folder.Png("walks.png", "2x2:1");
        folder.Png("carries.png", "2x2:2");
        folder.Png("cuts.png", "2x2:3");
        folder.Entries["settler/pig-farmer/walks"] = ContentFolder.Entry("walks.png", "0, 0");
        folder.Entries["settler/pig-farmer/carries"] = ContentFolder.Entry("carries.png", "0, 0");
        folder.Entries["settler/pig-farmer/cuts"] = ContentFolder.Entry("cuts.png", "0, 0");
        var source = folder.Load();

        var working = source.Draw(Settler(new PigFarmer(), new TendsPigs { Phase = 3 }))!.Image!;
        var carrying = source
            .Draw(Settler(new PigFarmer(), new WaitsOutStep { Then = new PutsDownGood { Good = Good.Pig } }))!
            .Image!;

        ((working.Rgba[0], carrying.Rgba[0])).Should().Be((3, 2));
    }

    [TestMethod]
    [DataRow("settler/carrier/walks")]
    [DataRow("settler/woodcutter/cuts")]
    [DataRow("settler/fisher/waits")]
    public void ASettlerKeyTheManifestLacksIsRefusedByFileAndKey(string key)
    {
        using var folder = new ContentFolder();
        folder.Entries.Remove(key);

        Refuses(folder, "manifest.json", key);
    }

    [TestMethod]
    public void ThePlayerShowsAsItsColourOverTheMarkPixelsOfTheFigureAndNothingElse()
    {
        using var folder = new ContentFolder();
        folder.Png("marked.png", "2x1:mark");
        folder.Entries["settler/carrier/walks"] = ContentFolder.Entry("marked.png", "0, 0");
        var source = folder.Load();

        var first = source.Draw(Settler(new Carrier(), Walking(), player: 0))!.Image!;
        var second = source.Draw(Settler(new Carrier(), Walking(), player: 1))!.Image!;

        var (r, g, b) = OpenSettlersSource.PlayerColour(1);
        second.Rgba.Should().Equal([r, g, b, 255, 10, 20, 30, 255]);
        OpenSettlersSource.PlayerColour(1).Should().NotBe(OpenSettlersSource.PlayerColour(0));
        second.Rgba.Should().NotEqual(first.Rgba);
        first.Rgba[4..].Should().Equal([10, 20, 30, 255]);
    }

    // The rule is the doc comment of PlayerColours: a player takes the colour of its number modulo the number of colours.
    // Modulo is the mathematical one, so -1 takes the colour of 7 and -8, 8, and int.MinValue (a multiple of 8) the colour of 0.
    [TestMethod]
    [DataRow(-1, 7)]
    [DataRow(-8, 0)]
    [DataRow(-9, 7)]
    [DataRow(8, 0)]
    [DataRow(9, 1)]
    [DataRow(int.MinValue, 0)]
    [DataRow(int.MaxValue, 7)]
    public void APlayerNumberOutOfTheEightTakesTheColourOfItsNumberModuloEight(int player, int same)
    {
        OpenSettlersSource.PlayerColour(player).Should().Be(OpenSettlersSource.PlayerColour(same));
    }

    [TestMethod]
    public void ANegativePlayerIsDrawnInItsColour()
    {
        using var folder = new ContentFolder();
        folder.Png("marked.png", "2x1:mark");
        folder.Entries["settler/carrier/walks"] = ContentFolder.Entry("marked.png", "0, 0");
        var source = folder.Load();

        var image = source.Draw(Settler(new Carrier(), Walking(), player: -1))!.Image!;

        var (r, g, b) = OpenSettlersSource.PlayerColour(7);
        image.Rgba.Should().Equal([r, g, b, 255, 10, 20, 30, 255]);
    }

    [TestMethod]
    public void TheSameFrameAndPlayerAnswerOneImageInstance()
    {
        using var folder = new ContentFolder();
        folder.Png("marked.png", "2x1:mark");
        folder.Entries["settler/carrier/walks"] = ContentFolder.Entry("marked.png", "0, 0");
        var source = folder.Load();

        var one = source.Draw(Settler(new Carrier(), Walking(), frame: 3, player: 2))!.Image;
        var two = source
            .Draw(Settler(new Carrier(), Walking(new Heading { Value = 4 }), frame: 9, step: 12, player: 2))!
            .Image;
        var other = source.Draw(Settler(new Carrier(), Walking(), player: 3))!.Image;

        two.Should().BeSameAs(one);
        other.Should().NotBeSameAs(one);
    }

    [TestMethod]
    public void ThePlayersBeyondTheColoursTheSetHasShareTheirColours()
    {
        using var folder = new ContentFolder();
        folder.Png("marked.png", "2x1:mark");
        folder.Entries["settler/carrier/walks"] = ContentFolder.Entry("marked.png", "0, 0");
        var source = folder.Load();

        var low = source.Draw(Settler(new Carrier(), Walking(), player: 1))!.Image!;
        var high = source.Draw(Settler(new Carrier(), Walking(), player: 1 + OpenSettlersSource.PlayerColours))!.Image!;

        high.Rgba.Should().Equal(low.Rgba);
    }

    [TestMethod]
    public void TheObjectHeadroomIsTheTallestObjectBuildingOrGoodImage()
    {
        using var folder = new ContentFolder();
        folder.Png("tall.png", "3x40:5");
        folder.Entries["building/castle"] = ContentFolder.Entry("tall.png", "0, 0");

        folder.Load().ObjectHeadroom.Should().Be(40);
    }

    static void Refuses(ContentFolder folder, params string[] parts)
    {
        var e = FluentActions.Invoking(() => folder.Load()).Should().Throw<InvalidDataException>().Which;
        foreach (var part in parts)
        {
            e.Message.Should().Contain(part);
        }
    }

    [TestMethod]
    public void AMissingManifestIsRefusedByItsFileName()
    {
        using var folder = new ContentFolder();

        var e = FluentActions
            .Invoking(() => OpenSettlersSource.Load(folder.Root, new FakeDecoder()))
            .Should()
            .Throw<InvalidDataException>()
            .Which;

        e.Message.Should().Contain("manifest.json");
    }

    [TestMethod]
    public void AMalformedManifestIsRefusedByItsFileName()
    {
        using var folder = new ContentFolder();
        folder.Extra = "this is not json";

        Refuses(folder, "manifest.json", "not valid JSON");
    }

    [TestMethod]
    public void AManifestThatIsNotAnObjectIsRefusedByItsFileName()
    {
        using var folder = new ContentFolder();
        folder.Text(OpenSettlersSource.ManifestFile, "[1, 2]");

        var e = FluentActions
            .Invoking(() => OpenSettlersSource.Load(folder.Root, new FakeDecoder()))
            .Should()
            .Throw<InvalidDataException>()
            .Which;

        e.Message.Should().Contain("manifest.json");
    }

    [TestMethod]
    public void ATermWithNoImageEntryIsRefusedByFileAndKey()
    {
        using var folder = new ContentFolder();
        folder.Entries.Remove("terrain/9/lower");

        Refuses(folder, "manifest.json", "terrain/9/lower", "no image");
    }

    [TestMethod]
    public void AnEntryWithoutAnImagePathIsRefusedByFileAndKey()
    {
        using var folder = new ContentFolder();
        folder.Entries["road/south/0"] = """{ "anchor": [0, 0] }""";

        Refuses(folder, "manifest.json", "road/south/0", "no image");
    }

    [TestMethod]
    public void AMissingPngIsRefusedByFileKeyAndPath()
    {
        using var folder = new ContentFolder();
        folder.Entries["terrain/3/upper"] = ContentFolder.Entry("gone.png", "0, 0");

        Refuses(folder, "manifest.json", "terrain/3/upper", "gone.png", "missing");
    }

    [TestMethod]
    public void AnUndecodablePngIsRefusedByFileKeyAndPath()
    {
        using var folder = new ContentFolder();
        folder.Png("bad.png", "not an image");
        folder.Entries["road/east/0"] = ContentFolder.Entry("bad.png", "0, 0");

        Refuses(folder, "manifest.json", "road/east/0", "bad.png", "cannot be decoded");
    }

    [TestMethod]
    public void AnImageWithNoPixelIsRefusedAsUndecodable()
    {
        using var folder = new ContentFolder();
        folder.Png("none.png", "0x0:0");
        folder.Entries["road/east/0"] = ContentFolder.Entry("none.png", "0, 0");

        Refuses(folder, "road/east/0", "none.png", "cannot be decoded");
    }

    // A decoder whose images claim a size their pixels do not fill: 2 x 2 pixels, 15 bytes of RGBA.
    sealed class ShortDecoder : IImageDecoder
    {
        public DecodedImage? Decode(string path) =>
            new()
            {
                Width = 2,
                Height = 2,
                Rgba = new byte[15],
            };
    }

    [TestMethod]
    public void AnImageWhoseRgbaLengthIsNotFourBytesAPixelIsRefusedAsUndecodable()
    {
        using var folder = new ContentFolder();
        folder.Load();

        var e = FluentActions
            .Invoking(() => OpenSettlersSource.Load(folder.Root, new ShortDecoder()))
            .Should()
            .Throw<InvalidDataException>()
            .Which;

        e.Message.Should().Contain("manifest.json");
        e.Message.Should().Contain("a.png");
        e.Message.Should().Contain("cannot be decoded");
    }

    [TestMethod]
    [DataRow("5")]
    [DataRow("null")]
    [DataRow("[\"a.png\"]")]
    [DataRow("\"\"")]
    public void AnImageValueThatIsNoStringIsRefusedByFileAndKey(string image)
    {
        using var folder = new ContentFolder();
        folder.Entries["road/south/0"] = $$"""{ "image": {{image}}, "anchor": [0, 0] }""";

        Refuses(folder, "manifest.json", "road/south/0", "no image");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("1")]
    [DataRow("1, 2, 3")]
    [DataRow("1.5, 2")]
    [DataRow("\"a\", 2")]
    [DataRow("1, null")]
    public void AnAnchorOfNotTwoIntegersIsRefusedByFileAndKey(string anchor)
    {
        using var folder = new ContentFolder();
        folder.Entries["terrain/2/upper"] = ContentFolder.Entry("a.png", anchor);

        Refuses(folder, "manifest.json", "terrain/2/upper", "anchor");
    }

    [TestMethod]
    public void AMissingAnchorIsRefusedByFileAndKey()
    {
        using var folder = new ContentFolder();
        folder.Entries["terrain/2/upper"] = """{ "image": "a.png" }""";

        Refuses(folder, "manifest.json", "terrain/2/upper", "anchor");
    }

    [TestMethod]
    public void AnAnchorThatIsNotAnArrayIsRefusedByFileAndKey()
    {
        using var folder = new ContentFolder();
        folder.Entries["terrain/2/upper"] = """{ "image": "a.png", "anchor": "0,0" }""";

        Refuses(folder, "manifest.json", "terrain/2/upper", "anchor");
    }

    [TestMethod]
    public void ADuplicateKeyIsRefusedByFileAndKey()
    {
        using var folder = new ContentFolder();
        folder.Extra = "\"road/east/0\": " + ContentFolder.Entry("a.png", "0, 0");

        Refuses(folder, "manifest.json", "road/east/0", "duplicate");
    }

    [TestMethod]
    [DataRow("/etc/passwd.png")]
    [DataRow("\\\\\\\\server\\\\share\\\\a.png")]
    [DataRow("C:\\\\a.png")]
    [DataRow("../a.png")]
    [DataRow("sub/../../a.png")]
    [DataRow("sub\\\\..\\\\a.png")]
    public void APathOutsideTheSetIsRefusedByFileAndKey(string path)
    {
        using var folder = new ContentFolder();
        folder.Entries["terrain/6/lower"] = ContentFolder.Entry(path, "0, 0");

        Refuses(folder, "manifest.json", "terrain/6/lower", "outside the content set");
    }

    // Reads the size of a PNG from its header; the pixels are a stand-in, since only Godot decodes them.
    sealed class HeaderDecoder : IImageDecoder
    {
        public DecodedImage? Decode(string path)
        {
            var bytes = File.ReadAllBytes(path);
            if (
                bytes.Length < 24
                || !bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })
            )
            {
                return null;
            }

            var width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
            var height = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));

            return new DecodedImage
            {
                Width = width,
                Height = height,
                Rgba = new byte[width * height * 4],
            };
        }
    }

    static string RepoPath(string relative)
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "tools", "play-run.sh")))
        {
            dir = Path.GetDirectoryName(dir) ?? throw new InvalidOperationException("tools/play-run.sh not found");
        }

        return Path.Combine(dir, relative);
    }

    [TestMethod]
    public void TheCheckedInContentSetLoadsAndDrawsEveryTerrainCodeAndRoadDirection()
    {
        var source = OpenSettlersSource.Load(RepoPath("content/basic"), new HeaderDecoder());

        for (var code = 0; code < OpenSettlersSource.TerrainCodes; code++)
        {
            (((int, int))((source.Draw(Triangle(code, true))!.Width, source.Draw(Triangle(code, true))!.Height)))
                .Should()
                .Be((48, 144));
            source.Draw(Triangle(code, false))!.OffsetY.Should().Be(-20);
        }

        foreach (var direction in Enum.GetValues<RoadDirection>())
        {
            source
                .Draw(
                    new RoadStrip
                    {
                        X = 0,
                        Y = 0,
                        Direction = direction,
                        Difference = 0,
                        Slope = 0,
                        Ground = new Terrain { Code = 5 },
                    }
                )
                .Should()
                .NotBeNull();
        }
    }

    [TestMethod]
    public void TheCheckedInContentSetDrawsEveryObjectCodeFlagGoodAndBuildingTheGameCanName()
    {
        var source = OpenSettlersSource.Load(RepoPath("content/basic"), new HeaderDecoder());

        (
            source
                .Draw(
                    new MapObjectDraw
                    {
                        Row = 0,
                        X = 0,
                        Y = 0,
                        Object = MapObject.Flag,
                        Step = 0,
                    }
                )
                ?.Image
        ).Should().NotBeNull();
        for (var code = MapObject.FirstTreeCode; code < 128; code++)
        {
            (
                source
                    .Draw(
                        new MapObjectDraw
                        {
                            Row = 0,
                            X = 0,
                            Y = 0,
                            Object = new MapObject { Code = (byte)code },
                            Step = 0,
                        }
                    )
                    ?.Image
            ).Should().NotBeNull(because: $"{code}");
        }

        foreach (var name in StandInRulesReader.GoodNames)
        {
            (source.Draw(AtFlag(new Good { Name = name }))?.Image).Should().NotBeNull(because: $"good {name}");
        }

        source.Draw(AtFlag(Good.None)).Should().BeNull(because: "the set holds no image for no good");

        (
            source
                .Draw(
                    new BuildingDraw
                    {
                        Row = 0,
                        X = 0,
                        Y = 0,
                        Type = BuildingType.Castle,
                    }
                )
                ?.Image
        ).Should().NotBeNull();
        foreach (var type in Placed)
        {
            (
                source
                    .Draw(
                        new BuildingDraw
                        {
                            Row = 0,
                            X = 0,
                            Y = 0,
                            Type = type,
                        }
                    )
                    ?.Image
            ).Should().NotBeNull(because: $"finished {type}");
            (
                source
                    .Draw(
                        new BuildingDraw
                        {
                            Row = 0,
                            X = 0,
                            Y = 0,
                            Type = type,
                            SiteProgress = 0,
                        }
                    )
                    ?.Image
            ).Should().NotBeNull(because: $"site of {type}, progress 0");
            (
                source
                    .Draw(
                        new BuildingDraw
                        {
                            Row = 0,
                            X = 0,
                            Y = 0,
                            Type = type,
                            SiteProgress = 1,
                        }
                    )
                    ?.Image
            ).Should().NotBeNull(because: $"site of {type}, progress 1");
        }
    }

    [TestMethod]
    public void TheCheckedInContentSetHoldsTheGdignoreThatKeepsGodotFromImportingIt()
    {
        File.Exists(RepoPath("content/basic/.gdignore")).Should().BeTrue();
    }

    [TestMethod]
    public void APathInASubfolderIsRead()
    {
        using var folder = new ContentFolder();
        folder.Png("terrain/deep.png", "7x1:3");
        folder.Entries["terrain/6/lower"] = ContentFolder.Entry("terrain/deep.png", "0, 0");

        folder.Load().Draw(Triangle(6, false))!.Width.Should().Be(7);
    }
}
