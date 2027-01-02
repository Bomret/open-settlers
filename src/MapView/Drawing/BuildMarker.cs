using System.Collections.Generic;

namespace OpenSettlers.MapView.Drawing;

/// <summary>
/// The rule that picks the build marker for the build-site evaluator's judgment of a node, as the original's
/// <c>0x450d85</c> picks it (<c>docs/rules/build-sites.md</c>, "The build-site overlay").
/// </summary>
public static class BuildMarkers
{
    /// <summary>
    /// The marker for <paramref name="result"/>, or null where the original draws none: a node that was not judged, a
    /// site of none, and the evaluator's default result. A node on a road with any other site shows a flag. Any other
    /// node shows the marker of its site: a flag, a mine, a small building, and a large building for the large site and
    /// for the castle site. A node with a flag south-east and the flag site shows a flag although the flag click refuses that node
    /// (<see cref="BuildSiteResult.AllowsFlag"/>).
    /// </summary>
    public static BuildMarker? Of(BuildSiteResult result) =>
        !result.IsSite ? null
        : result.Node == NodeStanding.OnRoad ? BuildMarker.Flag
        : result.Site switch
        {
            SiteClass.Flag => BuildMarker.Flag,
            SiteClass.Mine => BuildMarker.Mine,
            SiteClass.Small => BuildMarker.Small,
            _ => BuildMarker.Large,
        };
}

/// <summary>
/// The build-site overlay of a game (<c>docs/rules/build-sites.md</c>, "The build-site overlay"): the marker of every node
/// of the map for the view's player, judged by <see cref="BuildSite.Evaluate"/> once per node. Before the player's castle
/// stands it judges for a player without a castle, so the castle sites show the large-building marker; after, only the
/// player's territory shows markers. Reading the markers changes nothing in the game.
/// </summary>
public static class BuildMarkerDraws
{
    /// <summary>
    /// The markers of every node of <paramref name="game"/>'s map for <paramref name="player"/>, in row-major order, each
    /// at its node raised by the node's height times <see cref="TerrainTriangles.HeightStep"/>; a node the original marks
    /// with nothing has no draw. Only the nodes of <paramref name="area"/> are judged; the whole map without one.
    /// </summary>
    public static List<BuildMarkerDraw> Of(Game game, int player, ViewArea? area = null)
    {
        var map = game.Map;
        var hasCastle = game.Players.HasCastle(0);
        var shown = area ?? ViewArea.Whole(map.Size);
        var draws = new List<BuildMarkerDraw>();
        for (var row = 0; row < map.Size.Height; row++)
        {
            foreach (var column in shown.Columns(row))
            {
                var judged = BuildSite.Evaluate(game.Tables, map, column, row, player, hasCastle, game.Buildings);
                if (BuildMarkers.Of(judged) is not { } marker)
                {
                    continue;
                }

                var (x, y) = Camera.NodePosition(column, row);
                draws.Add(
                    new BuildMarkerDraw
                    {
                        Row = row,
                        X = x,
                        Y = y - map.At(column, row).Height * TerrainTriangles.HeightStep,
                        Column = column,
                        Marker = marker,
                    }
                );
            }
        }

        return draws;
    }
}
