using System;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The 25 need routines of the build task (<c>0x470b74</c> to <c>0x473504</c>, <c>docs/rules/computer-build.md</c>, "The needs"). A routine reads
/// words of the opponent's player block (<see cref="NeedWords"/>) and writes its need into the 25 words from <c>+0x3d0</c> (the word <c>+0x3d0 + 2 k</c>
/// is the need of the goal <c>k + 1</c>). All arithmetic is 16-bit, as the original's: sums wrap or saturate where the routine tests the carry,
/// shifts drop the bits that leave the word, and a product keeps its high word.
/// </summary>
static class BuildNeeds
{
    // The words +0x3d0 on.
    const int Needs = 0x3d0;

    // The words +0x402 on: the goal timers the needs scale by (+0x400 + 2 goal).
    const int Timers = 0x400;

    /// <summary>Runs the needs of a normal turn in the order of <c>0x469c1b</c> to <c>0x469cc8</c> (the build task's second branch).</summary>
    internal static void RunAll(NeedWords p)
    {
        Goal25(p);
        Goal24(p);
        Goal1(p);
        Goal2(p);
        Goal3(p);
        Goal4(p);
        Goal5(p);
        Goal8(p);
        Goal6(p);
        Goal7(p);
        Goal9(p);
        Goal11(p);
        Goal12(p);
        Goal14(p);
        Goal15(p);
        if (p[0x36a] == 0 && p[0x3ba] == 0)
        {
            p[0x3e6] = 0;
            p[0x3ea] = 0;

            return;
        }

        Goal10(p);
        Goal13(p);
        Goal16(p);
        Goal17(p);
        Goal18(p);
        Goal19(p);
        Goal20(p);
        Goal21(p);
        Goal22(p);
        Goal23(p);
    }

    /// <summary>
    /// The build task's entry (<c>0x469a7a</c>) on the words of the player block. Where a build is possible (<see cref="CanBuild"/>) it zeroes the needs of
    /// the goals 1 to 24, runs the needs (a restricted player's emergency program lets only the woodcutter, the sawmill, and the stonecutter run), takes the
    /// largest need (the first of equals) and, where it reaches the threshold <c>+0x1b8</c>, halves the goal's timer and calls <paramref name="place"/>
    /// with the goal. Where none is possible it runs the needs of the flag and the geologist: a flag need places the flag, a geologist need of 10000
    /// the geologist, and otherwise <paramref name="survey"/> runs. A goal <paramref name="available"/> turns away is never chosen.
    /// </summary>
    internal static void Entry(NeedWords p, Action<int> place, Action survey, Func<int, bool>? available = null)
    {
        if (!CanBuild(p))
        {
            Goal25(p);
            if (p[0x400] != 0)
            {
                place(25);

                return;
            }

            Goal24(p);
            if (p[0x3fe] >= 0x2710)
            {
                place(24);
            }
            else
            {
                survey();
            }

            return;
        }

        for (var offset = Needs; offset < Needs + 0x30; offset += 2)
        {
            p[offset] = 0;
        }

        var flags = p[0x162] >> 8;
        if ((flags & 0x40) == 0)
        {
            RunAll(p);
        }
        else
        {
            // The emergency program's flags: bit 3, 4, 5 are the woodcutter's, the sawmill's, and the stonecutter's site ready (0x469b95 to 0x469c11).
            if ((flags & 8) == 0 && p[0x166] == 0)
            {
                Goal2(p);
            }

            if ((flags & 0x10) == 0 && p[0x168] == 0)
            {
                Goal17(p);
            }

            if ((flags & 0x20) == 0 && p[0x16a] == 0)
            {
                Goal4(p);
            }
        }

        var best = 0;
        var goal = 0;
        for (var k = 1; k <= 25; k++)
        {
            // A goal whose building type the content set lacks, or the computer player does not place, is no goal (BuildGoals); the original has every type.
            if (best < p[Needs + (2 * (k - 1))] && (available?.Invoke(k) ?? true))
            {
                best = p[Needs + (2 * (k - 1))];
                goal = k;
            }
        }

        if (goal == 0 || best < p[0x1b8])
        {
            return;
        }

        p[Timers + (2 * goal)] >>= 1;
        place(goal);
    }

