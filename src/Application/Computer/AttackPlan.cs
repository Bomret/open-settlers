using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The arithmetic of the computer opponent's attack task (<c>0x46c262</c>, <c>docs/rules/computer-attack.md</c>): the chance to attack, the weights
/// of the nine attack goals and the pick between them, and the count of knights to send. Every step keeps the width of the original's registers:
/// words wrap or saturate where the original's do.
/// </summary>
public static class AttackPlan
{
    /// <summary>The number of attack goals (the goals 26 to 34).</summary>
    public const int Goals = GoalLists.LastAttack - GoalLists.FirstAttack + 1;

    /// <summary>The words of the table of chances, one for each military level 0 to 16 (<c>0x46c240</c>).</summary>
    public const int Levels = 17;

    /// <summary>
    /// The chance the task attacks, as a word the draw must stay below (<c>0x46c26c</c> to <c>0x46c3fc</c>), or null where the strength ratio is
    /// <c>0x8000</c> or more and the task attacks without a draw.
    /// </summary>
    /// <param name="ratio">The strength ratio (the word <c>+0x186</c>).</param>
    /// <param name="level">The military level the settings task found (the word <c>+0x1aa</c>), 0 to 16.</param>
    /// <param name="knights">The player's knights of each level 0 to 4 (the words <c>-0xe</c> to <c>-6</c>).</param>
    /// <param name="threshold">The word <c>+0x1ae</c>, which the intelligence sets.</param>
    /// <param name="characterWord">The character's word <c>+0x192</c>.</param>
    /// <param name="chances">The table at <c>0x46c240</c>.</param>
    public static ushort? Chance(
        int ratio,
        int level,
        IReadOnlyList<int> knights,
        int threshold,
        ushort characterWord,
        IReadOnlyList<ushort> chances
    )
    {
        var word = (ushort)ratio;
        if (word >= 0x8000)
        {
            return null;
        }

        // The ratio is halved below 0x2000, and above it the part past 0x2000 counts double on top of 0x1000.
        var scaled = word >= 0x2000 ? (ushort)(((word - 0x2000) * 2) + 0x1000) : (ushort)(word >> 1);
        var chance = (ulong)scaled * chances[level] >> 12;
        if (chance >= 0x10000)
        {
            chance = uint.MaxValue;
        }

        // The high-level knights: 8 for each of the levels 4 and 3, 4 for level 2, 1 for level 1, the sum held to a word. The first sum wraps.
        var high = (ushort)((ushort)knights[4] + (ushort)knights[3]);
        var weight = Math.Min((high * 8L) + ((ushort)knights[2] * 4L) + (ushort)knights[1], 0xffff);
        if (weight < 0x100)
        {
            chance = (ushort)chance * (ulong)weight >> 8;
        }

        var intelligence = (ushort)((((0xffff - (ushort)threshold) & 0xffff) >> 1) + 0x8000);
        var doubled = Math.Min((ulong)(ushort)chance * intelligence * 2, uint.MaxValue);
        var third = (ushort)(doubled >> 16) * (uint)characterWord >> 16;

        return (ushort)Math.Min(third * 2, 0xffff);
    }

    /// <summary>
    /// The weight of each attack goal for the pick (<c>0x46c403</c> to <c>0x46c6d0</c>): the greatest score of its list, the goals 5 to 8 scaled by
    /// the player's stock words, and a goal the character allows counted four times.
    /// </summary>
    /// <param name="greatest">The greatest score of each of the nine lists.</param>
    /// <param name="stock">The stock words <c>+0x3ae</c>, <c>+0x3b0</c>, <c>+0x3b4</c>, and <c>+0x3b6</c>, in that order.</param>
    /// <param name="mask">The character's word <c>+0x194</c>: bit g allows the attack goal g.</param>
    public static ushort[] Weights(IReadOnlyList<ushort> greatest, IReadOnlyList<ushort> stock, ushort mask)
    {
        var weights = new ushort[Goals];
        for (var goal = 0; goal < Goals; goal++)
        {
            weights[goal] = greatest[goal];
        }

        var (a3ae, a3b0, a3b4, a3b6) = (stock[0], stock[1], stock[2], stock[3]);
        weights[5] = Scale(weights[5], (ushort)(Limit(Floor((ushort)((a3b4 >> 1) + 0x64) - a3b6)) + 0x32), 6);
        weights[6] = Scale(weights[6], Limit(Floor(Math.Min(a3b4 + 0x64, 0xffff) - a3b0)), 6);
        weights[7] = Scale(weights[7], Limit(Floor(Math.Min(Math.Min(a3b0 + a3b6, 0xffff) + 0x32, 0xffff) - a3b4)), 5);
        weights[8] = Scale(weights[8], Math.Min(a3ae, (ushort)0x12c), 5);
        for (var goal = 0; goal < Goals; goal++)
        {
            if ((mask & (1 << goal)) != 0)
            {
                weights[goal] = (ushort)Math.Min(weights[goal] * 4, 0xffff);
            }
        }

        return weights;
    }

