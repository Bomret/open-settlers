using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.Drawing;

[TestClass]
public sealed class TerrainQuadsTests
{
    // A source that draws a 30 x 10 image hung 13 left of and 2 above its anchor for each terrain code except 99, draws a
    // road strip of difference 0 only, and draws every border post.
    sealed class FakeSource : IGraphicsSource
    {
        readonly Dictionary<int, ObjectImage> _images = [];

        public ObjectImage? Draw(TerrainTriangle triangle) =>
            triangle.Terrain.Code == 99 ? null
            : _images.TryGetValue(triangle.Terrain.Code, out var image) ? image
            : _images[triangle.Terrain.Code] = new ObjectImage
            {
                Width = 30,
                Height = 10,
                OffsetX = -13,
                OffsetY = -2,
                Rgba = new byte[30 * 10 * 4],
            };

        public ObjectImage? Draw(BuildMarker marker) => null;

        public IReadOnlyList<Flame> Flames(BuildingType type, bool earlySite) => [];

        public ObjectImage? Draw(FlameDraw flame) => null;

        public ObjectImage? Draw(DistanceMarkDraw mark) => null;

        public ObjectImage? Draw(BoatDraw boat) => null;

        public ObjectImage? Draw(AttackCrossDraw cross) => null;

        public ObjectImage? Draw(RoadMarker marker) => null;

        public ObjectImage? Draw(RoadStrip strip) =>
            strip.Difference == 0
                ? new ObjectImage
                {
                    Width = 8,
                    Height = 5,
                    OffsetX = 1,
                    OffsetY = -3,
                    Rgba = new byte[8 * 5 * 4],
                }
                : null;

        // Every border post draws one 6 x 7 image hung 2 left of and 7 above its anchor.
        readonly ObjectImage _post = new()
        {
            Width = 6,
            Height = 7,
            OffsetX = -2,
            OffsetY = -7,
            Rgba = new byte[6 * 7 * 4],
        };

        public ObjectImage? Draw(BorderPost post) => _post;

        public ObjectDrawing? Draw(MapObjectDraw draw) => null;

        public ObjectDrawing? Draw(BuildingDraw draw) => null;

        public ObjectDrawing? Draw(GoodAtFlag draw) => null;

        public ObjectDrawing? Draw(SettlerDraw draw) => null;

        public RippleImage? Draw(WaterRipple ripple) => null;

        public int ObjectHeadroom => 0;
    }

    static TerrainTriangle Triangle(int row, int code = 5, int x = 100, int y = 50) =>
        new()
        {
            Column = 0,
            Row = row,
            Upper = true,
            Terrain = new Domain.World.Terrain { Code = code },
            Apex = 5,
            Left = 5,
            Right = 5,
            X = x,
            Y = y,
        };

    static List<ObjectQuad> Quads(IReadOnlyList<TerrainTriangle> triangles, ImageLayers? layers = null) =>
        TerrainQuads.Of(triangles, new FakeSource(), layers ?? new ImageLayers());

    [TestMethod]
    public void TheQuadHangsFromItsAnchorByTheImagesOffset()
    {
        var quad = Quads([Triangle(0)])[0];

        quad.X.Should().Be(100 - 13);
        quad.Y.Should().Be(50 - 2);
        quad.Width.Should().Be(30);
        quad.Height.Should().Be(10);
    }

    [TestMethod]
    public void TrianglesWithTheSameImageShareAPlaceInTheOrderOfTheTriangles()
    {
        var layers = new ImageLayers();

        var quads = Quads([Triangle(0, 6), Triangle(0, 7), Triangle(1, 6)], layers);

        var places = layers.Images.Select(layers.Of).ToArray();
        places.Should().HaveCount(2).And.OnlyHaveUniqueItems();
        quads.Select(q => q.Place).Should().Equal([places[0], places[1], places[0]]);
    }

    [TestMethod]
    public void ATriangleTheSourceDrawsNothingForLeavesNoQuad()
    {
        var layers = new ImageLayers();

        var quads = Quads([Triangle(0, 99), Triangle(0, 6)], layers);

        quads.Should().HaveCount(1);
        layers.Images.Should().HaveCount(1);
    }

    [TestMethod]
    public void AStripHangsFromItsAnchorByTheImagesOffsetAndSharesTheLayersOfTheTerrain()
    {
        var layers = new ImageLayers();
        Quads([Triangle(0)], layers);
        var map = new Map(MapSize.Offered[0]);
        map.At(10, 10).Roads = RoadSet.Of(0);
        // A road the archive has no strip for: a height difference of 5.
        map.At(20, 10).Roads = RoadSet.Of(0);
        map.At(20, 10).Height = 5;

        var quads = TerrainQuads.Edges(map, new FakeSource(), layers);

        var strip = RoadDraws.Strip(map, 10, 10, RoadDirection.East);
        quads.Should().HaveCount(1);
        layers.Images.Should().HaveCount(2);
        quads[0]
            .Should()
            .Be(
                new ObjectQuad
                {
                    X = strip.X + 1,
                    Y = strip.Y - 3,
                    Width = 8,
                    Height = 5,
                    Place = layers.Of(layers.Images[1]),
                }
            );
    }