    /// <summary>
    /// The can-build check (<c>0x46d652</c>): with the word <c>+0x36c</c> clear the settlers waiting need the words <c>+0x3bc</c> and <c>+0x390</c> to be
    /// non-zero and <c>+0x390 + +0x366</c> to reach 3, else <c>+0x366 + +0x390</c> must reach 2; then the building sites (the words <c>+0x32</c> to
    /// <c>+0x5e</c>) must not exceed the least of three limits.
    /// </summary>
    internal static bool CanBuild(NeedWords p)
    {
        if (p[0x36c] == 0)
        {
            if (p[0x3bc] == 0 || p[0x390] == 0 || (ushort)(p[0x390] + p[0x366]) < 3)
            {
                return false;
            }
        }
        else if ((ushort)(p[0x366] + p[0x390]) < 2)
        {
            return false;
        }

        ushort sites = 0;
        for (var offset = 0x32; offset <= 0x5e; offset += 2)
        {
            sites += p[offset];
        }

        var limit = (ushort)((p[0x16] + 3) << 2);
        limit = Min(limit, (p[0x3aa] >> 2) + 6);
        limit = Min(limit, (p[0x3ae] >> 1) + 8);

        return sites <= limit;
    }

    // The high word of the product of two words.
    static ushort Hi(int a, int b) => (ushort)(((uint)(ushort)a * (ushort)b) >> 16);

    // CMP v,limit; JC skip; v = limit - 1.
    static ushort Cap(int value, int limit) => value >= limit ? (ushort)(limit - 1) : (ushort)value;

    // SUB a,b: a - b, the borrow set where b exceeds a.
    static ushort Sub(ushort a, ushort b, out bool borrow)
    {
        borrow = a < b;

        return (ushort)(a - b);
    }

    // ADD a,b: the sum, the carry set where it left the word.
    static ushort Add(ushort a, ushort b, ref bool carry)
    {
        var sum = a + b;
        carry |= sum > 0xffff;

        return (ushort)sum;
    }

    // The count of a need's gate: the smaller of the words, as the code's CMP and conditional move do.
    static ushort Min(int a, int b) => (ushort)(a < b ? a : b);

    // The scaled count the needs of the types 1 to 4 add: the count capped below 0x2000, times 8, times a census ratio, high word.
    static ushort Scaled(ushort count, ushort ratio) => Hi((ushort)(Cap(count, 0x2000) << 3), ratio);

    // The two-step mapping of two counts a and b (the third block of the routines): where b is below a the complement of b over a (the numerator
    // shifted by numeratorShift), else the complement of the small difference shifted left, less a constant; a difference of 0x10 or more gives 0.
    static ushort Ratio(ushort a, ushort b, int numeratorShift, int shift, ushort offset)
    {
        if (b < a)
        {
            return (ushort)~(ushort)(((uint)b << numeratorShift) / a);
        }

        var difference = (ushort)(b - a);
        if (difference >= 0x10)
        {
            return 0;
        }

        return (ushort)((ushort)~(ushort)(difference << shift) - offset);
    }

    // The tail of the goals 1 and 14: two site lists' averages decide which of the count and its scaled share is the need's base. Returns the base
    // and the scratch word.
    static (ushort Base, ushort Scratch) Blend(ushort listA, ushort listB, ushort value)
    {
        if (listA == 0)
        {
            return (0, listB != 0 ? value : (ushort)0);
        }

        if (listB == 0)
        {
            return (listA, 0);
        }

        if (listB == listA)
        {
            return (value, value);
        }

        if (listB > listA)
        {
            return (Hi((ushort)(((uint)listA << 16) / listB), value), value);
        }

        return (value, Hi((ushort)(((uint)listB << 16) / listA), value));
    }

    // 0x470b74: the goal 25. Needs two or more settlers waiting (three counting those the first castle sends).
    internal static void Goal25(NeedWords p)
    {
        if ((ushort)(p[0x366] + p[0x390]) < 3)
        {
            return;
        }

        var average = p.ListAverage(0x434);
        if (average == 0)
        {
            return;
        }

        p[0x400] = Hi(56000, p[0x432]);
    }

    // 0x4736a1: the goal 24.
    internal static void Goal24(NeedWords p)
    {
        var waiting = (ushort)(p[0x366] + p[0x390]);
        if (p[0x38e] != 0)
        {
            if (waiting < 2)
            {
                return;
            }
        }
        else
        {
            // Stand-in: the word -0x12 is not recovered and reads 0 (docs/rules/computer-build.md), so this land gate never holds.
            var owned = (ushort)(((uint)p[0x112] | (uint)p[0x114] << 16) >> 7);
            if ((ushort)(owned + 3) < p[-0x12] || p[0x3bc] == 0 || p[0x390] == 0 || waiting < 3)
            {
                return;
            }
        }

        var share = Cap(p.ListAverage(0x8e4), 0x3a98);
        p[0x3fe] = Hi((ushort)(share << 2), p[0x430]);
    }

