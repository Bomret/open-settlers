namespace OpenSettlers.Domain;

/// <summary>
/// Elapsed time on the game clock, the original's 16-bit count of clock units that wraps every 8,192 ticks (ADR 0005). Only
/// <see cref="Since"/> subtracts two game-clock values, so no rule reasons about the wrap itself.
/// </summary>
public static class ClockUnits
{
    /// <summary>
    /// The clock units from <paramref name="stamp"/> to <paramref name="now"/>, as the unsigned 16-bit difference the original
    /// takes (0 to 65,535). A stamp ahead of the clock reads as almost a whole wrap.
    /// </summary>
    public static ushort Since(ushort now, ushort stamp) => (ushort)(now - stamp);
}
