using System;
using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.MapView;

/// <summary>
/// The part of a map that a view shows: the nodes that stand in the view or near it in some copy of the map, and the copies that show one.
/// A view that draws only these draws a late game on the largest map in the time a small map takes, because the view shows at most a
/// small part of it. An area holds a margin around the view, so it serves the view while it moves a little (<see cref="Covers"/>).
/// </summary>
public sealed class ViewArea
{
    readonly int _x;
    readonly int _y;
    readonly int _width;
    readonly int _height;
    readonly int _slack;

    // For each row, the spans of its columns in the area, from the west, none next to another.
    readonly List<(int From, int To)>[] _rows;

    ViewArea(
        Camera camera,
        int width,
        int height,
        int slack,
        List<(int From, int To)>[] rows,
        IReadOnlyList<(int X, int Y)> copies
    )
    {
        (_x, _y, _width, _height, _slack, _rows) = (camera.X, camera.Y, width, height, slack, rows);
        Copies = copies;
    }

    /// <summary>The offsets of the copies of the map that show a node of the area, in the order of <see cref="Camera.Copies"/>.</summary>
    public IReadOnlyList<(int X, int Y)> Copies { get; }

    /// <summary>
    /// The area of a view of <paramref name="width"/> by <paramref name="height"/> map pixels around the camera, with
    /// <paramref name="reach"/> map pixels on each side for the images that reach into the view from a node outside it, and
    /// <paramref name="slack"/> more for the view to move in before it needs a new area (<see cref="Covers"/>).
    /// </summary>
    public static ViewArea Around(Camera camera, MapSize size, int width, int height, int reach, int slack)
    {
        var rows = Enumerable.Range(0, size.Height).Select(_ => new List<(int From, int To)>()).ToArray();
        var copies = new List<(int X, int Y)>();
        var (halfWidth, halfHeight) = (width / 2 + reach + slack, height / 2 + reach + slack);
        foreach (var copy in camera.Copies())
        {
            var (x, y) = (camera.X - copy.X, camera.Y - copy.Y);
            var (top, bottom) = Span(y - halfHeight, y + halfHeight, Camera.RowSpacing, size.Height);
            var shown = false;
            for (var row = top; row <= bottom; row++)
            {
                var middle = x + row * Camera.RowLean;
                var (from, to) = Span(middle - halfWidth, middle + halfWidth, Camera.NodeSpacing, size.Width);
                if (from <= to)
                {
                    rows[row].Add((from, to));
                    shown = true;
                }
            }

            if (shown)
            {
                copies.Add(copy);
            }
        }

        return new ViewArea(camera, width, height, slack, [.. rows.Select(Joined)], copies);
    }

    /// <summary>The area that holds every node of a map, for a caller that draws all of it. Its one copy is the map itself.</summary>
    public static ViewArea Whole(MapSize size) =>
        new(
            new Camera(size),
            0,
            0,
            0,
            [.. Enumerable.Repeat(new List<(int From, int To)> { (0, size.Width - 1) }, size.Height)],
            [(0, 0)]
        );

    /// <summary>The columns of the row's nodes in the area, from the west.</summary>
    public IEnumerable<int> Columns(int row)
    {
        foreach (var (from, to) in _rows[row])
        {
            for (var column = from; column <= to; column++)
            {
                yield return column;
            }
        }
    }

    /// <summary>Whether the node lies in the area. A node off the map does not.</summary>
    public bool Holds(int column, int row)
    {
        foreach (var (from, to) in row >= 0 && row < _rows.Length ? _rows[row] : [])
        {
            if (column >= from && column <= to)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether the area still serves a view of <paramref name="width"/> by <paramref name="height"/> map pixels around the camera: the
    /// view reaches past the view the area was made for by no more than the slack.
    /// </summary>
    public bool Covers(Camera camera, int width, int height) =>
        Math.Abs(camera.X - _x) + (width - _width + 1) / 2 <= _slack
        && Math.Abs(camera.Y - _y) + (height - _height + 1) / 2 <= _slack;

    // The first and the last of the count places a spacing apart that lie from one pixel to another; the first past the last where none does.
    static (int First, int Last) Span(int from, int to, int spacing, int count) =>
        (Math.Max(0, -FloorDivide(-from, spacing)), Math.Min(count - 1, FloorDivide(to, spacing)));

    static int FloorDivide(int value, int by) => (value - ((value % by + by) % by)) / by;

    // Two copies can show parts of one row that touch or overlap: a node is in the area once.
    static List<(int From, int To)> Joined(List<(int From, int To)> spans)
    {
        var joined = new List<(int From, int To)>();
        foreach (var span in spans.Order())
        {
            if (joined.Count > 0 && span.From <= joined[^1].To + 1)
            {
                joined[^1] = (joined[^1].From, Math.Max(joined[^1].To, span.To));
            }
            else
            {
                joined.Add(span);
            }
        }

        return joined;
    }
}