    // 0x470bee: the goal 1 (the woodcutter's chain).
    internal static void Goal1(NeedWords p)
    {
        var carry = false;
        var sites = (ushort)(p[0xc] + p[0x3a]);
        var a = Scaled(sites, p[0x33e]);
        var part = (ushort)(p[0xe] + p[0x3c]);
        sites += part;
        a += Scaled(part, p[0x340]);
        part = (ushort)(p[0x10] + p[0x3e]);
        sites += part;
        a += Scaled(part, p[0x342]);
        part = (ushort)(p[0x12] + p[0x40]);
        sites += part;
        a = Add(a, Scaled(part, p[0x344]), ref carry);
        a = Add(a, p[0x39c], ref carry);
        a = Add(a, p[0x3a0], ref carry);
        a = Add(a, p[0x3a6], ref carry);
        if (p[0x1c] != 0)
        {
            a = Add(a, p[0x39e], ref carry);
        }

        if (p[0x22] != 0)
        {
            a = Add(a, p[0x3a4], ref carry);
            if (p[0x20] != 0)
            {
                a = Add(a, p[0x3a2], ref carry);
            }
        }

        if (carry)
        {
            a = 0xffff;
        }

        if (sites < 8)
        {
            a += a;
            if (sites < 4)
            {
                a += a;
                if (sites < 2)
                {
                    a += a;
                }
            }
        }

        a = Sub(a, (ushort)(Cap(sites, 0x2000) << 3), out var borrow);
        if (borrow)
        {
            a = 0;
        }

        if (a < 0x20)
        {
            a = (ushort)~(ushort)(a << 10);
        }
        else if (a < 0x50)
        {
            a = (ushort)((ushort)~(ushort)(a << 9) - 0x4000);
        }
        else if (a < 0x70)
        {
            a = (ushort)((ushort)~(ushort)(a << 8) - 0x8fff);
        }
        else
        {
            a = 0;
        }

        var (value, scratch) = Blend((ushort)p.ListAverage(0x464), (ushort)p.ListAverage(0x674), a);
        p[0x3e6] = scratch;
        var supply = (ushort)(Min(p[0x390], p[0x3be]) + p[0x37c]);
        if (!(p[0x32] < supply))
        {
            return;
        }

        p[0x3d0] = Hi(value, p[0x402]);
    }

    // 0x47108c: the goal 2.
    internal static void Goal2(NeedWords p)
    {
        var supply = (ushort)(Min(p[0x390], p[0x3c4]) + p[0x370]);
        if (!(p[0x34] < supply))
        {
            return;
        }

        var a = (ushort)(p[0x6] + p[0x34]);
        if (a == 0)
        {
            p[0x3d2] = 0xffff;

            return;
        }

        var carry = false;
        a = p[0x3a8];
        a = Add(a, p[0x3aa], ref carry);
        if (!carry)
        {
            a = Add(a, Scaled(p[0x8], p[0x33c]), ref carry);
            if (!carry)
            {
                a = Add(a, Scaled(p[0x28], p[0x352]), ref carry);
            }
        }

        if (carry)
        {
            a = 0xffff;
        }

        carry = false;
        var b = p[0x28];
        b = Add(b, p[0x5c], ref carry);
        b = Add(b, b, ref carry);
        foreach (
            var offset in new[]
            {
                0x8,
                0x3a,
                0x3c,
                0x3e,
                0x40,
                0x44,
                0x48,
                0x4a,
                0x4c,
                0x4e,
                0x50,
                0x52,
                0x54,
                0x56,
                0x58,
                0x5a,
                0x5e,
            }
        )
        {
            b = Add(b, p[offset], ref carry);
        }

        b = Add(b, b, ref carry);
        foreach (var offset in new[] { 0x32, 0x34, 0x36, 0x38, 0x42, 0x46 })
        {
            b = Add(b, p[offset], ref carry);
        }

        if (carry)
        {
            b = 0xffff;
        }

        a = Sub(a, b, out var borrow);
        if (borrow)
        {
            a = 0;
        }

        if (a < 0x40)
        {
            a = (ushort)~(ushort)(a << 9);
        }
        else if (a < 0x70)
        {
            a = (ushort)((ushort)~(ushort)(a << 9) - 0x4000);
        }
        else if (a < 0x90)
        {
            a = (ushort)((ushort)~(ushort)(a << 8) - 0x6fff);
        }
        else
        {
            a = 0;
        }

        p[0x3d2] = Hi(a, p[0x404]);
    }

