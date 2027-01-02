using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.Drawing;

[TestClass]
public sealed class ObjectQuadsTests
{
    static readonly ObjectImage Flag = new()
    {
        Width = 3,
        Height = 1,
        OffsetX = -1,
        OffsetY = -2,
        Rgba = new byte[12],
    };
    static readonly ObjectImage FlagShadow = new()
    {
        Width = 4,
        Height = 2,
        OffsetX = 1,
        OffsetY = -1,
        Rgba = new byte[32],
    };
    static readonly ObjectImage GoodImage = new()
    {
        Width = 2,
        Height = 2,
        OffsetX = 3,
        OffsetY = 1,
        Rgba = new byte[16],
    };

    // A source that draws a flag with a shadow, a woodcutter's hut with no shadow, every good as one image, a ripple on
    // even tiles only, and nothing else.
    sealed class FakeSource : IGraphicsSource
    {
        public ObjectImage? Draw(TerrainTriangle triangle) => null;

        public ObjectImage? Draw(RoadStrip strip) => null;

        public ObjectImage? Draw(BorderPost post) => null;

        public ObjectImage? Draw(BuildMarker marker) => null;

        public IReadOnlyList<Flame> Flames(BuildingType type, bool earlySite) => [];

        public ObjectImage? Draw(FlameDraw flame) => null;

        public ObjectImage? Draw(DistanceMarkDraw mark) => null;

        public ObjectImage? Draw(BoatDraw boat) => null;

        public ObjectImage? Draw(AttackCrossDraw cross) => null;

        public ObjectImage? Draw(RoadMarker marker) => null;

        public ObjectDrawing? Draw(MapObjectDraw draw) =>
            draw.Object == MapObject.Flag ? new ObjectDrawing { Image = Flag, Shadow = FlagShadow } : null;

        public ObjectDrawing? Draw(BuildingDraw draw) =>
            draw.Type == BuildingType.Woodcutter ? new ObjectDrawing { Image = Flag, Shadow = null } : null;

        public ObjectDrawing? Draw(GoodAtFlag draw) => new ObjectDrawing { Image = GoodImage, Shadow = null };

        // A settler's figure has a shadow, its overlay none, and its second figure no image.
        public ObjectDrawing? Draw(SettlerDraw draw) =>
            draw.Part switch
            {
                SettlerPart.Figure => new ObjectDrawing { Image = Flag, Shadow = FlagShadow },
                SettlerPart.Overlay => new ObjectDrawing { Image = GoodImage, Shadow = null },
                _ => null,
            };

        public RippleImage? Draw(WaterRipple ripple) =>
            ripple.Tile % 2 == 0 ? new RippleImage { Image = Flag, Surface = [1, 2, 3, 255] } : null;

        public int ObjectHeadroom => 2;
    }

    static MapObjectDraw FlagAt(int row, int x, int y) =>
        new()
        {
            Row = row,
            X = x,
            Y = y,
            Object = MapObject.Flag,
            Step = 0,
        };

    [TestMethod]
    public void AQuadHangsFromTheDrawPositionByTheImagesOffsets()
    {
        var quad = ObjectQuads.Flat([FlagAt(0, 100, 50)], new FakeSource(), new ImageLayers())[1];

        quad.X.Should().Be(99);
        quad.Y.Should().Be(48);
        quad.Width.Should().Be(3);
        quad.Height.Should().Be(1);
    }

    [TestMethod]
    public void AShadowIsDrawnRightBeforeItsImageFromItsOwnOffsets()
    {
        var layers = new ImageLayers();

        var quads = ObjectQuads.Flat([FlagAt(0, 100, 50), FlagAt(0, 200, 50)], new FakeSource(), layers);

        layers.Images.Should().Equal([FlagShadow, Flag]);
        quads
            .Should()
            .Equal([
                new ObjectQuad
                {
                    X = 101,
                    Y = 49,
                    Width = 4,
                    Height = 2,
                    Place = layers.Of(FlagShadow),
                },
                new ObjectQuad
                {
                    X = 99,
                    Y = 48,
                    Width = 3,
                    Height = 1,
                    Place = layers.Of(Flag),
                },
                new ObjectQuad
                {
                    X = 201,
                    Y = 49,
                    Width = 4,
                    Height = 2,
                    Place = layers.Of(FlagShadow),
                },
                new ObjectQuad
                {
                    X = 199,
                    Y = 48,
                    Width = 3,
                    Height = 1,
                    Place = layers.Of(Flag),
                },
            ]);
    }

