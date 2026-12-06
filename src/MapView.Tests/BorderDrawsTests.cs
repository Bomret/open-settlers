using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The border posts of a map (docs/rules/roads.md, "How a border is drawn"): a post on each edge east, south-east, and
// south of a node whose owner differs from the neighbor's, where the node holds no road bit of that direction. The posts
// are the ones the road pass of the views (TerrainQuads.Edges) hands its source.
[TestClass]
public sealed class BorderDrawsTests
{
    static Map Blank() => new(MapSize.Offered[0]);

    // The edges that carry a post, as the node each is drawn from and its direction.
    static List<(int Column, int Row, RoadDirection Direction)> Edges(Map map) =>
        [.. EdgeTerms.Posts(map).Select(post => (post.Column, post.Row, post.Direction))];

    [TestMethod]
    public void TheBordersFollowTheTerritoryAnOccupiedBuildingClaims()
    {
        var map = Blank();
        var buildings = new BuildingTable();
        var territory = new Territory(map, buildings, MadeProgram.Made());
        buildings.Add(new Building(BuildingType.Castle, 10, 10, 0, constructing: true));
        territory.Update(10, 10);
        var before = EdgeTerms.Posts(map).Max(post => post.Column);
        var hut = new Building(BuildingType.GuardHut, 14, 10, 0);
        hut.Knights.Add(1);
        hut.Occupied = true;
        buildings.Add(hut);

        territory.Update(14, 10);

        (EdgeTerms.Posts(map).Max(post => post.Column) > before).Should().BeTrue();
    }

    [TestMethod]
    public void TheBordersFallBackToTheCastlesWhenTheBuildingThatMovedThemIsTakenDown()
    {
        var map = Blank();
        var buildings = new BuildingTable();
        var territory = new Territory(map, buildings, MadeProgram.Made());
        buildings.Add(new Building(BuildingType.Castle, 10, 10, 0, constructing: true));
        territory.Update(10, 10);
        var castleOnly = EdgeTerms.Posts(map).Select(post => (post.Column, post.Row, post.Direction)).Order().ToList();
        var hut = new Building(BuildingType.GuardHut, 14, 10, 0);
        hut.Knights.Add(1);
        hut.Occupied = true;
        buildings.Add(hut);
        territory.Update(14, 10);
        EdgeTerms
            .Posts(map)
            .Count()
            .Should()
            .NotBe(castleOnly.Count, because: "the occupied building moved the border");

        hut.IsDemolishing = true;
        territory.Update(14, 10);

        EdgeTerms
            .Posts(map)
            .Select(post => (post.Column, post.Row, post.Direction))
            .Order()
            .ToList()
            .Should()
            .Equal(castleOnly);
    }

    // The layout's castle at 10,10 alone, then with a guard hut at 13,10 whose knights come from the castle: the posts reach farther east.
    [TestMethod]
    public void TheBordersOfALayoutWithAnOccupiedBuildingReachPastTheCastlesAlone()
    {
        static Game Played(string buildings)
        {
            var read = Layout.Read(
                LayoutText.Text(extra: "\n\"castle\": {\"x\": 10, \"y\": 10}," + buildings),
                "test.jsonc"
            );
            read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
            var tables = MadeProgram.MadeTables(catalog: TestCatalog.StandIn(TestCatalog.Buildings()));
            var game = GameFactory.Create(tables, read.Layout!.BuildMap());
            read.Layout.Apply(game).Should().BeNull();

            return game;
        }

        var castleOnly = Played(""" "buildings": [] """);
        var occupied = Played(
            """ "buildings": [{"type": "guard-hut", "x": 13, "y": 10, "knights": {"knight-level-0": 1}}] """
        );

        (
            EdgeTerms.Posts(occupied.Map).Max(post => post.Column)
            > EdgeTerms.Posts(castleOnly.Map).Max(post => post.Column)
        )
            .Should()
            .BeTrue();
    }

    [TestMethod]
    public void APlayersNodeBesideANodeNobodyOwnsGetsAPostOnEachEdgeBetweenThem()
    {
        var map = Blank();
        map.At(10, 10).Owner = Owner.Player(0);

        // The node draws its east, south-east, and south edges; its other three neighbors draw theirs toward it.
        Edges(map)
            .Should()
            .BeEquivalentTo(
                new[]
                {
                    (10, 10, RoadDirection.East),
                    (10, 10, RoadDirection.SouthEast),
                    (10, 10, RoadDirection.South),
                    (9, 10, RoadDirection.East),
                    (9, 9, RoadDirection.SouthEast),
                    (10, 9, RoadDirection.South),
                }
            );
    }

    [TestMethod]
    public void TwoDifferentPlayersGetAPostAndEqualOwnersNone()
    {
        var map = Blank();
        for (var index = 0; index < map.Count; index++)
        {
            map.At(index).Owner = Owner.Player(0);
        }

        EdgeTerms.Posts(map).Should().BeEmpty();

        map.At(10, 10).Owner = Owner.Player(1);

        EdgeTerms.Posts(map).Should().HaveCount(6);
    }

