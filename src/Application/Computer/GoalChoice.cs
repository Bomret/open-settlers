using System;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The goal choice of a computer player's survey (<c>Ai_ChooseGoal</c>, <c>0x47619e</c>, <c>docs/rules/computer-survey.md</c>, "The goal conditions"): for each
/// goal 0 to 25 whose bit the goal mask holds, in order, the goal's condition weighs the counters the ring searches left for the node and the goal's
/// score is recorded in its list (<see cref="GoalLists.Record"/>) when the condition says so. The goal mask is a parameter: the survey computes it from the
/// site class and the player's settings.
/// </summary>
public static class GoalChoice
{
    /// <summary>The number of goals the choice scores (0 to 25).</summary>
    public const int Goals = 26;

    /// <summary>Runs the goal conditions of the mask's goals for the node (<paramref name="x"/>, <paramref name="y"/>) and records each score.</summary>
    /// <param name="counters">The four counter arrays the ring searches filled.</param>
    /// <param name="fields">The player block fields the conditions read.</param>
    /// <param name="goals">The player's goal lists.</param>
    /// <param name="mask">The goal mask: bit k asks for the goal k.</param>
    /// <param name="x">The node's column.</param>
    /// <param name="y">The node's row.</param>
    public static void Run(OpponentCounters counters, OpponentFields fields, GoalLists goals, uint mask, int x, int y)
    {
        var conditions = new GoalConditions(counters, fields);
        for (var goal = 0; goal < Goals; goal++)
        {
            if ((mask & (1u << goal)) != 0 && conditions.Evaluate(goal) is { } score)
            {
                goals.Record(goal, score, x, y);
            }
        }
    }
}

/// <summary>
/// The goal conditions of <c>Ai_ChooseGoal</c>, each a product of factors over the counters, as the original computes it: a factor is a clamped
/// counter shifted and added to a constant, or its complement, and the factors multiply through a running 32-bit product the way
/// <see cref="AttackScorers"/> do (the low word of the product times the 16-bit factor, the halves swapped), so the score is the product's high word
/// before the swap. A condition ends in one of two ways: most test the score word and record a non-zero score, and the four conditions of the goals 5 to 8
/// test the whole 32-bit product, so a non-zero product with a zero high word records the score 0. A counter is named by its array and its byte offset.
/// </summary>
sealed class GoalConditions(OpponentCounters counters, OpponentFields fields)
{
    readonly OpponentCounters _counters = counters;
    readonly OpponentFields _fields = fields;

    // The running product (the register at +0x1c).
    uint _p;

    /// <summary>The score the goal's condition gives for the counters, or null where it records nothing.</summary>
    public ushort? Evaluate(int goal) =>
        goal switch
        {
            0 => Goal00(),
            1 => Goal01(),
            2 => Goal02(),
            3 => Goal03(),
            4 => Goal04(),
            5 => Goal05(),
            6 => Goal06(),
            7 => Goal07(),
            8 => Goal08(),
            9 => Goal09(),
            10 => Goal10(),
            11 => Goal11(),
            12 => Goal12(),
            13 => Goal13(),
            14 => Goal14(),
            15 => Goal15(),
            16 => Goal16(),
            17 => Goal17(),
            18 => Goal18(),
            19 => Goal19(),
            20 => Goal20(),
            21 => Goal21(),
            22 => Goal22(),
            23 => Goal23(),
            24 => Goal24(),
            25 => Goal25(),
            _ => throw new ArgumentOutOfRangeException(nameof(goal), goal, "A goal is 0 to 25."),
        };

    ushort W(int array, int offset) => _counters[array, offset / 2];

    // The product of its low word with the factor (16 bits of it), and the halves swapped (mulw, then rorl 16).
    void Mul(int factor)
    {
        var full = (ushort)_p * (uint)(ushort)factor;
        _p = (full >> 16) | (full << 16);
    }

    // A condition that ends by testing the score word: a score of 0 records nothing.
    ushort? Scored() => (ushort)_p == 0 ? null : (ushort)_p;

    // A condition that ends by testing the whole product: a non-zero product records its score, even 0.
    ushort? ScoredByProduct() => _p == 0 ? null : (ushort)_p;

