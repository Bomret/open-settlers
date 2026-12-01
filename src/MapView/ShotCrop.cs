using System;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.MapView;

/// <summary>A rectangle of a frame in whole pixels: the left and top edges, the width, and the height.</summary>
public readonly record struct CropBox
{
    /// <summary>The left edge in pixels.</summary>
    public required int X { get; init; }

    /// <summary>The top edge in pixels.</summary>
    public required int Y { get; init; }

    /// <summary>The width in pixels.</summary>
    public required int Width { get; init; }

    /// <summary>The height in pixels.</summary>
    public required int Height { get; init; }
}

/// <summary>
/// The part of a frame a play run's <c>shot &lt;name&gt; &lt;column&gt; &lt;row&gt;</c> step keeps: the screen bounds
/// of every tile within the radius of the aimed tile, with room above for the tallest object sprite. A tile's bounds
/// are its drawn point, lifted by its height, and half the spacing between nodes around it: 16 pixels west and east,
/// 10 north and south, at the zoom. The aimed tile is placed as a click on it is, but without any flag's box, so a
/// tile under another tile's flag is still cropped (<see cref="MapPicking.Aim(Map, double, double, double, double,
/// double, double, int, int, out double, out double, MapPicking.PickBox?)"/>), and every ring tile in the same copy,
/// so a box at a seam of the map never spans the canvas.
/// </summary>
public static class ShotCrop
{
    /// <summary>The largest side of an image Godot makes, in pixels.</summary>
    public const int MaxImageSide = 16384;

    /// <summary>
    /// Null with the box in <paramref name="box"/> when the tile can be aimed at; else the problem
    /// <see cref="MapPicking.Aim(Map, double, double, double, double, double, double, int, int, out double, out
    /// double, MapPicking.PickBox?)"/> gives, with an empty box. The view is the canvas of
    /// <paramref name="viewWidth"/> by <paramref name="viewHeight"/> screen pixels at (<paramref name="originX"/>,
    /// <paramref name="originY"/>) of the frame, with the seed bar the <paramref name="originY"/> pixels above it.
    /// A tile is within <paramref name="radius"/> when that many steps or fewer to a neighbouring node reach it.
    /// <paramref name="headroom"/> map pixels above the box, at the zoom, leave room for an object sprite. The box is
    /// floored at the top and left, ceiled at the bottom and right, clipped to the canvas, and in frame coordinates.
    /// </summary>
    public static string? Box(
        Map map,
        double cameraX,
        double cameraY,
        double scale,
        double viewWidth,
        double viewHeight,
        double originX,
        double originY,
        int column,
        int row,
        int radius,
        int headroom,
        out CropBox box
    )
    {
        box = default;
        var problem = MapPicking.Aim(
            map,
            cameraX,
            cameraY,
            scale,
            viewWidth,
            viewHeight,
            originY,
            column,
            row,
            out _,
            out _,
            out var copy
        );
        if (problem is not null)
        {
            return problem;
        }

        var (left, top, right, bottom) = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);
        for (var dr = -radius; dr <= radius; dr++)
        {
            for (var dc = -radius; dc <= radius; dc++)
            {
                // The neighbours of a node are one column or one row away, or one of each with the same sign.
                var steps =
                    Math.Sign(dc) == Math.Sign(dr) ? Math.Max(Math.Abs(dc), Math.Abs(dr)) : Math.Abs(dc) + Math.Abs(dr);
                if (steps > radius)
                {
                    continue;
                }

                var (c, r) = (column + dc, row + dr);
                var (x, y) = Camera.NodePosition(c, r);
                y -= map.At(c, r).Height * TerrainTriangles.HeightStep;
                var screenX = (x + copy.X - cameraX) * scale + viewWidth / 2;
                var screenY = (y + copy.Y - cameraY) * scale + viewHeight / 2;
                left = Math.Min(left, screenX - Camera.NodeSpacing / 2 * scale);
                right = Math.Max(right, screenX + Camera.NodeSpacing / 2 * scale);
                top = Math.Min(top, screenY - Camera.RowSpacing / 2 * scale);
                bottom = Math.Max(bottom, screenY + Camera.RowSpacing / 2 * scale);
            }
        }

        top -= headroom * scale;
        var x0 = (int)Math.Max(0, Math.Floor(left));
        var y0 = (int)Math.Max(0, Math.Floor(top));
        var x1 = (int)Math.Min(Math.Floor(viewWidth), Math.Ceiling(right));
        var y1 = (int)Math.Min(Math.Floor(viewHeight), Math.Ceiling(bottom));
        box = new CropBox
        {
            X = x0 + (int)originX,
            Y = y0 + (int)originY,
            Width = x1 - x0,
            Height = y1 - y0,
        };

        return null;
    }

    /// <summary>
    /// Null when <paramref name="box"/> enlarged by <paramref name="scale"/> fits an image of at most
    /// <see cref="MaxImageSide"/> pixels on a side; else the problem naming both sizes.
    /// </summary>
    public static string? ScaleProblem(CropBox box, int scale)
    {
        var (width, height) = ((long)box.Width * scale, (long)box.Height * scale);

        return width <= MaxImageSide && height <= MaxImageSide
            ? null
            : $"the crop of {box.Width}x{box.Height} pixels at scale {scale} is {width}x{height}, more than {MaxImageSide} on a side";
    }
}