    // 0x471401: the goal 3. It also writes the boat builder's planks word (+0x14a, a distribution setting).
    internal static void Goal3(NeedWords p)
    {
        var supply = (ushort)(Min(p[0x390], p[0x3bc]) + p[0x388]);
        if (!(p[0x36] < supply))
        {
            return;
        }

        var a = p[0x3ac];
        if (a == 0)
        {
            a = 35000;
        }
        else if (a < 2)
        {
            a = 20000;
        }
        else if (a < 8)
        {
            a = (ushort)((ushort)~(ushort)(a << 10) - 0xd800);
        }
        else
        {
            a = 0;
        }

        p[0x14a] = a;
        p[0x3d4] = Hi(a, p[0x406]);
    }

    // The sum of the goals 4 and 5 (0x4715b0 to 0x4716b6, 0x4718... ): 8 more than the chain of site words, saturating.
    static ushort SiteChainFour(NeedWords p)
    {
        var carry = false;
        var b = p[0x5c];
        b = Add(b, b, ref carry);
        foreach (var offset in new[] { 0x44, 0x48, 0x4a, 0x4c, 0x4e, 0x50, 0x52, 0x54, 0x56, 0x58, 0x5a, 0x5e })
        {
            b = Add(b, p[offset], ref carry);
        }

        b = Add(b, b, ref carry);
        b = Add(b, p[0x3a], ref carry);
        b = Add(b, p[0x46], ref carry);
        b = Add(b, 8, ref carry);

        return carry ? (ushort)0xffff : b;
    }

    // 0x4714e2: the goal 4.
    internal static void Goal4(NeedWords p)
    {
        var a = Min(p[0x390], p[0x3c8]);
        if (p[0xe] == 0)
        {
            a = Sub(a, 1, out var borrow);
            if (borrow)
            {
                a = 0;
            }
        }

        if (p[0x10] == 0)
        {
            a = Sub(a, 1, out var borrow);
            if (borrow)
            {
                a = 0;
            }
        }

        var b = (ushort)(p[0x3a] + p[0x3c] + p[0x3e] + p[0x40]);
        b = Sub(b, p[0x378], out var below);
        if (!below)
        {
            a = Sub(a, b, out var borrow);
            if (borrow)
            {
                a = 0;
            }
        }

        a += p[0x374];
        if (!(p[0x38] < a))
        {
            return;
        }

        a = p[0x3ae];
        a = Sub(a, SiteChainFour(p), out var deficit);
        if (deficit)
        {
            a = 0;
        }

        if (a < 0x10)
        {
            a = (ushort)~(ushort)(a << 11);
        }
        else if (a < 0x40)
        {
            a = (ushort)((ushort)~(ushort)(a << 9) - 0x6000);
        }
        else if (a < 0x140)
        {
            a = (ushort)((ushort)~(ushort)(a << 5) - 0xd7ff);
        }
        else
        {
            a = 0;
        }

        var share = (ushort)(Cap(p.ListAverage(0x4f4), 0x400) << 6);
        a = Hi(a, share);
        p[0x3d6] = Hi(a, p[0x408]);
    }

    // The gate of the goals 5, 6, 7, and 8: the settlers waiting less the tools' shortage, against the sites in hand. Returns the supply, or null
    // where a gate stops the goal.
    static ushort? Supply(NeedWords p, bool needsFirst, bool needsSecond)
    {
        var a = Min(p[0x390], p[0x3c8]);
        var b = Sub(p[0x38], p[0x374], out var borrow);
        if (!borrow)
        {
            a = Sub(a, b, out borrow);
            if (borrow)
            {
                a = 0;
            }
        }

        a += p[0x378];
        if (needsFirst && p[0xe] == 0)
        {
            a = Sub(a, 1, out borrow);
            if (borrow)
            {
                return null;
            }
        }

        if (needsSecond && p[0x10] == 0)
        {
            a = Sub(a, 1, out borrow);
            if (borrow)
            {
                return null;
            }
        }

        return a;
    }

    // The sum of the sites the goals 5 to 8 compare against the supply.
    static ushort HutSites(NeedWords p) => (ushort)(p[0x3a] + p[0x3c] + p[0x3e] + p[0x40]);