    // A clamp (cmp, jb, mov): the value, and at most the largest the original lets through.
    static int Min(ushort value, int most) => Math.Min((int)value, most);

    // A clamp that replaces the value by another where it reaches the limit (0x478936 clamps to 0x18, not to the limit minus 1).
    static int Cap(ushort value, int limit, int replacement) => value >= limit ? replacement : value;

    // 0x47661b: a set of factors that several goal conditions share.
    void Shared47661b()
    {
        Mul(~((Min((ushort)(((W(3, 0x4) + W(2, 0x4)) << 2) + W(2, 0x2)), 0xf9f) << 4))); // 0x476666
        Mul(~((Min((ushort)((W(0, 0x4) << 2) + W(0, 0x2)), 0x4e1f) << 1))); // 0x4766bf
        Mul(
            (
                Min(
                    (ushort)(
                        2 * (2 * (2 * W(3, 0x36) + W(3, 0x34) + W(2, 0x36)) + W(3, 0x20) + W(2, 0x34)) + W(2, 0x20)
                    ),
                    0x6d
                ) << 8
            ) + 0x91ff
        ); // 0x476752
        Mul(~((Min((ushort)(W(3, 0x22)), 0xf) << 12))); // 0x4767a0
        Mul(~((Min((ushort)(W(2, 0x1c)), 0x1f) << 11))); // 0x4767ee
        Mul((Min((ushort)(W(1, 0x1e) + W(1, 0x3a)), 0x13) << 10) + 0xafff); // 0x476842
    }

    // 0x476862: a set of factors that several goal conditions share.
    void Shared476862()
    {
        Mul(~((Min((ushort)(W(1, 0x2)), 0x7ff) << 4))); // 0x47688d
        Mul(~((Min((ushort)(W(2, 0x4)), 0x383) << 6))); // 0x4768d7
        Mul(~((Min((ushort)(W(1, 0x4)), 0x3ff) << 5))); // 0x476921
        Mul(~((Min((ushort)((W(3, 0x22) << 3) + W(2, 0x22)), 0x7f) << 9))); // 0x47697f
        Mul(~((Min((ushort)(W(2, 0x1c)), 0x1f) << 11))); // 0x4769cd
    }

    // 0x4769ed: a set of factors that several goal conditions share.
    void Shared4769ed()
    {
        Mul(~((Min((ushort)(W(1, 0x2)), 0xfff) << 2))); // 0x476a18
        Mul(~((Min((ushort)(W(1, 0x4)), 0x1ffe) << 3))); // 0x476a7d
        Mul((Min((ushort)(W(1, 0x1e) + W(1, 0x3a)), 0x13) << 10) + 0xafff); // 0x476ad1
    }

    // 0x476af1: goal 0, the flag. A flag fits where nobody else owns a node near (the owner counters at 2 and 4 of the first array add to 0)
    // and no road lies near (the counter at 0x4a is 0: 0x9c40, or 0xffff, the obstacle value of the flag search, with at least 12 nodes
    // of water marks and a player block word at +0x368 or +0x3ac that is not 0: 0x88b8). The other paths record nothing.
    ushort? Goal00()
    {
        if ((ushort)(W(0, 0x2) + W(0, 0x4)) != 0) // 0x476b07
        {
            return null;
        }

        if (W(0, 0x4a) == 0) // 0x476b17
        {
            return 0x9c40; // 0x476b54
        }

        if (W(0, 0x4a) != 0xffff || W(0, 0xa) < 0xc) // 0x476b1e, 0x476b28
        {
            return null;
        }

        return _fields.Field368 != 0 || _fields.Field3ac != 0 ? (ushort)0x88b8 : null; // 0x476b37, 0x476b46, 0x476b48
    }

    // 0x476b6b: goal 1.
    ushort? Goal01()
    {
        _p = 0xffffffff; // 0x476b6b
        Shared476862(); // 0x476b75
        // A count of fewer than 0x50 nodes of the building type 0 in the near rings leaves the score 0 (0x476b8a, 0x476b8c to 0x476b96).
        if (W(3, 0xa) < 0x50)
        {
            return null;
        }

        Mul((Min((ushort)(W(3, 0xa) - 0x50), 0xff) << 8)); // 0x476b85, 0x476bb0
        Mul((Min((ushort)(W(2, 0xa)), 0x1ff) << 6) + 0x7fff); // 0x476bf5
        Mul((Min((ushort)(W(1, 0xa)), 0x3ff) << 4) + 0xbfff); // 0x476c3a
        Mul(~((Min((ushort)(W(2, 0xc)), 0xf) << 12))); // 0x476c88
        return Scored(); // 0x476ca7
    }

