using System.Collections.Generic;
using OpenSettlers.Domain;

namespace OpenSettlers.MapView.Drawing;

/// <summary>
/// The bands of rows a view keeps a mesh of the terrain for, and which of them changed. The digger and the builder change the ground at
/// a few nodes, so a view that draws only the changed bands again keeps up in a late game on the largest map.
/// </summary>
public sealed class TerrainBands
{
    /// <summary>The rows of one band. Every offered height is a multiple of it.</summary>
    public const int Rows = 8;

    ulong[] _rows = [];

    /// <summary>
    /// The bands of the map whose triangles can differ from the last look, from the north: every band at the first look and for a map of
    /// another height.
    /// </summary>
    public IReadOnlyList<int> Changed(Map map)
    {
        var (width, height) = (map.Size.Width, map.Size.Height);
        var rows = new ulong[height];
        for (var row = 0; row < height; row++)
        {
            var hash = Fnv1a.Offset;
            for (var index = row * width; index < (row + 1) * width; index++)
            {
                ref var node = ref map.At(index);
                hash = Fnv1a.Add(
                    hash,
                    (ulong)node.Upper.Code << 40 | (ulong)node.Lower.Code << 20 | (ulong)(uint)node.Height
                );
            }

            rows[row] = hash;
        }

        var changed = new List<int>();
        for (var band = 0; band < height / Rows; band++)
        {
            // The triangles of a band's last row reach down to the nodes of the row below it.
            for (var row = band * Rows; row <= (band + 1) * Rows; row++)
            {
                if (_rows.Length != height || _rows[row % height] != rows[row % height])
                {
                    changed.Add(band);
                    break;
                }
            }
        }

        _rows = rows;

        return changed;
    }
}