    [TestMethod]
    public void ATermTheSourceDrawsNothingForLeavesNoQuadAndNoPlace()
    {
        var layers = new ImageLayers();
        var terms = new ObjectTerm[]
        {
            new MapObjectDraw
            {
                Row = 0,
                X = 100,
                Y = 50,
                Object = new MapObject { Code = 40 },
                Step = 0,
            },
        };

        ObjectQuads.Flat(terms, new FakeSource(), layers).Should().BeEmpty();
        layers.Images.Should().BeEmpty();
    }

    [TestMethod]
    public void AnImageWithNoPixelLeavesNoQuad()
    {
        var empty = new ObjectDrawing
        {
            Image = new ObjectImage
            {
                Width = 0,
                Height = 0,
                OffsetX = 0,
                OffsetY = 0,
                Rgba = [],
            },
            Shadow = null,
        };
        var layers = new ImageLayers();

        var quads = ObjectQuads.Flat(
            [
                new GoodAtFlag
                {
                    Row = 0,
                    X = 1,
                    Y = 1,
                    Good = Domain.Goods.Good.Log,
                },
            ],
            new EmptySource(empty),
            layers
        );

        quads.Should().BeEmpty();
        layers.Images.Should().BeEmpty();
    }

    sealed class EmptySource(ObjectDrawing answer) : IGraphicsSource
    {
        public ObjectImage? Draw(TerrainTriangle triangle) => null;

        public ObjectImage? Draw(RoadStrip strip) => null;

        public ObjectImage? Draw(BorderPost post) => null;

        public ObjectImage? Draw(BuildMarker marker) => null;

        public IReadOnlyList<Flame> Flames(BuildingType type, bool earlySite) => [];

        public ObjectImage? Draw(FlameDraw flame) => null;

        public ObjectImage? Draw(DistanceMarkDraw mark) => null;

        public ObjectImage? Draw(BoatDraw boat) => null;

        public ObjectImage? Draw(AttackCrossDraw cross) => null;

        public ObjectImage? Draw(RoadMarker marker) => null;

        public ObjectDrawing? Draw(MapObjectDraw draw) => answer;

        public ObjectDrawing? Draw(BuildingDraw draw) => answer;

        public ObjectDrawing? Draw(GoodAtFlag draw) => answer;

        public ObjectDrawing? Draw(SettlerDraw draw) => answer;

        public RippleImage? Draw(WaterRipple ripple) => null;

        public int ObjectHeadroom => 0;
    }

    [TestMethod]
    public void TheTermsOfARowKeepTheOrderTheyAreGiven()
    {
        var terms = new ObjectTerm[]
        {
            new GoodAtFlag
            {
                Row = 0,
                X = 10,
                Y = 10,
                Good = Domain.Goods.Good.Log,
            },
            FlagAt(0, 100, 50),
            new GoodAtFlag
            {
                Row = 0,
                X = 20,
                Y = 10,
                Good = Domain.Goods.Good.Log,
            },
        };

        var quads = ObjectQuads.Painted(terms, [], new FakeSource(), new ImageLayers());

        quads.Select(q => q.X).Should().Equal([13, 101, 99, 23]);
    }

    [TestMethod]
    public void RipplesTheSourceDrawsGetQuadsAndTheSurfaceTheyShowOver()
    {
        var layers = new ImageLayers();

        var (quads, surface) = ObjectQuads.Ripples(
            [
                new WaterRipple
                {
                    Row = 0,
                    X = 100,
                    Y = 50,
                    Tile = 0,
                    Step = 0,
                },
                new WaterRipple
                {
                    Row = 0,
                    X = 132,
                    Y = 50,
                    Tile = 1,
                    Step = 0,
                },
                new WaterRipple
                {
                    Row = 1,
                    X = 100,
                    Y = 70,
                    Tile = 2,
                    Step = 0,
                },
            ],
            new FakeSource(),
            layers
        );

        quads
            .Should()
            .Equal([
                new ObjectQuad
                {
                    X = 99,
                    Y = 48,
                    Width = 3,
                    Height = 1,
                    Place = layers.Of(Flag),
                },
                new ObjectQuad
                {
                    X = 99,
                    Y = 68,
                    Width = 3,
                    Height = 1,
                    Place = layers.Of(Flag),
                },
            ]);
        surface.Should().Equal([1, 2, 3, 255]);
        layers.Images.Should().HaveCount(1);
    }

    static SettlerDraw SettlerAt(SettlerPart part, int row, int x, int y) =>
        new()
        {
            Row = row,
            X = x,
            Y = y,
            Part = part,
            Job = new Carrier(),
            Activity = new WalksRoad
            {
                Load = null,
                Heading = new Heading { Value = 0 },
            },
            Heading = null,
            Frame = 7,
            Step = 0,
            Player = 0,
            Carried = Good.None,
        };