    // 0x476caf: goal 2.
    ushort? Goal02()
    {
        _p = 0xffffffff; // 0x476caf
        Shared476862(); // 0x476cb9
        Mul((Min((ushort)(W(1, 0x1e) + W(1, 0x3a)), 0x13) << 8) + 0xebff); // 0x476cee
        Mul((Min((ushort)((((W(3, 0x1c) << 3) + W(2, 0x1c)) << 1) + W(1, 0x1c)), 0xff) << 6) + 0xbfff); // 0x476d52
        Mul(~((Min((ushort)((((W(3, 0xe) << 3) + W(2, 0xe)) << 1) + W(1, 0xe)), 0xff) << 6))); // 0x476dbb
        Mul((Min((ushort)(W(1, 0x2c)), 0x13) << 10) + 0xafff); // 0x476e04
        Mul(~((Min((ushort)(W(2, 0x4a)), 0x7cf) << 5))); // 0x476e4e
        Mul((Min((ushort)(W(2, 0x3c)), 0x7ff) << 5)); // 0x476e8d
        return Scored(); // 0x476eac
    }

    // 0x476eb4: goal 3.
    ushort? Goal03()
    {
        _p = 0xffffffff; // 0x476eb4
        Shared476862(); // 0x476ebe
        Mul((Min((ushort)(W(1, 0x1e) + W(1, 0x3a)), 0x13) << 11) + 0x5fff); // 0x476ef8
        Mul((Min((ushort)(W(1, 0x2c)), 0x13) << 11) + 0x5fff); // 0x476f41
        return Scored(); // 0x476f60
    }

    // 0x476f68: goal 4.
    ushort? Goal04()
    {
        _p = 0xffffffff; // 0x476f68
        Shared476862(); // 0x476f72
        Mul((Min((ushort)(W(1, 0x1e) + W(1, 0x3a)), 0x13) << 8) + 0xebff); // 0x476fa7
        Mul((Min((ushort)(W(2, 0x40)), 0xff) << 8)); // 0x476fe6
        // A building of the type 9 counted in the near rings (offset 0x12) takes the whole product away.
        if (W(3, 0x12) != 0) // 0x477010
        {
            _p = 0;
        }

        Mul(~((Min((ushort)(W(2, 0x12)), 0x1f) << 12))); // 0x47704c
        return Scored(); // 0x47706b
    }

    // 0x477073: goal 5.
    ushort? Goal05()
    {
        _p = 0xffffffff; // 0x477073
        Shared4769ed(); // 0x47707d
        Mul((Min((ushort)(W(3, 0x48)), 0xf) << 12)); // 0x4770a6
        Mul(~((Min((ushort)(W(2, 0x14)), 0x1e) << 11))); // 0x4770f4
        return ScoredByProduct();
    }

    // 0x477114: goal 6.
    ushort? Goal06()
    {
        _p = 0xffffffff; // 0x477114
        Shared4769ed(); // 0x47711e
        Mul((Min((ushort)(W(3, 0x46)), 0xf) << 12)); // 0x477147
        Mul(~((Min((ushort)(W(2, 0x16)), 0x1e) << 11))); // 0x477195
        return ScoredByProduct();
    }

    // 0x4771b5: goal 7.
    ushort? Goal07()
    {
        _p = 0xffffffff; // 0x4771b5
        Shared4769ed(); // 0x4771bf
        Mul((Min((ushort)(W(3, 0x44)), 0xf) << 12)); // 0x4771e8
        Mul(~((Min((ushort)(W(2, 0x18)), 0x1e) << 11))); // 0x477236
        return ScoredByProduct();
    }

    // 0x477256: goal 8.
    ushort? Goal08()
    {
        _p = 0xffffffff; // 0x477256
        Shared4769ed(); // 0x477260
        Mul((Min((ushort)(W(3, 0x42)), 0xf) << 12)); // 0x477289
        Mul(~((Min((ushort)(W(2, 0x1a)), 0x1e) << 11))); // 0x4772d7
        return ScoredByProduct();
    }