    [TestMethod]
    public void ARoadBetweenTwoOwnersKeepsThePostAwayAlsoWhereItsStripHasNoImage()
    {
        var map = Blank();
        map.At(10, 10).Owner = Owner.Player(0);
        map.At(10, 10).Roads = RoadSet.Of(0);
        // A height difference of 5: the archive holds no mask for the strip.
        map.At(10, 10).Height = 5;

        Edges(map).Should().NotContain((10, 10, RoadDirection.East));
        EdgeTerms.Posts(map).Should().HaveCount(5);
        EdgeTerms.Strips(map).Single().Difference.Should().Be(5);
    }

    [TestMethod]
    public void ATerritoryAcrossTheWrappingEdgeGetsItsPostsOnTheSeamOnceEach()
    {
        var map = Blank();
        var last = map.Size.Width - 1;
        map.At(last, 10).Owner = Owner.Player(0);
        map.At(0, 10).Owner = Owner.Player(0);

        var edges = Edges(map);

        // The edge between the two owned nodes crosses the seam and carries none; the edges around them carry one each.
        edges.Should().NotContain((last, 10, RoadDirection.East));
        edges.Should().HaveCount(edges.Distinct().Count());
        edges.Should().HaveCount(10);
        edges.Should().Contain((0, 10, RoadDirection.East));
        edges.Should().Contain((last - 1, 10, RoadDirection.East));
    }

    [TestMethod]
    public void ATerritoryAcrossTheRowSeamGetsNoPostBetweenItsNodes()
    {
        var map = Blank();
        var last = map.Size.Height - 1;
        map.At(10, last).Owner = Owner.Player(0);
        map.At(10, 0).Owner = Owner.Player(0);

        var edges = Edges(map);

        // The south edge of 10,last reaches 10,0 across the seam and carries none; the edges around them carry one each.
        edges.Should().NotContain((10, last, RoadDirection.South));
        edges.Should().HaveCount(edges.Distinct().Count());
        edges.Should().HaveCount(10);
    }

    [TestMethod]
    public void TwoOwnersAcrossTheRowSeamGetTheSeamPostOnce()
    {
        var map = Blank();
        var last = map.Size.Height - 1;
        map.At(10, last).Owner = Owner.Player(0);
        map.At(10, 0).Owner = Owner.Player(1);

        var edges = Edges(map);

        // The south edge of 10,last is the only edge between the two nodes; 10,0 draws none toward the north.
        edges.Where(edge => edge == (10, last, RoadDirection.South)).Should().HaveCount(1);
        edges.Should().HaveCount(11);
    }

    [TestMethod]
    public void AfterTheCastlePlacementThePostsLieOnThePairsBetweenTheTerritoryAndTheRest()
    {
        // A layout of a flat map places the castle at 20,20, as the territory it takes is the application's placement.
        var map = LaidGame.Laid("\"castle\": {\"x\": 20, \"y\": 20}").Map;

        var expected = new List<(int, int, RoadDirection)>();
        (int Dx, int Dy)[] steps = [(1, 0), (1, 1), (0, 1)];
        for (var row = 0; row < map.Size.Height; row++)
        {
            for (var column = 0; column < map.Size.Width; column++)
            {
                for (var direction = 0; direction < 3; direction++)
                {
                    var (dx, dy) = steps[direction];
                    if (map.At(column, row).Owner != map.At(column + dx, row + dy).Owner)
                    {
                        expected.Add((column, row, (RoadDirection)direction));
                    }
                }
            }
        }

        var edges = Edges(map);

        expected.Should().NotBeEmpty();
        edges.Should().BeEquivalentTo(expected);
        // The castle-to-flag road lies inside the territory.
        edges.Should().NotContain((20, 20, RoadDirection.SouthEast));
    }

    [TestMethod]
    public void APostHasTheSlopeAndGroundOfTheRoadStripOfItsEdge()
    {
        var map = Blank();
        map.At(10, 10).Owner = Owner.Player(0);
        map.At(10, 10).Height = 3;
        map.At(11, 10).Height = 1;
        map.At(10, 9).Height = 2;
        map.At(10, 9).Upper = new Terrain { Code = 12 };
        map.At(10, 10).Lower = new Terrain { Code = 6 };

        var post = EdgeTerms.Posts(map).Single(post => post is { Column: 10, Row: 10, Direction: RoadDirection.East });

        // East: three times the east node's height less the node's, plus the north node's, less the south-east node's.
        post.Slope.Should().Be(3 * (1 - 3) + 2 - 0);
        post.Ground.Code.Should().Be(12);
        // The anchor is one pixel left of the middle of the edge and 4 above it, at the edge's mean height.
        var (x, y) = Camera.NodePosition(10, 10);
        post.X.Should().Be(x + Camera.NodeSpacing / 2 - 1);
        post.Y.Should().Be(y - 4 - 2 * (3 + 1));
    }
}
