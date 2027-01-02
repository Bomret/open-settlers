using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class CameraTests
{
    static MapSize Largest => MapSize.Offered[^1];

    [TestMethod]
    public void ThePeriodIsTheMapInPixels()
    {
        var camera = new Camera(Largest);

        camera.PeriodX.Should().Be(512 * 32);
        camera.PeriodY.Should().Be(256 * 20);
    }

    [TestMethod]
    public void TheCameraOfALoadedGameStandsOnThePersonsCastleOrOnTheMiddleOfTheMap()
    {
        var game = LaidGame.Laid();
        Position(Camera.On(game)).Should().Be(Of(10, 10));

        game.TakeCastleDown(0).Should().BeTrue();
        Position(Camera.On(game)).Should().Be(Of(game.Map.Size.Width / 2, game.Map.Size.Height / 2));

        (int X, int Y) Of(int column, int row)
        {
            var camera = new Camera(game.Map.Size);
            camera.CenterOn(column, row);

            return Position(camera);
        }

        static (int X, int Y) Position(Camera camera) => (camera.X, camera.Y);
    }

    [TestMethod]
    public void MovingPastTheEastEdgeWrapsToTheWest()
    {
        var camera = new Camera(Largest);
        camera.Move(camera.PeriodX - 1, 0);
        camera.Move(3, 0);

        camera.X.Should().Be(2);
        camera.Y.Should().Be(0);
    }

    [TestMethod]
    public void MovingNorthOfTheTopWrapsToTheBottomAndShiftsBySixteenPerRow()
    {
        var size = MapSize.Offered[1];
        var camera = new Camera(size);
        camera.Move(0, -1);

        camera.Y.Should().Be(camera.PeriodY - 1);
        // The row north of the top row is the bottom row. The rows lean west by 16 pixels each, so the bottom
        // row lies 16 pixels times the rows west of the top row.
        camera.X.Should().Be(camera.PeriodX - 16 * size.Height);
    }

    [TestMethod]
    public void MovingAlongTheMapsOwnPeriodReturnsToTheStartWhateverItsShape()
    {
        var size = MapSize.Offered[1];
        var camera = new Camera(size);
        camera.Move(100, 70);
        var (x, y) = (camera.X, camera.Y);

        camera.Move(-16 * size.Height, 20 * size.Height);

        (((int, int))((camera.X, camera.Y))).Should().Be((x, y));
    }

    [TestMethod]
    public void TheCameraReachesEveryTileOfTheLargestMap()
    {
        var size = Largest;
        var seen = new HashSet<(int, int)>();
        for (var row = 0; row < size.Height; row++)
        {
            for (var column = 0; column < size.Width; column++)
            {
                var camera = new Camera(size);
                camera.CenterOn(column, row);
                var (x, y) = Camera.NodePosition(column, row);
                camera.Move(0, 0);

                (camera.X >= 0 && camera.X < camera.PeriodX && camera.Y >= 0 && camera.Y < camera.PeriodY)
                    .Should()
                    .BeTrue();
                // Each tile has its own place: the camera, moved by the distance to the tile, lands on it.
                var other = new Camera(size);
                other.Move(x, y);
                ((camera.X, camera.Y)).Should().Be((other.X, other.Y));
                seen.Add((camera.X, camera.Y));
            }
        }

        seen.Should().HaveCount(size.Width * size.Height);
    }

    [TestMethod]
    public void TheVisibleCopiesCoverTheViewAroundTheCamera()
    {
        var camera = new Camera(Largest);
        camera.Move(5, 7);

        var copies = camera.Copies().ToList();

        copies.Should().HaveCount(35);
        copies.Should().Contain((0, 0));
        copies.Should().Contain((camera.PeriodX, 0));
        copies.Should().Contain((-16 * Largest.Height, 20 * Largest.Height));
    }

    // Each size takes the same number of points, 128 by 128 over the view: every 16 by 10 pixels on the smallest map.
    [TestMethod]
    public void TheCopiesCoverAViewOfTwoMapsAtEveryCameraCorner()
    {
        foreach (var size in MapSize.Offered)
        {
            foreach (var (cx, cy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
            {
                var camera = new Camera(size);
                camera.Move(cx * (camera.PeriodX - 1), cy * (camera.PeriodY - 1));
                var copies = camera.Copies().ToList();
                for (var py = camera.Y - camera.PeriodY; py <= camera.Y + camera.PeriodY; py += camera.PeriodY / 64)
                {
                    for (var px = camera.X - camera.PeriodX; px <= camera.X + camera.PeriodX; px += camera.PeriodX / 64)
                    {
                        copies
                            .Any(copy => Covers(size, copy, px, py))
                            .Should()
                            .BeTrue(
                                because: $"size {size.Value}, camera ({camera.X}, {camera.Y}): ({px}, {py}) is not covered"
                            );
                    }
                }
            }
        }
    }

    // Whether the copy drawn at this offset holds the pixel: its row from y, then its column from x and the lean.
    static bool Covers(MapSize size, (int X, int Y) copy, int px, int py)
    {
        var row = System.Math.Floor((py - copy.Y) / 20.0);
        var column = System.Math.Floor((px - copy.X + 16 * row) / 32.0);

        return row >= 0 && row < size.Height && column >= 0 && column < size.Width;
    }
}
