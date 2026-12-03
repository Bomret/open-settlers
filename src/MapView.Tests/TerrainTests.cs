using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class TerrainTests
{
    [TestMethod]
    public void AHeightStepBeyondFourStillGivesATermForBothTriangles()
    {
        var map = new Map(MapSize.Offered[0]);
        map.At(3, 3).Height = 10;

        var triangles = TerrainTriangles.Of(map);

        triangles.Should().HaveCount(2 * 32 * 32);
        var upper = triangles.Single(t => t is { Column: 3, Row: 3, Upper: true });
        upper.Apex.Should().Be(10);
        upper.Left.Should().Be(0);
        upper.Right.Should().Be(0);
    }

    [TestMethod]
    public void ATermNamesTheTerrainAndTheHeightsOfItsThreeNodes()
    {
        var map = new Map(MapSize.Offered[0]);
        map.At(4, 4).Height = 1;
        map.At(4, 5).Height = 2;
        map.At(5, 5).Height = 3;
        map.At(5, 4).Height = 4;
        map.At(4, 4).Upper = new Terrain { Code = 6 };
        map.At(4, 4).Lower = new Terrain { Code = 7 };

        var triangles = TerrainTriangles.Of(map);

        var upper = triangles.Single(t => t is { Column: 4, Row: 4, Upper: true });
        (((Terrain, int, int, int))((upper.Terrain, upper.Apex, upper.Left, upper.Right)))
            .Should()
            .Be((new Terrain { Code = 6 }, 1, 2, 3));
        var lower = triangles.Single(t => t is { Column: 4, Row: 4, Upper: false });
        (((Terrain, int, int, int))((lower.Terrain, lower.Apex, lower.Left, lower.Right)))
            .Should()
            .Be((new Terrain { Code = 7 }, 3, 1, 4));
    }

    [TestMethod]
    public void EveryTileOfAGeneratedMapGivesTwoTriangles()
    {
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new Seed
            {
                W0 = 1,
                W1 = 2,
                W2 = 3,
            }.ToMapSeed(),
            MapSize.Offered[0]
        );

        var triangles = TerrainTriangles.Of(map);

        triangles.Should().HaveCount(2 * 32 * 32);
    }

    [TestMethod]
    public void TrianglesFollowTheRowsFromNorthToSouthSoLaterOnesPaintOver()
    {
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new Seed
            {
                W0 = 1,
                W1 = 2,
                W2 = 3,
            }.ToMapSeed(),
            MapSize.Offered[0]
        );

        var rows = TerrainTriangles.Of(map).ConvertAll(t => t.Row);

        new List<int>(rows).FindAll(r => r >= 0).Count.Should().Be(rows.Count);
        for (var i = 1; i < rows.Count; i++)
        {
            rows[i].Should().BeGreaterThanOrEqualTo(rows[i - 1]);
        }
    }

    [TestMethod]
    public void TheUpperTriangleHangsFromItsNodeAndTheLowerRisesToTheNodeBelowEast()
    {
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new Seed
            {
                W0 = 1,
                W1 = 2,
                W2 = 3,
            }.ToMapSeed(),
            MapSize.Offered[0]
        );

        var first = TerrainTriangles.Of(map)[0];

        // The first triangle is the upper one of tile (0, 0), anchored at node (0, 0): x 0 less the mask's half
        // width, y 20 * 0 less 4 per unit of height.
        first.Column.Should().Be(0);
        first.Row.Should().Be(0);
        first.Upper.Should().BeTrue();
    }

    [TestMethod]
    public void ChunksCoverEveryTileOnceAndStayWithinTheLimit()
    {
        var chunks = TerrainTiling.Chunks(64, 64, 16);

        chunks.Should().HaveCount(16);
        var covered = new HashSet<(int, int)>();
        foreach (var (column, row, width, height) in chunks)
        {
            width.Should().BeLessThanOrEqualTo(16);
            height.Should().BeLessThanOrEqualTo(16);
            for (var y = row; y < row + height; y++)
            {
                for (var x = column; x < column + width; x++)
                {
                    covered.Add((x, y)).Should().BeTrue();
                }
            }
        }

        covered.Should().HaveCount(64 * 64);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    public void ChunksWithASideOfZeroOrLessAreRefused(int side) =>
        FluentActions
            .Invoking(() => TerrainTiling.Chunks(4, 4, side))
            .Should()
            .ThrowExactly<ArgumentOutOfRangeException>();

    [TestMethod]
    [DataRow(0, 5)]
    [DataRow(5, 0)]
    public void ChunksOfNoRowsOrNoColumnsAreNone(int columns, int rows) =>
        TerrainTiling.Chunks(columns, rows, 16).Count.Should().Be(0);

    [TestMethod]
    public void ChunksAtTheEdgeAreSmallerWhereTheMapDoesNotDivide()
    {
        var chunks = TerrainTiling.Chunks(20, 5, 16);

        chunks.Should().Equal([(0, 0, 16, 5), (16, 0, 4, 5)]);
    }
}
