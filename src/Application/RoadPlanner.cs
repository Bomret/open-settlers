using System.Collections.Generic;

namespace OpenSettlers.Simulation;

/// <summary>
/// Where a road would stand if the storage's player drew it from the flag on a node along directions, as the original's road drawing
/// judges it (<see cref="RoadBuilding"/>). It changes nothing, so an interface can call it after each step it draws. The game holds one
/// for each player; the view's is player 0's.
/// </summary>
public sealed class RoadPlanner(RuleTables tables, Map map, CastleStock castle)
{
    /// <summary>The road is refused, still open, or reaching a flag and accepted; refused before the castle stands.</summary>
    public RoadStatus Check(int x, int y, IReadOnlyList<int> directions) =>
        castle.Castle is null
            ? RoadStatus.Refused
            : RoadBuilding.Walk(tables, map, x, y, directions, keep: false, player: castle.Player).Status;

    /// <summary>The road the directions draw from the flag on the node, with the status of the drawing; no road before the castle stands.</summary>
    public (RoadStatus Status, Road? Road) Plan(int x, int y, IReadOnlyList<int> directions) =>
        castle.Castle is null
            ? (RoadStatus.Refused, null)
            : RoadBuilding.Walk(tables, map, x, y, directions, keep: true, player: castle.Player);

    /// <summary>
    /// The road cursor's verdict of each of the six directions at the end of the road the directions draw from the flag on
    /// the node (<see cref="RoadBuilding.Verdicts"/>); <see cref="Check"/> stays the click's judgment. Every direction is
    /// blocked before the castle stands.
    /// </summary>
    public IReadOnlyList<RoadCursorVerdict> Verdicts(int x, int y, IReadOnlyList<int> directions) =>
        castle.Castle is null
            ? new RoadCursorVerdict[6]
            : RoadBuilding.Verdicts(tables, map, x, y, directions, castle.Player);
}