    // 0x4772f7: goal 9.
    ushort? Goal09()
    {
        _p = 0xffffffff; // 0x4772f7
        Shared47661b(); // 0x477301
        Mul(~((Min((ushort)((W(2, 0x1c) << 4) + W(1, 0x1c)), 0xff) << 8))); // 0x477341
        Mul((Min((ushort)((((W(3, 0xe) << 3) + W(2, 0xe)) << 1) + W(1, 0xe)), 0xff) << 7) + 0x7fff); // 0x4773a5
        Mul((Min((ushort)(W(3, 0xe)), 0xe) << 12) + 0xfff); // 0x4773ee
        Mul((Min((ushort)(W(1, 0x2c)), 0x13) << 9) + 0xd7ff); // 0x477436
        Mul(~((Min((ushort)(W(2, 0x4a)), 0x3ff) << 6))); // 0x477480
        Mul(~((Min((ushort)(W(2, 0x3c)), 0x7ff) << 3))); // 0x4774ca
        return Scored(); // 0x4774e9
    }

    // 0x4774f1: goal 10.
    ushort? Goal10()
    {
        _p = 0xffffffff; // 0x4774f1
        Shared47661b(); // 0x4774fb
        Mul(~((Min((ushort)(2 * W(2, 0x1e) + W(1, 0x1e) + W(1, 0x3a)), 0x1d) << 11))); // 0x47754d
        // Another player's nodes near (twice the counter at 4, plus the counter at 2, of the third array) take the whole product away.
        if ((ushort)(2 * W(2, 0x4) + W(2, 0x2)) != 0) // 0x47758a
        {
            _p = 0;
        }

        Mul(~((Min((ushort)(2 * W(1, 0x4) + W(1, 0x2)), 0x1fe) << 7))); // 0x4775d2
        Mul(~((Min((ushort)(2 * W(0, 0x4) + W(0, 0x2)), 0xfff) << 4))); // 0x47762f
        return Scored(); // 0x47764e
    }

    // 0x477656: goal 11.
    ushort? Goal11()
    {
        _p = 0xffffffff; // 0x477656
        Mul((Min((ushort)(W(3, 0x2) + W(3, 0x4)), 0x7e) << 9) + 0x1ff); // 0x477692
        Mul((Min((ushort)(W(2, 0x2) + W(2, 0x4)), 0x1f3) << 7) + 0x5ff); // 0x4776e2
        Mul((Min((ushort)(W(3, 0x2)), 0x63) << 8) + 0x9bff); // 0x477726
        Mul((Min((ushort)(W(2, 0x2)), 0x1f3) << 6) + 0x82ff); // 0x47776b
        // A building of the type 11 counted in the near rings (offset 0x20) takes the whole product away.
        if (W(3, 0x20) != 0) // 0x477795
        {
            _p = 0;
        }

        Mul(~((Min((ushort)(W(2, 0x20)), 0x4f) << 8))); // 0x4777cc
        return Scored(); // 0x4777eb
    }

    // 0x4777f3: goal 12.
    ushort? Goal12()
    {
        _p = 0xffffffff; // 0x4777f3
        Shared47661b(); // 0x4777fd
        Mul(~((Min((ushort)(W(3, 0x4a)), 0x1f3) << 7))); // 0x47782d
        Mul((Min((ushort)(W(3, 0x3e)), 0x1f3) << 7) + 0x5ff); // 0x477872
        Mul(~((Min((ushort)(W(2, 0x22)), 0x1d) << 11))); // 0x4778c0
        Mul((Min((ushort)(W(1, 0x28)), 0x27) << 9) + 0xafff); // 0x477908
        Mul((Min((ushort)(W(1, 0x26)), 0x27) << 8) + 0xd7ff); // 0x47794c
        Mul((Min((ushort)(W(1, 0x24) + W(1, 0x2a)), 0x27) << 6) + 0xf5ff); // 0x47799b
        return Scored(); // 0x4779ba
    }

