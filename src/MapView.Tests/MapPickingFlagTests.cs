using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// Flag picking where flag boxes overlap, on a map built in code (no install). The boxes are the map view's
// ObjectDraws.FlagGeometry, 16 by 19 pixels. Two nodes one row apart are 16 pixels apart across, and two nodes in one
// row 32, so with that geometry only nodes an even number of rows apart share a column of pixels. They overlap when
// the southern one is raised enough (4 pixels a height unit, up to 124) to close the 20 pixels a row gap.
[TestClass]
public sealed class MapPickingFlagTests
{
    const double ViewWidth = 800;
    const double ViewHeight = 600;

    static Map FlagsAt(params (int Column, int Row, int Height)[] flags)
    {
        var map = new Map(MapSize.Offered[0]);
        foreach (var (column, row, height) in flags)
        {
            map.At(column, row).Object = MapObject.Flag;
            map.At(column, row).Height = height;
        }

        return map;
    }

    static (int X, int Y) PickAt(Map map, (double X, double Y) point, MapPicking.PickBox box) =>
        MapPicking.Pick(map, point.X, point.Y, 1, ViewWidth, ViewHeight, ViewWidth / 2, ViewHeight / 2, box);

    [TestMethod]
    public void AClickInTwoOverlappingFlagBoxesPicksTheFlagOfTheSouthernRow()
    {
        // (10,10) stands at (160,200), flat: its box covers y 182 to 200. (11,12) stands at (160,240) lifted 32 to
        // 208: its box covers y 190 to 208. A click at (165,195) lies in both.
        var map = FlagsAt((10, 10, 0), (11, 12, 8));

        var picked = PickAt(map, (165, 195), ObjectDraws.FlagGeometry);

        Assert.AreEqual((11, 12), picked);
    }

    [TestMethod]
    public void AClickInTwoOverlappingFlagBoxesAcrossTheVerticalSeamPicksTheFlagOnRowZeroOfTheCopyBelow()
    {
        // (10,30) stands at (-160,600): box y 582 to 600. (11,0) is drawn in the copy below the last row at
        // (-160,640) lifted 32 to 608: box y 590 to 608. A click at (-155,595) lies in both.
        var map = FlagsAt((10, 30, 0), (11, 0, 8));

        var picked = PickAt(map, (-155, 595), ObjectDraws.FlagGeometry);

        Assert.AreEqual((11, 0), picked);
    }

    [TestMethod]
    public void AClickOutsideEveryFlagBoxPicksTheNearestNode()
    {
        // The flag at (10,10) stands at (160,200): its box (FlagGeometry: x node to node + 15, y node - 18 to node)
        // covers x 160 to 175, y 182 to 200. A click at (180,200) lies 5 pixels east of the box. The nearest node is (11,10) at (192,200), 12 pixels away; the flag is 20 away.
        var map = FlagsAt((10, 10, 0));

        var picked = PickAt(map, (180, 200), ObjectDraws.FlagGeometry);

        Assert.AreEqual((11, 10), picked);
    }

    [TestMethod]
    public void AClickInTheBoxOfAFlagInTheCopyToTheWestPicksTheFlag()
    {
        // (31,10) stands at (832,200) and in the copy one map width (1024) to the west at (-192,200): box x -192 to
        // -177, y 182 to 200. A click at (-182,183), the top of the cloth, lies in it; the node nearest to it is (31,9)
        // at (-176,180), 6.7 pixels away, and the flag's node is about 19.7 away (sqrt(10^2 + 17^2)).
        var map = FlagsAt((31, 10, 0));

        var picked = PickAt(map, (-182, 183), ObjectDraws.FlagGeometry);

        Assert.AreEqual((31, 10), picked);
    }

    // The view of triage #490: the camera on node (27,8), scale 1, an 800 by 600 view under a 40 pixel bar.
    static (double X, double Y) AimCamera => Camera.NodePosition(27, 8);

    static string? AimWithFlags(Map map, int column, int row, out (double X, double Y) at) =>
        AimWithFlags(map, AimCamera, column, row, out at);

    static string? AimWithFlags(Map map, (double X, double Y) camera, int column, int row, out (double X, double Y) at)
    {
        var problem = MapPicking.Aim(
            map,
            camera.X,
            camera.Y,
            1,
            ViewWidth,
            ViewHeight,
            40,
            column,
            row,
            out var x,
            out var y,
            ObjectDraws.FlagGeometry
        );
        at = (x, y);

        return problem;
    }

    [TestMethod]
    public void ATileAimedAtWithTheFlagBoxIsTheTileTheClickPicks()
    {
        // The flag at (27,9), raised 8 units, reaches over the drawn point of (26,7).
        var map = FlagsAt((27, 9, 8));

        var problem = AimWithFlags(map, 26, 7, out var at);

        if (problem is null)
        {
            var picked = MapPicking.Pick(
                map,
                AimCamera.X,
                AimCamera.Y,
                1,
                ViewWidth,
                ViewHeight,
                at.X,
                at.Y,
                ObjectDraws.FlagGeometry
            );
            Assert.AreEqual((26, 7), picked);
        }
    }

