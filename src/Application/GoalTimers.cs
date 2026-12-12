namespace OpenSettlers.Simulation;

/// <summary>
/// The threshold decay of a computer player's 25 goal timers (<c>0x42a74a</c> with <c>0x42a7ac</c>, <c>docs/rules/computer-executor.md</c>, "The
/// threshold decay"): at phase 32, while the clock runs, each timer takes a share of the clock units elapsed since the last call, saturating at 0xffff.
/// Only a computer player's timers change, so a game without one is unchanged.
/// </summary>
public static class GoalTimers
{
    // The shift of the elapsed units each timer takes (0x42a8c1 to 0x42ab91): 3 is an eighth, 1 a half, -1 twice.
    static readonly int[] Shifts = [3, 2, 4, 3, 1, 1, 1, 1, 2, 3, -1, 2, 2, 2, 2, 2, 2, 2, 3, 2, 2, 2, 2, -1, 2];

    /// <summary>Raises the timers by the clock units elapsed since the decay last ran.</summary>
    public static void Decay(OpponentFields fields, int elapsed)
    {
        var units = elapsed & 0xffff;
        // 0x42a7e8: the build task's threshold falls by the units, to 0. The part that refills it from the counters +0x112 and +0x116 (0x42a801 to
        // 0x42a860) is not ported: the engine holds no +0x116.
        fields.BuildThreshold = (ushort)System.Math.Max(fields.BuildThreshold - units, 0);
        for (var timer = 0; timer < Shifts.Length; timer++)
        {
            var share = Shifts[timer] < 0 ? (units << 1) & 0xffff : units >> Shifts[timer];
            fields.GoalTimers[timer] = (ushort)System.Math.Min(fields.GoalTimers[timer] + share, ushort.MaxValue);
        }
    }
}
