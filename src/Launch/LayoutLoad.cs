using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using OpenSettlers.Domain;

namespace OpenSettlers.Launch;

/// <summary>The launch-time load of the layout file <c>--layout</c> names (<see cref="LaunchArgs.Layout"/>).</summary>
public static class LayoutLoad
{
    /// <summary>
    /// Reads the layout file at <paramref name="path"/>. Returns 0 and the layout when it loads. Returns
    /// <see cref="LaunchArgs.BadArgumentExitCode"/> and a message of the form <c>ERROR file: entry: reason</c> (one
    /// problem after another, joined by <c>; </c>) when the path is empty, the file is missing, cannot be read, or fails to load.
    /// </summary>
    public static int Run(string path, [NotNullWhen(true)] out Layout? layout, [NotNullWhen(false)] out string? message)
    {
        var read = Layout.ReadFile(path);
        layout = read.Layout;
        if (layout is not null)
        {
            message = null;

            return 0;
        }

        message = $"ERROR {string.Join("; ", read.Problems)}";

        return LaunchArgs.BadArgumentExitCode;
    }

    /// <summary>
    /// Starts <paramref name="game"/> from <paramref name="layout"/>: builds its entries (<see cref="Layout.Apply"/>).
    /// Returns 0 and the game when every entry was built, or when there is no layout. Returns
    /// <see cref="LaunchArgs.BadArgumentExitCode"/>, no game, and the message <c>ERROR file: entry: reason</c> when the
    /// game refuses an entry: the run shows nothing of that game.
    /// </summary>
    public static int Start(Layout? layout, Game game, out Game? started, out string? message)
    {
        if (layout?.Apply(game) is { } problem)
        {
            started = null;
            message = $"ERROR {problem}";

            return LaunchArgs.BadArgumentExitCode;
        }

        started = game;
        message = null;

        return 0;
    }

    /// <summary>
    /// Builds the game of a played run over <paramref name="tables"/> and <paramref name="map"/>, as the game view does (every pass turns,
    /// the castle hands its goods out, and new settlers come), and starts it from <paramref name="layout"/> as
    /// <see cref="Start(Layout, Game, out Game, out string)"/> does. A player whose castle entry names no start stock level takes
    /// <paramref name="stockLevel"/>, and one whose entry names no settler rate takes <paramref name="settlerRate"/>. A game without a layout
    /// holds player 0 and the computer players <paramref name="opponents"/> names, each at the level and the rate its setup names; a layout names
    /// its own players.
    /// </summary>
    public static int Start(
        Layout? layout,
        RuleTables tables,
        Map map,
        int stockLevel,
        int settlerRate,
        IReadOnlyList<PlayerSetup> opponents,
        out Game? started,
        out string? message
    ) =>
        Start(
            layout,
            GameFactory.Create(
                tables,
                map,
                stockLevel,
                everyPassTurns: true,
                handsOutGoods: true,
                settlerSupply: true,
                settlerRate: settlerRate,
                setup: layout?.Setup ?? new GameStart { Players = [.. GameStart.Default.Players, .. opponents] }
            ),
            out started,
            out message
        );
}