    // 0x471799: the goal 5.
    internal static void Goal5(NeedWords p)
    {
        if (Supply(p, true, true) is not { } supply || !(supply > HutSites(p)))
        {
            return;
        }

        var a = p.ListTop(0x524);
        Sub(p[0x3ae], SiteChainFour(p), out var borrow);
        if (borrow)
        {
            a = (ushort)(Cap(a, 0xff0) << 4);
        }
        else
        {
            a = Cap(a, 0x1f40);
            a = Sub(a, (ushort)(p[0x3ae] << 4), out borrow);
            if (borrow)
            {
                a = 0;
            }

            a <<= 3;
        }

        p[0x3d8] = Hi(a, p[0x40a]);
    }

    // 0x471a01: the goal 6.
    internal static void Goal6(NeedWords p)
    {
        if (Supply(p, false, true) is not { } supply || !(HutSites(p) < supply))
        {
            return;
        }

        var a = Cap(p.ListTop(0x554), 0x1f40);
        a = Sub(a, (ushort)(p[0x3b4] << 2), out var borrow);
        if (borrow)
        {
            a = 0;
        }

        var carry = ((a >> 13) & 1) != 0;
        a <<= 3;
        if (carry)
        {
            a = 0xffff;
        }

        p[0x3da] = Hi(a, p[0x40c]);
    }

    // 0x471b35: the goal 7.
    internal static void Goal7(NeedWords p)
    {
        if (Supply(p, true, false) is not { } supply || !(HutSites(p) < supply))
        {
            return;
        }

        var a = Cap(p.ListTop(0x584), 0x1f40);
        a = Sub(a, (ushort)(p[0x3b0] << 3), out var borrow);
        if (borrow)
        {
            a = 0;
        }

        var carry = ((a >> 13) & 1) != 0;
        a <<= 3;
        if (carry)
        {
            a = 0xffff;
        }

        p[0x3dc] = Hi(a, p[0x40e]);
    }

    // 0x471c69: the goal 8. Its need word (+0x3de) is the one to which the census adds the planks the castle's placement set aside.
    internal static void Goal8(NeedWords p)
    {
        if (Supply(p, true, true) is not { } supply || !(HutSites(p) < supply))
        {
            return;
        }

        var a = Cap(p.ListTop(0x5b4), 0x7f8);
        a = Sub(a, p[0x3b6], out var borrow);
        if (borrow)
        {
            a = 0;
        }

        var carry = ((a >> 11) & 1) != 0;
        a <<= 5;
        if (carry)
        {
            a = 0xffff;
        }

        p[0x3de] = Hi(a, p[0x410]);
    }

    // 0x471dab: the goal 9.
    internal static void Goal9(NeedWords p)
    {
        var supply = (ushort)(p[0x390] + p[0x376]);
        if (!(p[0x42] < supply))
        {
            return;
        }

        var a = (ushort)(p[0x34] + p[0x6]);
        var b = (ushort)(p[0x42] + p[0x14]);
        if (b < a)
        {
            a = (ushort)(Cap(p.ListAverage(0x5e4), 0x7d0) << 5);
        }
        else if (b == 0)
        {
            p[0x3e0] = 0;

            return;
        }
        else if (a != 0)
        {
            a = (ushort)((((uint)a << 16) - 1) / b >> 5);
        }

        p[0x3e0] = Hi(a, p[0x412]);
    }

    // 0x471eaf: the goal 10.
    internal static void Goal10(NeedWords p)
    {
        if (!(p[0x44] < p[0x390]))
        {
            return;
        }

        var carry = false;
        var a = (ushort)(
            p[0x3a]
            + p[0xc]
            + p[0x3c]
            + p[0xe]
            + p[0x3e]
            + p[0x10]
            + p[0x40]
            + p[0x12]
            + p[0x54]
            + p[0x26]
            + p[0x56]
            + p[0x28]
            + p[0x58]
            + p[0x2a]
            + p[0x5e]
            + p[0x30]
        );
        a = Add(a, a, ref carry);
        foreach (
            var offset in new[]
            {
                0x32,
                0x4,
                0x34,
                0x6,
                0x36,
                0x8,
                0x38,
                0xa,
                0x48,
                0x1a,
                0x4a,
                0x1c,
                0x4c,
                0x1e,
                0x4e,
                0x20,
                0x50,
                0x22,
                0x52,
                0x24,
            }
        )
        {
            a = Add(a, p[offset], ref carry);
        }

        if (carry)
        {
            a = 0xffff;
        }

        if (p[0x3aa] >= 0x50)
        {
            a = (ushort)((a >> 4) + 4);
        }
        else if (p[0x3aa] >= 0x28 || a >= 0x40)
        {
            a = (ushort)((a >> 4) + 2);
        }
        else if (a < 0x20)
        {
            a = 0;
        }
        else
        {
            a = (ushort)(((a - 0x20) >> 3) + 2);
        }

        var b = (ushort)(p[0x44] + p[0x16]);
        if (b >= a)
        {
            b -= a;
            b = b >= 0x10 ? (ushort)0 : (ushort)((ushort)~(ushort)(b << 8) - 0xefff);
        }
        else
        {
            b = (ushort)~(ushort)(((uint)b << 14) / a);
        }

        b = Cap(b, 0xfeb0);
        p[0x3e2] = Hi(b, p[0x414]);
    }

