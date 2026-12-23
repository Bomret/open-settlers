using System;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The attack scorers of a computer player's survey (<c>Ai_RunActions</c>, <c>0x4754b0</c>, and its nine scorers <c>0x47556e</c> to <c>0x4760b4</c>,
/// <c>docs/rules/computer-survey.md</c>, "The attack scorers"). For the node of an enemy military building, each scorer weighs the counters the
/// ring searches left and records the product for its goal, 26 to 34, unless the score is 0.
/// </summary>
public static class AttackScorers
{
    // A scorer: the counters it adds (each by its byte offset, read over the four arrays as ((a3 * 2 + a2) * 2 + a1) * 2 + a0), the largest the
    // sum may be, the shift and the sum the clamped value takes, whether the evaluator runs first, and a counter of array 2 added to the sum.
    sealed class Scorer
    {
        public required int[] Offsets { get; init; }

        public required int Cap { get; init; }

        public required int Shift { get; init; }

        public required ushort Add { get; init; }

        public bool Evaluates { get; init; } = true;

        public int Extra { get; init; } = -1;
    }

    static readonly Scorer[] Scorers =
    [
        new()
        {
            Offsets = [0x16, 0x18, 0x2e, 0x32],
            Cap = 0xc7,
            Shift = 8,
            Add = 0x37ff,
        },
        new()
        {
            Offsets = [0x16, 0x18, 0x2e, 0x30, 0xe, 0x1c, 0x2c],
            Cap = 0x18f,
            Shift = 7,
            Add = 0x37ff,
        },
        new()
        {
            Offsets = [0x16, 0x1a, 0x38],
            Cap = 0xc7,
            Shift = 8,
            Add = 0x37ff,
            Evaluates = false,
        },
        new()
        {
            Offsets = [0xc, 0x22, 0x24, 0x26, 0x28, 0x2a],
            Cap = 0x18f,
            Shift = 7,
            Add = 0x37ff,
        },
        new()
        {
            Offsets = [0xe, 0x12, 0x1c, 0x14],
            Cap = 0xc7,
            Shift = 8,
            Add = 0x37ff,
        },
        new()
        {
            Offsets = [0x42, 0x1a],
            Cap = 0x7c,
            Shift = 9,
            Add = 0x5ff,
        },
        new()
        {
            Offsets = [0x44, 0x18],
            Cap = 0xf9,
            Shift = 8,
            Add = 0x5ff,
        },
        new()
        {
            Offsets = [0x46, 0x16],
            Cap = 0x1f3,
            Shift = 7,
            Add = 0x5ff,
        },
        new()
        {
            Offsets = [0x48, 0x14],
            Cap = 0xf9,
            Shift = 8,
            Add = 0x5ff,
            Extra = 0x40,
        },
    ];

    /// <summary>
    /// Runs the nine scorers for the node (<paramref name="x"/>, <paramref name="y"/>) and records each score that is not 0 in the list of its goal
    /// (26 to 34). The scorer of goal 28 starts from the score the scorer before it left, as the original's does, and the others from the evaluator.
    /// </summary>
    public static void Run(OpponentCounters counters, GoalLists goals, int x, int y)
    {
        // The running product (the register at +0x1c): each step multiplies its low word, and the product's halves swap.
        var product = uint.MaxValue;
        for (var index = 0; index < Scorers.Length; index++)
        {
            var scorer = Scorers[index];
            if (scorer.Evaluates)
            {
                product = Evaluate(counters);
            }

            var sum = (ushort)0;
            foreach (var offset in scorer.Offsets)
            {
                sum += Weighted(counters, offset);
            }

            if (scorer.Extra >= 0)
            {
                sum += counters[2, scorer.Extra / 2];
            }

            product = Multiply(
                product,
                (ushort)(((ushort)Math.Min((int)sum, scorer.Cap) << scorer.Shift) + scorer.Add)
            );
            var score = (ushort)product;
            if (score != 0)
            {
                goals.Record(GoalLists.FirstAttack + index, score, x, y);
            }
        }
    }

    // The counter at a byte offset over the four arrays: the near rings weigh more, array 3 (3 rings) by 8, array 2 by 4, array 1 by 2, array 0 by 1.
    static ushort Weighted(OpponentCounters counters, int offset)
    {
        var word = offset / 2;

        return (ushort)(
            (((((counters[3, word] * 2) + counters[2, word]) * 2) + counters[1, word]) * 2) + counters[0, word]
        );
    }

    // The product of the low word with a factor, and the halves swapped (mulw, then rorl 16).
    static uint Multiply(uint product, ushort factor)
    {
        var full = (ushort)product * (uint)factor;

        return (full >> 16) | (full << 16);
    }

    // 0x475244: the weights of the surroundings, each a factor below 1 (the complement of a clamped count) or above it, multiplied from the full word.
    static uint Evaluate(OpponentCounters counters)
    {
        var product = uint.MaxValue;
        product = Multiply(product, Inverse(Group(counters, 2, [0x36, 0x3a], 0x34, 0x20), 0xc7, 8));
        product = Multiply(product, Inverse(Group(counters, 1, [0x36, 0x3a], 0x34, 0x20), 0x15d, 7));
        product = Multiply(product, Inverse(Group(counters, 0, [0x36, 0x3a], 0x34, 0x20), 0x257, 6));
        product = Multiply(product, (ushort)(((ushort)Math.Min((int)Weighted(counters, 0x1e), 0x8b) << 7) + 0xb9ff));

        return Multiply(product, (ushort)(((ushort)Math.Min((int)counters[0, 0], 0x383) << 6) + 0x1eff));
    }

    // ((first + second) * 2 + third) * 2 + fourth over one array.
    static ushort Group(OpponentCounters counters, int array, int[] firstTwo, int third, int fourth) =>
        (ushort)(
            (
                (
                    ((counters[array, firstTwo[0] / 2] + counters[array, firstTwo[1] / 2]) * 2)
                    + counters[array, third / 2]
                ) * 2
            ) + counters[array, fourth / 2]
        );

    static ushort Inverse(ushort sum, int cap, int shift) => (ushort)~(ushort)(Math.Min((int)sum, cap) << shift);
}