    // The settlers are one list in the order the terms come: a settler's shadow right before its figure, then its overlay,
    // and a part the source has no image for leaves no quad.
    [TestMethod]
    public void TheSettlersTermsFormOneListInTheOrderTheyComeWithTheShadowBeforeTheFigure()
    {
        var layers = new ImageLayers();

        var quads = ObjectQuads.Flat(
            [
                SettlerAt(SettlerPart.Figure, 30, 100, 50),
                SettlerAt(SettlerPart.Overlay, 30, 100, 50),
                SettlerAt(SettlerPart.SecondFigure, 30, 100, 50),
                SettlerAt(SettlerPart.Figure, 90, 200, 400),
            ],
            new FakeSource(),
            layers
        );

        quads
            .Should()
            .Equal([
                new ObjectQuad
                {
                    X = 101,
                    Y = 49,
                    Width = 4,
                    Height = 2,
                    Place = layers.Of(FlagShadow),
                },
                new ObjectQuad
                {
                    X = 99,
                    Y = 48,
                    Width = 3,
                    Height = 1,
                    Place = layers.Of(Flag),
                },
                new ObjectQuad
                {
                    X = 103,
                    Y = 51,
                    Width = 2,
                    Height = 2,
                    Place = layers.Of(GoodImage),
                },
                new ObjectQuad
                {
                    X = 201,
                    Y = 399,
                    Width = 4,
                    Height = 2,
                    Place = layers.Of(FlagShadow),
                },
                new ObjectQuad
                {
                    X = 199,
                    Y = 398,
                    Width = 3,
                    Height = 1,
                    Place = layers.Of(Flag),
                },
            ]);
    }

    [TestMethod]
    public void NoSettlerTermsGiveNoQuadAndNoPlace()
    {
        var layers = new ImageLayers();

        var quads = ObjectQuads.Flat([SettlerAt(SettlerPart.SecondFigure, 0, 0, 0)], new FakeSource(), layers);

        quads.Should().BeEmpty();
        layers.Images.Should().BeEmpty();
    }

    [TestMethod]
    public void NoRippleDrawnMeansNoQuadNoSurfaceAndNoPlace()
    {
        var layers = new ImageLayers();

        var (quads, surface) = ObjectQuads.Ripples(
            [
                new WaterRipple
                {
                    Row = 0,
                    X = 100,
                    Y = 50,
                    Tile = 1,
                    Step = 0,
                },
            ],
            new FakeSource(),
            layers
        );

        quads.Should().BeEmpty();
        surface.Should().BeNull();
        layers.Images.Should().BeEmpty();
    }

    static BuildingDraw HutAt(int row, int x) =>
        new()
        {
            Row = row,
            X = x,
            Y = 20 * row,
            Type = BuildingType.Woodcutter,
        };

    static List<int> Painted(ObjectTerm[] objects, SettlerDraw[] settlers) =>
        [.. ObjectQuads.Painted(objects, settlers, new FakeSource(), new ImageLayers()).Select(quad => quad.X)];

    // 0x44d3ae draws each row's objects and then the row's settlers, from the top row down: a settler a row above a
    // building is painted over by it, and a settler in the building's row paints over it.
    [TestMethod]
    public void ARowsObjectsPaintBeforeItsSettlersAndAfterTheSettlersOfTheRowAbove() =>
        Painted(
                [HutAt(5, 132), HutAt(5, 164), HutAt(9, 10)],
                [
                    SettlerAt(SettlerPart.Overlay, 4, 300, 80),
                    SettlerAt(SettlerPart.Overlay, 5, 400, 100),
                    SettlerAt(SettlerPart.Overlay, 12, 500, 240),
                ]
            )
            .Should()
            .Equal([303, 131, 163, 403, 9, 503]);

    // A frame that moves a settler's record up a row (0x43f402) can put a settler of row 0 in row -1.
    [TestMethod]
    public void ASettlerMovedAboveTheTopRowPaintsBeforeTheTopRowsObjects() =>
        Painted([HutAt(0, 10)], [SettlerAt(SettlerPart.Overlay, -1, 300, 0)]).Should().Equal([303, 9]);

    // The view draws the objects and the settlers as one mesh, which samples one texture.
    [TestMethod]
    public void TheObjectsAndTheSettlersTakeTheirPlacesFromTheSameLayers()
    {
        var layers = new ImageLayers();

        ObjectQuads.Painted(
            [FlagAt(0, 100, 50)],
            [SettlerAt(SettlerPart.Overlay, 0, 300, 50)],
            new FakeSource(),
            layers
        );

        layers.Images.Should().Equal([FlagShadow, Flag, GoodImage]);
    }
}