    // 0x4721b5: the goal 11. The character word +0x198 limits it.
    internal static void Goal11(NeedWords p)
    {
        var a = Min(Min(p[0x390], p[0x3cc]), p[0x3ce]);
        a += p[0x392];
        a += p[0x394];
        a += p[0x396];
        a += p[0x398];
        a += p[0x39a];
        var sites = (ushort)(p[0x46] + p[0x5a] + p[0x5c]);
        if (!(sites < a))
        {
            return;
        }

        a = Cap(p.ListAverage(0x644), 0x4000);
        a += a;
        a += a;
        if (a >= p[0x198])
        {
            a = p[0x198];
        }

        p[0x3e4] = Hi(a, p[0x416]);
    }

    // 0x4722ea: the goal 12. It scales the word the goal 1 left in +0x3e6.
    internal static void Goal12(NeedWords p)
    {
        var supply = (ushort)(Min(p[0x390], p[0x3c2]) + p[0x382]);
        if (!(p[0x48] < supply))
        {
            p[0x3e6] = 0;

            return;
        }

        p[0x3e6] = Hi(p[0x3e6], p[0x418]);
    }

    // 0x472383: the goal 13.
    internal static void Goal13(NeedWords p)
    {
        var supply = (ushort)(Min(p[0x390], p[0x3c0]) + p[0x380]);
        if (!(p[0x4a] < supply))
        {
            return;
        }

        var a = (ushort)(p[0x1e] + p[0x4c]);
        var b = (ushort)(Cap((ushort)(p[0x1c] + p[0x4a]), 0x4000) << 2);
        b = Ratio(a, b, 14, 7, 0xf7ff);
        var c = (ushort)(Cap(p[0x39e], 0x200) << 7);
        var carry = false;
        c = Add(c, b, ref carry);
        if (carry)
        {
            c = 0xffff;
        }

        p[0x3e8] = Hi(c, p[0x41a]);
    }

    // 0x4724e1: the goal 14. The word +0x3ec is its scratch.
    internal static void Goal14(NeedWords p)
    {
        var supply = (ushort)(p[0x390] + p[0x37e]);
        if (!(p[0x4c] < supply))
        {
            return;
        }

        var a = Cap((ushort)(p[0x1a] + p[0x48]), 0x4000);
        if (a == 0)
        {
            return;
        }

        a <<= 2;
        var carry = false;
        var b = Add(p[0x3a2], 0x20, ref carry);
        if (carry)
        {
            b = 0xffff;
        }

        b >>= 6;
        carry = false;
        a = Add(a, b, ref carry);
        if (carry)
        {
            a = 0xffff;
        }

        carry = false;
        var t = (ushort)(p[0x20] + p[0x4e]);
        b = Add(t, t, ref carry);
        b = Add(b, b, ref carry);
        var four = b;
        b = Add(b, b, ref carry);
        b = Add(b, four, ref carry);
        if (carry)
        {
            b = 0xffff;
        }

        carry = false;
        var u = (ushort)(p[0x1e] + p[0x4c]);
        var v = u;
        var c = Add(u, u, ref carry);
        c = Add(c, v, ref carry);
        b = Add(b, c, ref carry);
        if (carry)
        {
            b = 0xffff;
        }

        b = Ratio(a, b, 14, 7, 0xf7ff);
        var d = (ushort)(Cap(p[0x3a2], 0x200) << 7);
        carry = false;
        d = Add(d, b, ref carry);
        if (carry)
        {
            d = 0xffff;
        }

        var (value, scratch) = Blend((ushort)p.ListAverage(0x6d4), (ushort)p.ListAverage(0x704), d);
        p[0x3ec] = scratch;
        p[0x3ea] = Hi(value, p[0x41c]);
    }