    // 0x4779c2: goal 13.
    ushort? Goal13()
    {
        _p = 0xffffffff; // 0x4779c2
        Shared47661b(); // 0x4779cc
        Mul((Min((ushort)(W(1, 0x26)), 0x13) << 11) + 0x5fff); // 0x4779fb
        Mul((Min((ushort)(W(1, 0x22)), 0x13) << 9) + 0xd7ff); // 0x477a43
        Mul(~((Min((ushort)(W(1, 0x24)), 0x13) << 11))); // 0x477a91
        return Scored(); // 0x477ab0
    }

    // 0x477ab8: goal 14.
    ushort? Goal14()
    {
        _p = 0xffffffff; // 0x477ab8
        Shared47661b(); // 0x477ac2
        Mul((Min((ushort)(W(1, 0x22)), 0x13) << 11) + 0x5fff); // 0x477af1
        Mul((Min((ushort)(W(1, 0x24)), 0x13) << 10) + 0xafff); // 0x477b3a
        return Scored(); // 0x477b59
    }

    // 0x477b61: goal 15.
    ushort? Goal15()
    {
        _p = 0xffffffff; // 0x477b61
        Shared476862(); // 0x477b6b
        Mul((Min((ushort)(W(1, 0x1e) + W(1, 0x3a)), 0x1d) << 10) + 0x87ff); // 0x477ba5
        Mul((Min((ushort)(W(1, 0x22)), 0x13) << 11) + 0x5fff); // 0x477bee
        Mul((Min((ushort)(W(1, 0x2a)), 0x13) << 10) + 0xafff); // 0x477c37
        Mul(~((Min((ushort)(W(1, 0x28)), 0x13) << 11))); // 0x477c85
        return Scored(); // 0x477ca4
    }

    // 0x477cac: goal 16.
    ushort? Goal16()
    {
        _p = 0xffffffff; // 0x477cac
        Shared47661b(); // 0x477cb6
        Mul((Min((ushort)(W(1, 0x28)), 0x13) << 11) + 0x5fff); // 0x477ce5
        Mul((Min((ushort)(W(1, 0x22)), 0x13) << 9) + 0xd7ff); // 0x477d2d
        Mul(~((Min((ushort)(W(1, 0x2a)), 0x13) << 11))); // 0x477d7b
        return Scored(); // 0x477d9a
    }

    // 0x477da2: goal 17.
    ushort? Goal17()
    {
        _p = 0xffffffff; // 0x477da2
        Shared47661b(); // 0x477dac
        Mul((Min((ushort)(W(1, 0xe)), 0x13) << 10) + 0xafff); // 0x477ddb
        Mul((Min((ushort)(W(1, 0x1c)), 0x13) << 9) + 0xd7ff); // 0x477e23
        Mul(~((Min((ushort)(W(1, 0x2c)), 0x13) << 11))); // 0x477e71
        return Scored(); // 0x477e90
    }

    // 0x477e98: goal 18.
    ushort? Goal18()
    {
        _p = 0xffffffff; // 0x477e98
        Shared47661b(); // 0x477ea2
        Mul((Min((ushort)(W(1, 0x18)), 0x19) << 11) + 0x2fff); // 0x477ed1
        Mul((Min((ushort)(W(1, 0x16)), 0x19) << 11) + 0x2fff); // 0x477f1a
        Mul(~((Min((ushort)(W(2, 0x2e)), 0x13) << 11))); // 0x477f68
        Mul((Min((ushort)(W(1, 0x30)), 0x13) << 10) + 0xafff); // 0x477fb1
        Mul((Min((ushort)(W(1, 0x32)), 0x13) << 10) + 0xafff); // 0x477ffa
        return Scored(); // 0x478019
    }

    // 0x478021: goal 19.
    ushort? Goal19()
    {
        _p = 0xffffffff; // 0x478021
        Shared47661b(); // 0x47802b
        Mul((Min((ushort)(W(1, 0x2c)), 0x11) << 11) + 0x6fff); // 0x47805a
        Mul((Min((ushort)(W(1, 0x2e)), 0x11) << 11) + 0x6fff); // 0x4780a3
        Mul(~((Min((ushort)(W(2, 0x30)), 0x13) << 11))); // 0x4780f1
        return Scored(); // 0x478110
    }

