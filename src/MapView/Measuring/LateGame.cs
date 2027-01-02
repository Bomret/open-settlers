using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.MapView.Measuring;

/// <summary>
/// The orders player 0 gives in a measurement (<see cref="Measurement"/>). They reach the game as commands, as a player's clicks do
/// (INV-0016), and depend on the game alone, so the same start gives the same game (INV-0002).
/// </summary>
public static class LateGame
{
    /// <summary>
    /// The command that places player 0's castle on the castle site nearest the middle of the map, so that four players play where
    /// three computer players do; null where the map holds no site for it.
    /// </summary>
    public static Command? CastleCommand(Game game)
    {
        var size = game.Map.Size;

        return Nearest(game, size.Width / 2, size.Height / 2, site => site.IsCastleSite) is { } at
            ? Order(game, CommandKind.PlaceCastle, at)
            : null;
    }

    /// <summary>
    /// The command that places a woodcutter's hut on the free site nearest player 0's castle; null where the castle does not stand or
    /// its land holds no site.
    /// </summary>
    public static Command? BuildingCommand(Game game) =>
        game.Players.CastleOf(0) is { } castle
        && Nearest(game, castle.X, castle.Y, site => site.Site.FitsSmall() && site.Node.NeedsFlagSouthEast()) is { } at
            ? Order(game, CommandKind.PlaceBuilding, at) with
            {
                Building = BuildingType.Woodcutter,
            }
            : null;

    /// <summary>
    /// The command that builds the shortest road from the flag of player 0's last building to another flag; null where there is no such
    /// building or no road from it.
    /// </summary>
    public static Command? RoadCommand(Game game)
    {
        if (game.Buildings.LastOrDefault(building => building is { Player: 0, IsFree: false }) is not { } last)
        {
            return null;
        }

        var start = game.Flags[last.Flag];
        var size = game.Map.Size;
        var seen = new HashSet<(int X, int Y)> { (start.X, start.Y) };
        var open = new Queue<((int X, int Y) End, int[] Directions)>([((start.X, start.Y), [])]);
        while (open.TryDequeue(out var road))
        {
            for (var direction = 0; direction < RoadBuilding.Steps.Count; direction++)
            {
                var (dx, dy) = RoadBuilding.Steps[direction];
                var end = (X: (road.End.X + dx) & (size.Width - 1), Y: (road.End.Y + dy) & (size.Height - 1));
                if (!seen.Add(end))
                {
                    continue;
                }

                int[] directions = [.. road.Directions, direction];
                switch (game.RoadPlanner.Check(start.X, start.Y, directions))
                {
                    case RoadStatus.Complete:
                        return Order(game, CommandKind.BuildRoad, (start.X, start.Y)) with { Directions = directions };
                    case RoadStatus.Open:
                        open.Enqueue((end, directions));
                        break;
                }
            }
        }

        return null;
    }

    static Command Order(Game game, int kind, (int X, int Y) at) =>
        new()
        {
            Tick = game.TickCount,
            Player = 0,
            Kind = kind,
            X = at.X,
            Y = at.Y,
        };

    // The node player 0 may build on that lies the fewest columns and rows from the node given, the first in row-major order among equals.
    static (int X, int Y)? Nearest(Game game, int column, int row, Func<BuildSiteResult, bool> fits)
    {
        (int X, int Y)? nearest = null;
        var least = int.MaxValue;
        var hasCastle = game.Players.HasCastle(0);
        for (var y = 0; y < game.Map.Size.Height; y++)
        {
            for (var x = 0; x < game.Map.Size.Width; x++)
            {
                var distance = Math.Abs(x - column) + Math.Abs(y - row);
                if (
                    distance < least
                    && fits(BuildSite.Evaluate(game.Tables, game.Map, x, y, 0, hasCastle, game.Buildings))
                )
                {
                    least = distance;
                    nearest = (x, y);
                }
            }
        }

        return nearest;
    }
}
