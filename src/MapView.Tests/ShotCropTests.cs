using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class ShotCropTests
{
    const double ViewWidth = 800;
    const double ViewHeight = 600;
    const double OriginX = 0;
    const double OriginY = 40;

    // A map generated in code from made-up rule tables (no install). The crop geometry reads only the map's size and
    // heights, which the seed gives.
    static Map? _map;

    static Map Map => _map ??= MapViewState.Open(MadeProgram.Made(), "1234567812345678", 1).Map!;

    static string? Box(
        (double X, double Y) camera,
        double scale,
        int column,
        int row,
        int radius,
        int headroom,
        out CropBox box
    ) =>
        ShotCrop.Box(
            Map,
            camera.X,
            camera.Y,
            scale,
            ViewWidth,
            ViewHeight,
            OriginX,
            OriginY,
            column,
            row,
            radius,
            headroom,
            out box
        );

    static (double X, double Y) Aimed((double X, double Y) camera, double scale, int column, int row)
    {
        var problem = MapPicking.Aim(
            Map,
            camera.X,
            camera.Y,
            scale,
            ViewWidth,
            ViewHeight,
            OriginY,
            column,
            row,
            out var x,
            out var y
        );
        problem.Should().BeNull();

        return (x, y);
    }

    static int Height(int column, int row)
    {
        var width = Map.Size.Width;
        var rows = Map.Size.Height;
        var c = ((column % width) + width) % width;
        var r = ((row % rows) + rows) % rows;

        return Map.At(c, r).Height * TerrainTriangles.HeightStep;
    }

    [TestMethod]
    public void ATileUnderAFlagsBoxIsCropped()
    {
        // The flag at (27,9), raised 8 units, reaches over the drawn point of (26,7). The crop aims with no flag box.
        var map = new Map(MapSize.Offered[0]);
        map.At(27, 9).Object = MapObject.Flag;
        map.At(27, 9).Height = 8;
        var camera = Camera.NodePosition(27, 8);

        var problem = ShotCrop.Box(
            map,
            camera.X,
            camera.Y,
            1,
            ViewWidth,
            ViewHeight,
            OriginX,
            OriginY,
            26,
            7,
            1,
            0,
            out _
        );

        problem.Should().BeNull();
    }

    [TestMethod]
    public void ARadiusOfZeroFramesTheAimedTileAlone()
    {
        var camera = (300.0, 200.0);
        var problem = Box(camera, 2, 10, 10, 0, 0, out var box);

        problem.Should().BeNull();
        var (x, y) = Aimed(camera, 2, 10, 10);
        box.Should()
            .Be(
                new CropBox
                {
                    X = (int)Math.Floor(x - 16 * 2 + OriginX),
                    Y = (int)Math.Floor(y - 10 * 2 + OriginY),
                    Width = (int)Math.Ceiling(x + 16 * 2 + OriginX) - (int)Math.Floor(x - 16 * 2 + OriginX),
                    Height = (int)Math.Ceiling(y + 10 * 2 + OriginY) - (int)Math.Floor(y - 10 * 2 + OriginY),
                }
            );
    }

    [TestMethod]
    public void TheBoxCoversEveryTileWithinTheRadiusAndTheHeadroomAbove()
    {
        var camera = (300.0, 200.0);
        const double Scale = 1.5;
        const int Headroom = 50;
        var problem = Box(camera, Scale, 10, 10, 1, Headroom, out var box);

        problem.Should().BeNull();
        var (x, y) = Aimed(camera, Scale, 10, 10);
        // The aimed tile's drawn point less its own lift and position: the screen point of the copy's origin.
        var aimHeight = Height(10, 10);
        var (nx, ny) = Camera.NodePosition(10, 10);
        (int, int)[] ring = [(0, 0), (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1)];
        foreach (var (dc, dr) in ring)
        {
            var (px, py) = Camera.NodePosition(10 + dc, 10 + dr);
            var sx = x + (px - nx) * Scale + OriginX;
            var sy = y + (py - Height(10 + dc, 10 + dr) - (ny - aimHeight)) * Scale + OriginY;
            (sx >= box.X && sx <= box.X + box.Width).Should().BeTrue(because: $"x of {dc},{dr}");
            (sy >= box.Y && sy <= box.Y + box.Height).Should().BeTrue(because: $"y of {dc},{dr}");
        }

        // Two steps away is not in a radius of 1: (2, 0) lies beyond the box east.
        var (fx, _) = Camera.NodePosition(12, 10);
        (x + (fx - nx) * Scale + OriginX > box.X + box.Width).Should().BeTrue();
        (box.Y <= y + OriginY - (10 + Headroom) * Scale).Should().BeTrue();
    }

    [TestMethod]
    public void ATileAtTheSeamTakesItsRingFromTheSameCopy()
    {
        // Camera on the map's north-west node: column 0 is drawn near the middle, column -1 is the last column.
        var (cx, cy) = Camera.NodePosition(0, 5);
        var problem = Box((cx, cy), 1, 0, 5, 1, 0, out var box);

        problem.Should().BeNull();
        (box.Width <= 3 * Camera.NodeSpacing + 2).Should().BeTrue(because: $"width {box.Width}");
    }

    [TestMethod]
    public void ABoxReachingPastTheCanvasIsClippedToIt()
    {
        // A tile drawn near the top-left corner of the canvas, with a wide ring.
        var (nx, ny) = Camera.NodePosition(5, 2);
        var (column, row, cam) = (5, 2, (nx + 380.0, ny - Height(5, 2) + 280.0));
        var problem = Box(cam, 1, column, row, 3, 100, out var box);

        problem.Should().BeNull();
        box.X.Should().Be((int)OriginX);
        box.Y.Should().Be((int)OriginY);
        (box.Width > 0 && box.Height > 0).Should().BeTrue();
        (box.X + box.Width <= OriginX + ViewWidth).Should().BeTrue();
    }

    [TestMethod]
    public void AnAimedTileThatCannotBeClickedIsTheClickProblem()
    {
        var problem = Box((300.0, 200.0), 1, Map.Size.Width, 0, 1, 0, out _);

        problem
            .Should()
            .Be($"tile {Map.Size.Width},0 is outside the map of {Map.Size.Width} by {Map.Size.Height} tiles");
    }

    [TestMethod]
    public void ACropTooLargeOnceScaledIsAProblemNamingBothSizes()
    {
        ShotCrop
            .ScaleProblem(
                new CropBox
                {
                    X = 0,
                    Y = 0,
                    Width = 1000,
                    Height = 500,
                },
                16
            )
            .Should()
            .BeNull();
        ShotCrop
            .ScaleProblem(
                new CropBox
                {
                    X = 0,
                    Y = 0,
                    Width = 1000,
                    Height = 500,
                },
                17
            )
            .Should()
            .Be("the crop of 1000x500 pixels at scale 17 is 17000x8500, more than 16384 on a side");
    }
}
