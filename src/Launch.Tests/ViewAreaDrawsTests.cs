using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests;

// A view draws the area it shows and not the whole map, so the area's terms must be the whole map's terms of its nodes, in the same order. The
// game is a played one with three computer players on the basic set, which holds buildings, sites, goods, roads, borders, and settlers.
[TestClass]
public sealed class ViewAreaDrawsTests
{
    static readonly Lazy<Game> Played = new(() =>
    {
        var game = SeededOpponentsTests.Started(
            ComputerOpponentLayoutTests.Basic(),
            "3:40:40:40,8:40:40:40,5:40:40:40"
        );
        while (game.TickCount < 9000)
        {
            game.Tick();
        }

        return game;
    });

    // Areas in the middle of the map, over each seam, and over the whole map, each with its margin.
    static List<ViewArea> Areas(Map map)
    {
        var areas = new List<ViewArea>();
        foreach (var (x, y, width, height) in new[] { (500, 300, 200, 120), (0, 0, 200, 120), (1000, 630, 90, 60) })
        {
            var camera = new Camera(map.Size);
            camera.Move(x, y);
            areas.Add(ViewArea.Around(camera, map.Size, width, height, reach: 30, slack: 10));
        }

        return [.. areas, ViewArea.Whole(map.Size)];
    }

    // The column of the node a term hangs from: no term of an object or a building lies half a node away from it.
    static bool IsOf(ViewArea area, ObjectTerm term) =>
        area.Holds((int)Math.Round((term.X + term.Row * Camera.RowLean) / (double)Camera.NodeSpacing), term.Row);

    [TestMethod]
    public void TheObjectsOfAnAreaAreTheWholeMapsObjectsOfItsNodesInTheirOrder()
    {
        var game = Played.Value;
        List<ObjectTerm> Terms(ViewArea? area) =>
            ObjectDraws.Of(
                game.Map,
                game.Players.CastleOf(0),
                game.Buildings,
                ObjectDraws.FlagGoodsOf(game),
                game.Clock.Now,
                game.Clock.Now,
                catalog: game.Tables.Catalog,
                otherCastles: ObjectDraws.OtherCastlesOf(game),
                area: area
            );
        var whole = Terms(null);

        whole.OfType<BuildingDraw>().Should().HaveCountGreaterThan(5);
        whole.OfType<GoodAtFlag>().Should().NotBeEmpty();
        foreach (var area in Areas(game.Map))
        {
            Terms(area).Should().Equal(whole.Where(term => IsOf(area, term)));
        }
    }

    [TestMethod]
    public void TheRipplesOfAnAreaAreTheWholeMapsRipplesOfItsNodesInTheirOrder()
    {
        var map = Played.Value.Map;
        var whole = ObjectDraws.WaterOf(map, 40);

        whole.Should().NotBeEmpty();
        foreach (var area in Areas(map))
        {
            ObjectDraws
                .WaterOf(map, 40, area)
                .Should()
                .Equal(whole.Where(ripple => area.Holds(ripple.Tile % map.Size.Width, ripple.Row)));
        }
    }

    [TestMethod]
    public void TheSettlersOfAnAreaAreTheOnesOnItsNodes()
    {
        var game = Played.Value;
        var figures = new SettlerFigures(
            OpenSettlersWalkSteps.Load(PythonTool.InRepo("content", "basic")),
            game.Tables.Figures
        );

        figures.Draws(game.Map, game.Settlers, game.Clock.Now).Should().NotBeEmpty();
        foreach (var area in Areas(game.Map))
        {
            figures
                .Draws(game.Map, game.Settlers, game.Clock.Now, area)
                .Should()
                .Equal(
                    figures.Draws(
                        game.Map,
                        [.. game.Settlers.Where(settler => area.Holds(settler.X, settler.Y))],
                        game.Clock.Now
                    )
                );
        }
    }

    [TestMethod]
    public void TheBuildMarkersOfAnAreaAreTheWholeMapsMarkersOfItsNodesInTheirOrder()
    {
        // The person needs a castle: without one the markers show castle sites alone, and the played game has none left.
        var game = ComputerOpponentLayoutTests.Started(
            ComputerOpponentLayoutTests.Basic(),
            Layout.ReadFile(Path.Combine(LayoutFiles.Folder(), "computer-opponent.jsonc"))
        );
        var whole = BuildMarkerDraws.Of(game, 0);

        whole.Should().NotBeEmpty();
        foreach (var area in Areas(game.Map))
        {
            BuildMarkerDraws
                .Of(game, 0, area)
                .Should()
                .Equal(whole.Where(marker => area.Holds(marker.Column, marker.Row)));
        }
    }

    [TestMethod]
    public void TheBorderPostsAndTheRoadsOfAnAreaAreTheWholeMapsOfItsNodesInTheirOrder()
    {
        var map = Played.Value.Map;
        var whole = EdgeTerms.Posts(map);

        whole.Should().NotBeEmpty();
        foreach (var area in Areas(map))
        {
            EdgeTerms.Posts(map, area).Should().Equal(whole.Where(post => area.Holds(post.Column, post.Row)));
        }

        EdgeTerms.Strips(map).Should().NotBeEmpty();
        foreach (var area in Areas(map))
        {
            // A strip names no node, so the whole map with the roads of the area's nodes alone gives the strips to expect.
            var expected = new Map(Played.Value.State().Map);
            for (var index = 0; index < expected.Count; index++)
            {
                if (!area.Holds(index % map.Size.Width, index / map.Size.Width))
                {
                    expected.At(index).Roads = default;
                }
            }

            EdgeTerms.Strips(map, area).Should().Equal(EdgeTerms.Strips(expected));
        }
    }
}
