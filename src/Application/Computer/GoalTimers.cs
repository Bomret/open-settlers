namespace OpenSettlers.Application.Computer;

/// <summary>
/// The threshold decay of a computer player's 25 goal timers (<c>0x42a74a</c> with <c>0x42a7ac</c>, <c>docs/rules/computer-executor.md</c>, "The
/// threshold decay"): at phase 32, while the clock runs, each timer takes a share of the clock units elapsed since the last call, saturating at 0xffff.
/// Only a computer player's timers change, so a game without one is unchanged.
/// </summary>
public static class GoalTimers
{
    // The shift of the elapsed units each timer takes (0x42a8c1 to 0x42ab91): 3 is an eighth, 1 a half, -1 twice.
    static readonly int[] Shifts = [3, 2, 4, 3, 1, 1, 1, 1, 2, 3, -1, 2, 2, 2, 2, 2, 2, 2, 3, 2, 2, 2, 2, -1, 2];

    /// <summary>
    /// Takes the clock units elapsed since the decay last ran off the build task's threshold (to 0), refills it from the player's owned nodes and
    /// weight counter, and raises the timers by their shares.
    /// </summary>
    /// <param name="fields">The computer player's fields.</param>
    /// <param name="elapsed">The clock units elapsed.</param>
    /// <param name="owned">The player's owned nodes (<c>+0x112</c>).</param>
    /// <param name="weight">The player's weight counter (<c>+0x116</c>, <see cref="PlayerBlocks.Weight"/>).</param>
    public static void Decay(OpponentFields fields, int elapsed, uint owned, uint weight)
    {
        var units = elapsed & 0xffff;
        // 0x42a7e8: the build task's threshold falls by the units, to 0.
        fields.BuildThreshold = (ushort)System.Math.Max(fields.BuildThreshold - units, 0);
        Refill(fields, owned, weight);
        for (var timer = 0; timer < Shifts.Length; timer++)
        {
            var share = Shifts[timer] < 0 ? (units << 1) & 0xffff : units >> Shifts[timer];
            fields.GoalTimers[timer] = (ushort)System.Math.Min(fields.GoalTimers[timer] + share, ushort.MaxValue);
        }
    }

    // 0x42a801 to 0x42a860: with a weight counter that is not 0, the quotient of the owned nodes times 128 (32 bits, the high bits lost) by the
    // counter's low word, as a 16-bit division, below 0x400 lifts the threshold to the quotient's complement in ten bits times 64, where that
    // is higher. The original's 16-bit division faults where its quotient does not fit 16 bits or the divisor is 0: a case the engine skips
    // (**departure**; a computer player owning 512 nodes per weight unit, or a counter that is a multiple of 0x10000).
    static void Refill(OpponentFields fields, uint owned, uint weight)
    {
        if (weight == 0)
        {
            return;
        }

        var divisor = weight & 0xffff;
        var dividend = owned << 7;
        if (divisor == 0 || (dividend >> 16) >= divisor)
        {
            return;
        }

        var quotient = (ushort)(dividend / divisor);
        if (quotient < 0x400)
        {
            var level = (ushort)((quotient ^ 0x3ff) << 6);
            if (level >= fields.BuildThreshold)
            {
                fields.BuildThreshold = level;
            }
        }
    }
}
