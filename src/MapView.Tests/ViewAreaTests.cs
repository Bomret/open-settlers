using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class ViewAreaTests
{
    const int Margin = 200;

    static Camera CameraAt(MapSize size, int x, int y)
    {
        var camera = new Camera(size);
        camera.Move(x, y);

        return camera;
    }

    // The slow answer: every node of every copy, tested against the view with its margin.
    static (HashSet<(int Column, int Row)> Nodes, HashSet<(int X, int Y)> Copies) Slow(
        Camera camera,
        MapSize size,
        int width,
        int height
    )
    {
        var nodes = new HashSet<(int, int)>();
        var copies = new HashSet<(int, int)>();
        foreach (var copy in camera.Copies())
        {
            for (var row = 0; row < size.Height; row++)
            {
                for (var column = 0; column < size.Width; column++)
                {
                    var (x, y) = Camera.NodePosition(column, row);
                    if (
                        System.Math.Abs(x + copy.X - camera.X) <= width / 2 + Margin
                        && System.Math.Abs(y + copy.Y - camera.Y) <= height / 2 + Margin
                    )
                    {
                        nodes.Add((column, row));
                        copies.Add(copy);
                    }
                }
            }
        }

        return (nodes, copies);
    }

    // A view in the middle of a map, at each seam, at a corner, and as wide as two maps.
    [TestMethod]
    [DataRow(1, 700, 300, 400, 200)]
    [DataRow(1, 0, 0, 400, 200)]
    [DataRow(1, 1020, 620, 400, 200)]
    [DataRow(1, 500, 300, 2048, 1280)]
    [DataRow(8, 9000, 2000, 4608, 2592)]
    [DataRow(8, 16380, 5110, 288, 162)]
    public void TheAreaHoldsTheNodesThatSomeCopyOfTheMapShowsAndNoOther(
        int sizeValue,
        int x,
        int y,
        int width,
        int height
    )
    {
        var size = MapSize.Offered.Single(offered => offered.Value == sizeValue);
        var camera = CameraAt(size, x, y);

        var area = ViewArea.Around(camera, size, width, height, reach: Margin - 50, slack: 50);

        var (nodes, copies) = Slow(camera, size, width, height);
        var held = Enumerable
            .Range(0, size.Height)
            .SelectMany(row => area.Columns(row).Select(column => (column, row)))
            .ToList();
        held.Should().OnlyHaveUniqueItems().And.BeEquivalentTo(nodes);
        held.Should().Equal(held.OrderBy(node => node.row).ThenBy(node => node.column));
        area.Copies.Should().Equal(camera.Copies().Where(copies.Contains), because: "the copies paint in their order");
        Enumerable
            .Range(0, size.Height)
            .SelectMany(row => Enumerable.Range(0, size.Width).Select(column => (column, row)))
            .Where(node => area.Holds(node.column, node.row))
            .Should()
            .Equal(held);
    }

    [TestMethod]
    public void TheWholeMapHoldsEveryNode()
    {
        var size = MapSize.Offered[0];
        var area = ViewArea.Whole(size);

        Enumerable
            .Range(0, size.Height)
            .Should()
            .OnlyContain(row => area.Columns(row).SequenceEqual(Enumerable.Range(0, size.Width)));
        area.Holds(0, 0).Should().BeTrue();
    }

    // A table slot no building holds names the node (-1, -1).
    [TestMethod]
    [DataRow(-1, -1)]
    [DataRow(0, 32)]
    public void AnAreaHoldsNoNodeOffTheMap(int column, int row) =>
        ViewArea.Whole(MapSize.Offered[0]).Holds(column, row).Should().BeFalse();

    [TestMethod]
    public void AnAreaServesAViewThatMovesWithinItsSlackAndNoneThatLeavesItOrZoomsOut()
    {
        var size = MapSize.Offered[^1];
        var camera = CameraAt(size, 5000, 2000);
        var area = ViewArea.Around(camera, size, 1000, 600, reach: Margin, slack: 50);

        area.Covers(camera, 1000, 600).Should().BeTrue();
        camera.Move(50, -50);
        area.Covers(camera, 1000, 600).Should().BeTrue();
        area.Covers(camera, 800, 500).Should().BeTrue(because: "a view zoomed in shows less");
        area.Covers(camera, 1002, 600).Should().BeFalse();
        camera.Move(1, 0);
        area.Covers(camera, 1000, 600).Should().BeFalse();
    }
}