    [TestMethod]
    public void TheRoadPassWalksTheHalfColumnsWestToEastEachZigzagBeforeItsEastEdges()
    {
        var map = new Map(MapSize.Offered[0]);
        map.At(10, 10).Owner = Owner.Player(0);

        var posts = EdgeTerms.Posts(map).Select(post => (post.Column, post.Row, post.Direction));

        // The node 10,10 lies on the half-column 2 * 10 - 10 = 10. The east edge of 9,10 (half-column 8); the zigzag
        // east of half-column 9, down the rows: south-east of 9,9, south of 10,10; the zigzag east of half-column 10:
        // south of 10,9, south-east of 10,10; the east edge of 10,10.
        posts
            .ToArray()
            .Should()
            .Equal([
                (9, 10, RoadDirection.East),
                (9, 9, RoadDirection.SouthEast),
                (10, 10, RoadDirection.South),
                (10, 9, RoadDirection.South),
                (10, 10, RoadDirection.SouthEast),
                (10, 10, RoadDirection.East),
            ]);
    }

    [TestMethod]
    public void OnTheLargestMapTheRoadPassHandsEachEdgeOnce()
    {
        var map = OwnersDifferOnEveryEdge();
        var (width, height) = (map.Size.Width, map.Size.Height);

        var edges = EdgeTerms.Posts(map).Select(post => (post.Column, post.Row, post.Direction)).ToList();

        edges.Distinct().Should().HaveCount(3 * width * height);
        edges.Should().HaveCount(3 * width * height);
    }

    [TestMethod]
    public void OnTheLargestMapFullOfRoadsTheRoadPassHandsAStripForEveryEdge()
    {
        // Every edge would carry a post; the road bits take each one's place.
        var map = OwnersDifferOnEveryEdge();
        for (var index = 0; index < map.Count; index++)
        {
            map.At(index).Roads = RoadSet.Of(0).With(1).With(2);
        }

        var terms = EdgeTerms.Of(map);

        terms.OfType<RoadStrip>().Should().HaveCount(3 * map.Size.Width * map.Size.Height);
        terms.OfType<RoadStrip>().Should().HaveCount(terms.Count);
    }

    // The largest offered map with owners 0 to 3 by column plus twice the row: the east, south-east, and south neighbors
    // differ by 1, 3, and 2, and the pattern repeats across both seams, so the owners differ on every edge.
    static Map OwnersDifferOnEveryEdge()
    {
        var map = new Map(MapSize.Offered[^1]);
        for (var row = 0; row < map.Size.Height; row++)
        {
            for (var column = 0; column < map.Size.Width; column++)
            {
                map.At(column, row).Owner = Owner.Player((column + 2 * row) % 4);
            }
        }

        return map;
    }

    [TestMethod]
    public void TheRoadPassDrawsEachEdgeAsAStripOrAPostInTheOneWalk()
    {
        var map = new Map(MapSize.Offered[0]);
        map.At(10, 10).Roads = RoadSet.Of(0);
        // The south neighbor is a player's: the node's east edge is a road, its south edge a border.
        map.At(10, 11).Owner = Owner.Player(0);

        var quads = TerrainQuads.Edges(map, new FakeSource(), new ImageLayers());

        // The east edge of 9,11; the zigzag east of half-column 8: 9,10 south-east, 10,11 south; the zigzag east of
        // half-column 9: 10,10 south, 10,11 south-east; the east edge of 10,11; the east strip of 10,10 (half-column 10).
        quads.Select(quad => quad.Width).ToArray().Should().Equal([6, 6, 6, 6, 6, 6, 8]);
        var post = BorderDraws.Post(map, 10, 10, RoadDirection.South)!.Value;
        quads[3].X.Should().Be(post.X - 2);
        quads[3].Y.Should().Be(post.Y - 7);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheBandsOfAMapGiveEveryTriangleOnceInThePaintingOrder()
    {
        var map = MapViewState.Open(TestProgram.Tables(), "1234567812345678", 1).Map;
        map.Should().NotBeNull();

        var bands = Enumerable
            .Range(0, map.Size.Height / TerrainBands.Rows)
            .SelectMany(band => TerrainTriangles.Of(map, band * TerrainBands.Rows, TerrainBands.Rows));

        bands.Should().Equal(TerrainTriangles.Of(map));
    }
}
