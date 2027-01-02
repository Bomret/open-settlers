using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.MapView.Drawing;

/// <summary>The drawing plan of a map's terrain, roads, and border posts: one rectangle per image.</summary>
public static class TerrainQuads
{
    /// <summary>
    /// Turns <paramref name="triangles"/> into rectangles in their order. An image hangs from the triangle's position by its offsets and gets
    /// its place from <paramref name="layers"/>; a triangle the source draws nothing for gets no quad.
    /// </summary>
    public static List<ObjectQuad> Of(
        IReadOnlyList<TerrainTriangle> triangles,
        IGraphicsSource source,
        ImageLayers layers
    )
    {
        var quads = new List<ObjectQuad>(triangles.Count);
        foreach (var triangle in triangles)
        {
            if (source.Draw(triangle) is { } image)
            {
                quads.Add(ObjectQuad.Of(image, triangle.X, triangle.Y, layers));
            }
        }

        return quads;
    }

    /// <summary>
    /// The rectangles of the road pass over the nodes of <paramref name="area"/>, the whole map without one: each edge east, south-east, and south of a node, the road strip
    /// where the node holds that road bit and else the border post where the owners differ (<see cref="RoadDraws"/>,
    /// <see cref="BorderDraws"/>). The order is the original's walk (<c>docs/rules/roads.md</c>, "The order") over the
    /// whole map: the half-columns of 16 pixels from west to east, a node's being twice its column less its row; for
    /// each, down the rows from row 0, the zigzag of the edges that lie in it (the south-east edge of a node on its west
    /// side, the south edge of a node on its east side), then the east edges of the nodes on its west side. Each image
    /// hangs from the term's position by its offsets. A term the source draws nothing for gets none.
    /// </summary>
    public static List<ObjectQuad> Edges(Map map, IGraphicsSource source, ImageLayers layers, ViewArea? area = null)
    {
        var shown = area ?? ViewArea.Whole(map.Size);

        // Each strip and post with its turn in the walk: its half-column, whether it is on an east edge, and its row.
        var terms = new List<((int Half, bool East, int Row) Turn, RoadStrip? Strip, BorderPost? Post)>();
        void Add(int half, int column, int row, RoadDirection direction)
        {
            var turn = (half, direction == RoadDirection.East, row);
            if (map.At(column, row).Roads.Has((int)direction))
            {
                terms.Add((turn, RoadDraws.Strip(map, column, row, direction), null));
            }
            else if (BorderDraws.Post(map, column, row, direction) is { } post)
            {
                terms.Add((turn, null, post));
            }
        }

        for (var row = 0; row < map.Size.Height; row++)
        {
            foreach (var column in shown.Columns(row))
            {
                var half = 2 * column - row;
                Add(half, column, row, RoadDirection.SouthEast);
                Add(half - 1, column, row, RoadDirection.South);
                Add(half, column, row, RoadDirection.East);
            }
        }

        var quads = new List<ObjectQuad>();
        foreach (var (_, strip, post) in terms.OrderBy(term => term.Turn))
        {
            if (strip is { } road && source.Draw(road) is { } roadImage)
            {
                quads.Add(ObjectQuad.Of(roadImage, road.X, road.Y, layers));
            }
            else if (post is { } border && source.Draw(border) is { } postImage)
            {
                quads.Add(ObjectQuad.Of(postImage, border.X, border.Y, layers));
            }
        }

        return quads;
    }
}
