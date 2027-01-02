namespace OpenSettlers.MapView.Panels;

/// <summary>
/// The seed bar's time in the game view: the game time of the ticks run, and the tick count beside it. Both writers of the
/// seed bar, after a fast-forward and on each frame, take their text from here.
/// </summary>
public static class SeedBarTime
{
    /// <summary>
    /// The seed bar's time after <paramref name="tickCount"/> ticks, as <c>Time 1:20.00 (tick 1000)</c>, and <c>Paused</c> after it
    /// while the game is paused.
    /// </summary>
    public static string Of(long tickCount, bool paused) =>
        $"Time {GameTime.Moment(tickCount)}{(paused ? " Paused" : "")}";
}