    // 0x47282a: the goal 15. It scales the word the goal 14 left in +0x3ec.
    internal static void Goal15(NeedWords p)
    {
        var supply = (ushort)(p[0x390] + p[0x384]);
        if (!(p[0x4e] < supply))
        {
            p[0x3ec] = 0;

            return;
        }

        p[0x3ec] = Hi(p[0x3ec], p[0x41e]);
    }

    // 0x4728a5: the goal 16.
    internal static void Goal16(NeedWords p)
    {
        var supply = (ushort)(p[0x390] + p[0x386]);
        if (!(p[0x50] < supply))
        {
            return;
        }

        var a = (ushort)(p[0x20] + p[0x4e]);
        var b = (ushort)(p[0x22] + p[0x50]);
        b = Ratio(a, b, 14, 7, 0xf7ff);
        var carry = false;
        var c = Add((ushort)(Cap(p[0x3a4], 0x200) << 7), b, ref carry);
        if (carry)
        {
            c = 0xffff;
        }

        p[0x3ee] = Hi(c, p[0x420]);
    }

    // 0x4729d0: the goal 17.
    internal static void Goal17(NeedWords p)
    {
        var supply = (ushort)(Min(p[0x390], p[0x3c6]) + p[0x372]);
        if (!(p[0x52] < supply))
        {
            return;
        }

        var carry = false;
        var a = (ushort)(p[0x6] + p[0x34]);
        var b = Add(p[0x3a8], 0x20, ref carry);
        if (carry)
        {
            b = 0xffff;
        }

        carry = false;
        a = Add(a, (ushort)(b >> 5), ref carry);
        if (carry)
        {
            a = 0xffff;
        }

        carry = false;
        var t = (ushort)(p[0x24] + p[0x52]);
        b = Add(t, t, ref carry);
        b = Add(b, t, ref carry);
        if (carry)
        {
            b = 0xffff;
        }

        b = Ratio(a, b, 14, 7, 0xf7ff);
        carry = false;
        var c = Add((ushort)(Cap(p[0x3a8], 0x200) << 7), b, ref carry);
        if (carry)
        {
            c = 0xffff;
        }

        p[0x3f0] = Hi(c, p[0x422]);
    }

    // 0x472b6f: the goal 18.
    internal static void Goal18(NeedWords p)
    {
        var supply = (ushort)(p[0x390] + p[0x37a]);
        if (!((ushort)(p[0x54] + p[0x5e]) < supply))
        {
            return;
        }

        var a = Min((ushort)(p[0xe] + p[0x3c]), (ushort)(p[0x10] + p[0x3e]));
        a += (ushort)(Min(p[0x3b0], p[0x3b4]) >> 4);
        a++;
        a >>= 1;
        var b = Ratio(a, (ushort)(p[0x26] + p[0x54]), 14, 7, 0xf7ff);
        var carry = false;
        var c = Add((ushort)(Cap(p[0x3b0], 0x400) << 6), b, ref carry);
        if (carry)
        {
            c = 0xffff;
        }

        p[0x3f2] = Hi(c, p[0x424]);
    }

    // 0x472d0c: the goal 19. It reads the nine tool weights of the distribution settings (-0x80 to -0x70).
    internal static void Goal19(NeedWords p)
    {
        var supply = (ushort)(Min(Min(p[0x390], p[0x3c6]), p[0x3bc]) + p[0x38a]);
        if (!(p[0x56] < supply))
        {
            return;
        }

        var a = p[-0x80];
        for (var offset = -0x7e; offset <= -0x70; offset += 2)
        {
            if (a < p[offset])
            {
                a = p[offset];
            }
        }

        if ((ushort)(p[0x28] + p[0x56]) != 0)
        {
            var b = Min(p[0x3aa], p[0x3b2]);
            var c = Min((ushort)(p[0x6] + p[0x34]), (ushort)(p[0x10] + p[0x3e]));
            b += (ushort)(c << 4);
            b = Sub(b, (ushort)((p[0x28] + p[0x56]) << 6), out var borrow);
            if (borrow)
            {
                b = 0;
            }

            if (b >= 0x10)
            {
                b = 0xf;
            }

            a = Hi(a, (ushort)(b << 12));
        }

        p[0x3f4] = Hi(a, p[0x426]);
    }