    // A stock sum held to 0x190 (0x46c4a6 and its siblings).
    static ushort Limit(int value) => (ushort)Math.Min(value, 0x190);

    // A word difference that stops at 0.
    static int Floor(int value) => Math.Max(value, 0);

    // The scorer's factor shifted left, times the weight, over 4096, held to a word.
    static ushort Scale(ushort weight, int factor, int shift) =>
        (ushort)Math.Min(((ulong)(ushort)(factor << shift) * weight) >> 12, 0xffff);

    /// <summary>
    /// The attack goal the task works on (<c>0x46c6d0</c> to <c>0x46c852</c>), 0 to 8, or null where the survey takes the turn. A draw with its
    /// lowest bit set takes the goal of the greatest weight, the first of equals, and any other draw picks by the weights, from a number the draw
    /// scales to their sum (the weights are halved while their sum carries past a word).
    /// </summary>
    public static int? Pick(ushort[] weights, ushort draw)
    {
        if ((draw & 1) != 0)
        {
            var best = 0;
            var greatest = 0;
            for (var goal = 0; goal < Goals; goal++)
            {
                if (weights[goal] > greatest)
                {
                    greatest = weights[goal];
                    best = goal;
                }
            }

            return greatest == 0 ? null : best;
        }

        int sum;
        while ((sum = weights.Sum(weight => weight)) > 0xffff)
        {
            for (var goal = 0; goal < Goals; goal++)
            {
                weights[goal] >>= 1;
            }
        }

        if (sum == 0)
        {
            return null;
        }

        var number = (ushort)((sum * draw) >> 16);
        var total = 0;
        for (var goal = 0; goal < Goals; goal++)
        {
            total += weights[goal];
            if (number < total)
            {
                return goal;
            }
        }

        return Goals;
    }

    /// <summary>
    /// The count of knights to send against the target (<c>0x46cb6e</c> to <c>0x46ceb3</c>), or null where the original sends none: it has no knight,
    /// or its divisions would fault.
    /// </summary>
    /// <param name="defenders">The weight of the knights in the target: 2 to the power of each one's level.</param>
    /// <param name="castle">Whether the target is a castle, which counts its defenders twice.</param>
    /// <param name="morale">The player's morale (the word <c>+0x184</c>).</param>
    /// <param name="characterWord">The character's word <c>+0x190</c>.</param>
    /// <param name="strength">The player's knight strength (the dword <c>+0x11a</c>).</param>
    /// <param name="knights">The player's knights of each level 0 to 4.</param>
    public static int? Count(
        int defenders,
        bool castle,
        int morale,
        ushort characterWord,
        long strength,
        IReadOnlyList<int> knights
    )
    {
        var held = (ushort)(castle ? defenders * 2 : defenders);
        if (morale == 0)
        {
            return null;
        }

        // The original divides in 16 bits: a quotient past a word faults, which no game of the engine reaches (a stand-in: it sends none).
        var quotient = ((uint)held << 14) / (ushort)morale;
        if (quotient > 0xffff)
        {
            return null;
        }

        var scaled = (short)(quotient * characterWord >> 16);
        if (scaled == 0)
        {
            scaled = 1;
        }

        var total = (ushort)(knights[0] + knights[1] + knights[2] + knights[3] + knights[4]);
        if (total == 0)
        {
            return null;
        }

        var average = ((uint)strength << 4) / total;
        if (average is 0 or > 0xffff)
        {
            return null;
        }

        var count = (((uint)(int)scaled << 4) / average) + 1;

        return count > 0xffff ? null : (ushort)count;
    }
}
