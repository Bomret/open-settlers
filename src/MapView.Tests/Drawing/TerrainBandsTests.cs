using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.Drawing;

[TestClass]
public sealed class TerrainBandsTests
{
    static TerrainTriangle[][] Slow(Map map) =>
        [
            .. Enumerable
                .Range(0, map.Size.Height / TerrainBands.Rows)
                .Select(band => TerrainTriangles.Of(map, band * TerrainBands.Rows, TerrainBands.Rows).ToArray()),
        ];

    [TestMethod]
    public void TheFirstLookReportsEveryBandAndALookAtAnUnchangedMapNone()
    {
        var map = new Map(MapSize.Offered[2]);
        var bands = new TerrainBands();

        bands.Changed(map).Should().Equal(Enumerable.Range(0, map.Size.Height / TerrainBands.Rows));
        bands.Changed(map).Should().BeEmpty();
    }

    // The view keeps the mesh of a band the look does not report, so every band whose triangles differ must be reported.
    [TestMethod]
    public void ALookReportsEveryBandWhoseTrianglesDifferAndAtMostTheOneAboveIt()
    {
        var map = new Map(MapSize.Offered[2]);
        var bands = new TerrainBands();
        bands.Changed(map);
        var random = new Random(1);
        var before = Slow(map);
        for (var change = 0; change < 200; change++)
        {
            ref var node = ref map.At(random.Next(map.Count));
            switch (change % 3)
            {
                case 0:
                    node.Height = (node.Height + 1) % (Node.MaxHeight + 1);
                    break;
                case 1:
                    node.Upper = new Terrain { Code = (node.Upper.Code + 1) % 16 };
                    break;
                default:
                    node.Lower = new Terrain { Code = (node.Lower.Code + 1) % 16 };
                    break;
            }

            var changed = bands.Changed(map);

            var after = Slow(map);
            var differ = Enumerable.Range(0, after.Length).Where(band => !after[band].SequenceEqual(before[band]));
            changed.Should().Contain(differ).And.HaveCountLessThanOrEqualTo(2);
            before = after;
        }
    }

    [TestMethod]
    public void AMapOfAnotherSizeIsNewInEveryBand()
    {
        var bands = new TerrainBands();
        bands.Changed(new Map(MapSize.Offered[2]));

        bands.Changed(new Map(MapSize.Offered[0])).Should().HaveCount(32 / TerrainBands.Rows);
    }
}
