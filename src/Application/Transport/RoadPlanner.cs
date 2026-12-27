using System.Collections.Generic;

namespace OpenSettlers.Application.Transport;

/// <summary>
/// Where a road would stand if the player drew it from the flag on a node along directions, as the original's road drawing
/// judges it (<see cref="RoadBuilding"/>). It changes nothing, so an interface can call it after each step it draws. The game holds one
/// for each player; the view's is player 0's.
/// </summary>
public sealed class RoadPlanner(RuleTables tables, Map map, PlayerBlocks players, int player)
{
    /// <summary>The road is refused, still open, or reaching a flag and accepted; refused before the castle stands.</summary>
    /// <param name="x">The column of the flag the road starts at.</param>
    /// <param name="y">The row of that flag.</param>
    /// <param name="directions">The direction of each step.</param>
    /// <param name="flagAtEnd">Whether the last step is judged as reaching a flag, for a road whose far flag is not placed yet.</param>
    public RoadStatus Check(int x, int y, IReadOnlyList<int> directions, bool flagAtEnd = false) =>
        !players.HasCastle(player)
            ? RoadStatus.Refused
            : RoadBuilding
                .Walk(tables, map, x, y, directions, keep: false, player: player, flagAtEnd: flagAtEnd)
                .Status;

    /// <summary>The road the directions draw from the flag on the node, with the status of the drawing; no road before the castle stands.</summary>
    public (RoadStatus Status, Road? Road) Plan(int x, int y, IReadOnlyList<int> directions) =>
        !players.HasCastle(player)
            ? (RoadStatus.Refused, null)
            : RoadBuilding.Walk(tables, map, x, y, directions, keep: true, player: player);

    /// <summary>
    /// The road cursor's verdict of each of the six directions at the end of the road the directions draw from the flag on
    /// the node (<see cref="RoadBuilding.Verdicts"/>); <see cref="Check"/> stays the click's judgment. Every direction is
    /// blocked before the castle stands.
    /// </summary>
    public IReadOnlyList<RoadCursorVerdict> Verdicts(int x, int y, IReadOnlyList<int> directions) =>
        !players.HasCastle(player)
            ? new RoadCursorVerdict[6]
            : RoadBuilding.Verdicts(tables, map, x, y, directions, player);
}
