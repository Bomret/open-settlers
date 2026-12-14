using OpenSettlers.Simulation;

namespace OpenSettlers.MapView;

/// <summary>
/// The seed bar's time in the game view: the game time of the ticks run, and the tick count beside it. Both writers of the
/// seed bar, after a fast-forward and on each frame, take their text from here.
/// </summary>
public static class SeedBarTime
{
    /// <summary>The seed bar's time after <paramref name="tickCount"/> ticks, as <c>Time 1:20.00 (tick 1000)</c>.</summary>
    public static string Of(long tickCount) => $"Time {GameTime.Moment(tickCount)}";
}