    [TestMethod]
    public void ATileUnderTheBoxOfAFlagOnAnotherTileIsAProblemNamingTheFlag()
    {
        var map = FlagsAt((27, 9, 8));

        var problem = AimWithFlags(map, 26, 7, out var at);

        Assert.AreEqual("tile 26,7 is under the flag at 27,9", problem);
        Assert.AreEqual((0.0, 0.0), at);
    }

    [TestMethod]
    public void AFlagAcrossTheMapsEdgeIsNamedByItsWrappedTile()
    {
        // (31,7) is drawn at (880,140); the flag at (0,9), drawn in the copy one map width to the east as column 32,
        // stands at (880,180) lifted 32 to 148, and its box covers x 880 to 895, y 130 to 148.
        var map = FlagsAt((0, 9, 8));

        var problem = AimWithFlags(map, Camera.NodePosition(31, 8), 31, 7, out _);

        Assert.AreEqual("tile 31,7 is under the flag at 0,9", problem);
    }

    [TestMethod]
    public void ATileOnTheSamePointAsAFlagsTileKeepsTheSamePointProblemWithAndWithoutTheBox()
    {
        // (11,12) raised 10 units is drawn at (160,200), the point of the flag's tile (10,10). The pick there takes
        // (10,10) with the box and without it, so the problem is the same point, not the flag.
        var map = FlagsAt((10, 10, 0));
        map.At(11, 12).Height = 10;
        var camera = Camera.NodePosition(10, 10);

        var withBox = AimWithFlags(map, camera, 11, 12, out _);
        var withoutBox = MapPicking.Aim(map, camera.X, camera.Y, 1, ViewWidth, ViewHeight, 40, 11, 12, out _, out _);

        Assert.AreEqual("tile 11,12 is drawn on the same point as tile 10,10", withBox);
        Assert.AreEqual(withBox, withoutBox);
    }

    [TestMethod]
    public void AFlagsOwnTileIsAimedAtWithTheBox()
    {
        var map = FlagsAt((27, 9, 8));

        var problem = AimWithFlags(map, 27, 9, out var at);

        Assert.IsNull(problem);
        var picked = MapPicking.Pick(
            map,
            AimCamera.X,
            AimCamera.Y,
            1,
            ViewWidth,
            ViewHeight,
            at.X,
            at.Y,
            ObjectDraws.FlagGeometry
        );
        Assert.AreEqual((27, 9), picked);
    }

    // Several raised flags, one of them, (0,9), reaching across the map's western edge over column 31.
    static Map SweptFlags() => FlagsAt((27, 9, 8), (0, 9, 8), (10, 10, 0), (11, 12, 8), (5, 30, 12), (20, 0, 6));

    [TestMethod]
    [DynamicData(nameof(MapPickingTests.Views), typeof(MapPickingTests))]
    public void EveryTileAimedAtWithTheFlagBoxIsTheTileAClickThereClicks(
        double scale,
        double cameraX,
        double cameraY,
        double width,
        double height
    )
    {
        var map = SweptFlags();
        var aimed = 0;
        for (var row = 0; row < map.Size.Height; row++)
        {
            for (var column = 0; column < map.Size.Width; column++)
            {
                var problem = MapPicking.Aim(
                    map,
                    cameraX,
                    cameraY,
                    scale,
                    width,
                    height,
                    40,
                    column,
                    row,
                    out var x,
                    out var y,
                    ObjectDraws.FlagGeometry
                );
                if (problem is not null)
                {
                    continue;
                }

                aimed++;
                var picked = MapPicking.Pick(
                    map,
                    cameraX,
                    cameraY,
                    scale,
                    width,
                    height,
                    x,
                    y,
                    ObjectDraws.FlagGeometry
                );
                Assert.AreEqual((column, row), picked, $"tile {column},{row} at scale {scale}");
            }
        }

        Assert.IsGreaterThan(0, aimed);
    }

    [TestMethod]
    public void AClickInTwoFlagBoxesOfOneRowPicksTheEasternFlag()
    {
        // The map view's boxes never overlap within a row (the nodes are 32 pixels apart and the boxes 16 wide), so
        // the rule is pinned with a box of 40 pixels centred on the node: the flags at (160,200) and (192,200) hold
        // x 140 to 180 and x 172 to 212, and both hold (174,198), whose nearest node is the western flag.
        var map = FlagsAt((10, 10, 0), (11, 10, 0));

        var picked = PickAt(
            map,
            (174, 198),
            new MapPicking.PickBox
            {
                Width = 40,
                Height = 19,
                OffsetX = -20,
                OffsetY = -18,
            }
        );

        Assert.AreEqual((11, 10), picked);
    }
}