    // 0x478118: goal 20.
    ushort? Goal20()
    {
        _p = 0xffffffff; // 0x478118
        Shared47661b(); // 0x478122
        Mul((Min((ushort)(W(1, 0x16)), 0x19) << 11) + 0x2fff); // 0x478151
        Mul((Min((ushort)(W(1, 0x2e)), 0x15) << 11) + 0x4fff); // 0x47819a
        Mul(~((Min((ushort)(W(2, 0x32)), 0x13) << 11))); // 0x4781e8
        return Scored(); // 0x478207
    }

    // 0x47820f: goal 21.
    ushort? Goal21()
    {
        _p = 0xffffffff; // 0x47820f
        Mul(~((Min((ushort)((W(2, 0x4) << 2) + W(2, 0x2)), 0x3b5) << 6))); // 0x478252
        Mul(~((Min((ushort)((W(0, 0x4) << 2) + W(0, 0x2)), 0xf9f) << 3))); // 0x4782ac
        Mul(
            (
                Min(
                    (ushort)(
                        2 * (2 * (2 * W(3, 0x36) + W(3, 0x34) + W(2, 0x36)) + W(3, 0x20) + W(2, 0x34)) + W(2, 0x20)
                    ),
                    0x6d
                ) << 9
            ) + 0x23ff
        ); // 0x478343
        Mul(
            (
                Min(
                    (ushort)(
                        2
                            * (
                                2
                                    * (
                                        2 * W(1, 0x1e)
                                        + W(1, 0x3a)
                                        + W(1, 0x32)
                                        + W(1, 0x30)
                                        + W(1, 0x16)
                                        + W(1, 0x18)
                                        + W(1, 0x1a)
                                    )
                                + W(1, 0x22)
                                + W(1, 0x24)
                                + W(1, 0x26)
                                + W(1, 0x2a)
                                + W(1, 0x2c)
                                + W(1, 0x2e)
                                + W(1, 0x38)
                                + W(1, 0x14)
                            )
                        + W(1, 0xc)
                        + W(1, 0xe)
                        + W(1, 0x10)
                        + W(1, 0x12)
                        + W(1, 0x1c)
                        + W(1, 0x28)
                    ),
                    0x1ff
                ) << 7
            )
        ); // 0x478476
        return Scored(); // 0x478495
    }

    // 0x47849d: goal 22.
    ushort? Goal22()
    {
        _p = 0xffffffff; // 0x47849d
        Mul(~((Min((ushort)((W(2, 0x4) << 2) + W(2, 0x2)), 0x1f3) << 7))); // 0x4784e0
        Mul(~((Min((ushort)((W(0, 0x4) << 2) + W(0, 0x2)), 0xbb7) << 4))); // 0x47853a
        Mul(
            (
                Min(
                    (ushort)(
                        2 * (2 * (2 * W(3, 0x36) + W(3, 0x34) + W(2, 0x36)) + W(3, 0x20) + W(2, 0x34)) + W(2, 0x20)
                    ),
                    0x31
                ) << 10
            ) + 0x37ff
        ); // 0x4785d2
        Mul(
            (
                Min(
                    (ushort)(
                        2
                            * (
                                2
                                    * (
                                        2 * W(1, 0x1e)
                                        + W(1, 0x3a)
                                        + W(1, 0x32)
                                        + W(1, 0x30)
                                        + W(1, 0x16)
                                        + W(1, 0x18)
                                        + W(1, 0x1a)
                                    )
                                + W(1, 0x22)
                                + W(1, 0x24)
                                + W(1, 0x26)
                                + W(1, 0x2a)
                                + W(1, 0x2c)
                                + W(1, 0x2e)
                                + W(1, 0x38)
                                + W(1, 0x14)
                            )
                        + W(1, 0xc)
                        + W(1, 0xe)
                        + W(1, 0x10)
                        + W(1, 0x12)
                        + W(1, 0x1c)
                        + W(1, 0x28)
                    ),
                    0x1ff
                ) << 7
            )
        ); // 0x478705
        return Scored(); // 0x478724
    }