    // 0x472f7c: the goal 20.
    internal static void Goal20(NeedWords p)
    {
        var supply = (ushort)(Min(Min(p[0x390], p[0x3ca]), p[0x3bc]) + p[0x38c]);
        if (!(p[0x58] < supply))
        {
            return;
        }

        var a = Min(p[0x3cc], p[0x3ce]);
        if (a < 0x40)
        {
            a = (ushort)~(ushort)(a << 9);
        }
        else if (a < 0x100)
        {
            a = (ushort)((ushort)~(ushort)(a << 7) - 0x6000);
        }
        else if (a < 0x500)
        {
            a = (ushort)((ushort)~(ushort)(a << 3) - 0xd7ff);
        }
        else
        {
            a = 0;
        }

        var b = (ushort)(Min(p[0x3b2], p[0x3b4]) + 7);
        var c = Min((ushort)(p[0xe] + p[0x3c]), (ushort)(p[0x10] + p[0x3e]));
        b += (ushort)(c << 3);
        b = Sub(b, (ushort)((p[0x2a] + p[0x58]) << 4), out var borrow);
        if (borrow)
        {
            b = 0;
        }

        if (b >= 0x10)
        {
            b = 0xf;
        }

        b = (ushort)((b << 12) + 0xfa0);
        a = Hi(a, b);
        p[0x3f6] = Hi(a, p[0x428]);
    }

    // The sum of the goods the goals 21 to 23 count against the buildings of the types 20, 23, and 24... (0x473192 to 0x47323d).
    static ushort Goods(NeedWords p)
    {
        var a = Min(Min(p[0x390], p[0x3cc]), p[0x3ce]);

        return (ushort)(a + p[0x392] + p[0x394] + p[0x396] + p[0x398] + p[0x39a]);
    }

    // 0x473181: the goal 21. It needs the settings task's word +0x1aa at 8 or more. The word +0x3fa is its scratch.
    internal static void Goal21(NeedWords p)
    {
        if (p[0x1aa] < 8)
        {
            return;
        }

        var supply = Goods(p);
        if (!((ushort)(p[0x46] + p[0x5a] + p[0x5c]) < supply))
        {
            return;
        }

        var carry = false;
        var a = (ushort)(
            p[0xc]
            + p[0xe]
            + p[0x10]
            + p[0x12]
            + p[0x1a]
            + p[0x1c]
            + p[0x1e]
            + p[0x22]
            + p[0x24]
            + p[0x26]
            + p[0x28]
            + p[0x2a]
            + p[0x30]
        );
        a = Add(a, (ushort)(Cap(p[0x16], 0x2000) << 3), ref carry);
        if (carry)
        {
            a = 0xffff;
        }

        carry = false;
        var b = (ushort)(p[0x2e] + 1);
        b = Add(b, b, ref carry);
        b = Add(b, p[0x2c], ref carry);
        if (carry)
        {
            b = 0xffff;
        }

        b = (ushort)(Cap(b, 0x800) << 3);
        b = Ratio(a, b, 15, 7, 0xf7ff);
        p[0x3fa] = b;
        p[0x3f8] = Hi(b, p[0x42a]);
    }

    // 0x4733ef: the goal 22. It needs the word +0x1aa at 10 or more, and scales the word the goal 21 left in +0x3fa.
    internal static void Goal22(NeedWords p)
    {
        if (p[0x1aa] < 0xa)
        {
            return;
        }

        var supply = Goods(p);
        if (!((ushort)(p[0x46] + p[0x5a] + p[0x5c]) < supply))
        {
            p[0x3fa] = 0;

            return;
        }

        p[0x3fa] = Hi(p[0x3fa], p[0x42c]);
    }

    // 0x473504: the goal 23.
    internal static void Goal23(NeedWords p)
    {
        var supply = (ushort)(p[0x390] + p[0x37a]);
        if (!((ushort)(p[0x54] + p[0x5e]) < supply))
        {
            return;
        }

        var a = Min((ushort)(p[0xe] + p[0x3c]), (ushort)(p[0x12] + p[0x40]));
        a += (ushort)(Min(p[0x3b6], p[0x3b4]) >> 4);
        a++;
        a >>= 1;
        var b = Ratio(a, (ushort)(p[0x30] + p[0x5e]), 14, 7, 0xf7ff);
        var carry = false;
        var c = Add((ushort)(Cap(p[0x3b6], 0x400) << 6), b, ref carry);
        if (carry)
        {
            c = 0xffff;
        }

        p[0x3fc] = Hi(c, p[0x42e]);
    }
}
