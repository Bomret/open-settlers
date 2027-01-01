using OpenSettlers.Domain;

namespace OpenSettlers.MapView.PlayRuns;

/// <summary>
/// <c>reload</c>: takes the full state of the running game (<see cref="Game.State"/>) and goes on in a game restored from it, as a save and its load do.
/// </summary>
public sealed record ReloadStep : PlayStep
{
    /// <summary>
    /// Restores <paramref name="restored"/> from the state of <paramref name="game"/>. A view with no game view (the map view) or no game refuses the
    /// step; null when the game is restored, else the problem.
    /// </summary>
    public string? Apply(Game? game, bool gameView, out Game? restored)
    {
        restored = gameView && game is not null ? GameFactory.Restore(game.Tables, game.State()) : null;

        return !gameView ? "reload needs the game view, use --game-view"
            : game is null ? "reload: no game is running"
            : null;
    }
}