    // 0x47872c: goal 23.
    ushort? Goal23()
    {
        _p = 0xffffffff; // 0x47872c
        Shared47661b(); // 0x478736
        Mul((Min((ushort)(W(1, 0x1a)), 0x19) << 11) + 0x2fff); // 0x478765
        Mul((Min((ushort)(W(1, 0x16)), 0x19) << 11) + 0x2fff); // 0x4787ae
        Mul(~((Min((ushort)(W(2, 0x38)), 0x13) << 11))); // 0x4787fc
        return Scored(); // 0x47881b
    }

    // 0x47895d: goal 24.
    ushort? Goal24()
    {
        _p = 0xffffffff; // 0x47895d
        Mul(~((Min((ushort)(W(0, 0x4)), 0x3b5) << 6))); // 0x478990
        Mul(~((Min((ushort)(W(2, 0x4)), 0xfb) << 8))); // 0x4789da
        Mul((Min((ushort)(W(0, 0x6) + W(0, 0x8)), 0x1b57) << 2) + 0x929f); // 0x478a2a
        Mul((Min((ushort)(W(0, 0xa)), 0x9f) << 7) + 0xafff); // 0x478a6f
        Mul((Min((ushort)(W(1, 0x3c)), 0x7ff) << 5)); // 0x478aae
        Mul((Min((ushort)(W(0, 0x3c)), 0x7ff) << 4) + 0x7fff); // 0x478af3
        Mul((Min((ushort)(W(2, 0x3e)), 0x7ff) << 5)); // 0x478b32
        Mul((Min((ushort)(W(0, 0x3e)), 0x176f) << 2) + 0xa23f); // 0x478b77
        Mul((Min((ushort)(((ushort)(W(1, 0x52)) >> 1) + W(1, 0x40)), 0xfe) << 8) + 0xff); // 0x478bcb
        Mul((Min((ushort)(((ushort)(W(0, 0x52)) >> 1) + W(0, 0x40)), 0x3ff) << 4) + 0xbfff); // 0x478c1f
        Mul((Min((ushort)(W(1, 0x40)), 0x3f) << 10)); // 0x478c62
        Mul((Min((ushort)(W(0, 0x4c)), 0xf9) << 8) + 0x5ff); // 0x478ca7
        Mul((Min((ushort)(W(0, 0x4e)), 0xf9) << 8) + 0x5ff); // 0x478cec
        Mul((Min((ushort)(W(0, 0x50)), 0x1f3) << 7) + 0x5ff); // 0x478d31
        Mul((Min((ushort)(W(0, 0x52)), 0x63) << 7) + 0xcdff); // 0x478d75
        // The start stock level at +0x162 picks the last factors: below 8 the first group, 8 to 14 the second, 15 and more none.
        if (_fields.StartStock < 8) // 0x478da7
        {
            Mul((Min((ushort)(W(2, 0x4e)), 0x3e) << 9) + 0x81ff); // 0x478ddd
            Mul((Min((ushort)(W(2, 0x50)), 0x7e) << 8) + 0x80ff); // 0x478e21
            Mul((Min((ushort)((W(2, 0xa) << 2) + W(1, 0xa)), 0xfe) << 8) + 0xff); // 0x478e76
        }
        else if (_fields.StartStock < 0xf) // 0x478d97
        {
            Mul((Min((ushort)(W(1, 0x4e)), 0x7e) << 8) + 0x80ff); // 0x478ebf
            Mul((Min((ushort)(W(1, 0x50)), 0xfe) << 7) + 0x807f); // 0x478f04
        }

        return Scored(); // 0x478f23
    }

    // 0x478823: goal 25.
    ushort? Goal25()
    {
        _p = 0xffffffff; // 0x478823
        Shared4769ed(); // 0x47882d
        Mul(~((Min((ushort)(W(3, 0x14) + W(3, 0x16) + W(3, 0x18) + W(3, 0x1a)), 0x3f) << 9))); // 0x478881
        Mul(
            ~(
                (
                    Cap(
                        (ushort)(
                            2 * (W(3, 0x42) + W(3, 0x44) + W(3, 0x46) + W(3, 0x48) + W(3, 0x56))
                            + W(2, 0x42)
                            + W(2, 0x44)
                            + W(2, 0x46)
                            + W(2, 0x48)
                            + W(2, 0x56)
                        ),
                        0xff,
                        0x18
                    ) << 8
                )
            )
        ); // 0x478936
        return Scored(); // 0x478955
    }
}
