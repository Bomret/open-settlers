using System;
using System.Collections.Generic;

namespace OpenSettlers.Application.Computer;

/// <summary>What one storage of the player holds that the knights' recruiting reads: the words <c>+0x36</c>, <c>+0x38</c>, and <c>+0x40</c> of its item.</summary>
public readonly record struct StorageSummary
{
    /// <summary>The swords.</summary>
    public required int Swords { get; init; }

    /// <summary>The shields.</summary>
    public required int Shields { get; init; }

    /// <summary>The settlers without a job that wait in it.</summary>
    public required int Jobless { get; init; }
}

/// <summary>
/// What the military half of the settings task (<c>0x46cf43</c>, <c>docs/rules/computer-settings.md</c>) decides for a computer player.
/// </summary>
public sealed record MilitaryPlan
{
    /// <summary>The attackers setting: strong where the draw is below the character's word.</summary>
    public required bool Strong { get; init; }

    /// <summary>Whether the settler countdowns start (the write at <c>0x46d0b6</c>).</summary>
    public required bool StartSurge { get; init; }

    /// <summary>The knights to make from waiting settlers; 0 for none.</summary>
    public required int Recruit { get; init; }

    /// <summary>The castle's wanted defenders, 3 to 99.</summary>
    public required int Defenders { get; init; }

    /// <summary>The player's knights of every level (the word <c>+0x1ac</c>).</summary>
    public required ushort KnightTotal { get; init; }

    /// <summary>The military level before the character's cap (the word <c>+0x1aa</c>), 0 to 16.</summary>
    public required int Level { get; init; }

    /// <summary>The occupation of the four lines, from the hinterland to the front line.</summary>
    public required int[] Occupation { get; init; }

    /// <summary>The kept minimum of the four lines.</summary>
    public required int[] Kept { get; init; }
}

/// <summary>
/// The arithmetic of the settings task's military half, in the original's 16-bit words: the attackers draw, the surge test, the knights it recruits,
/// the castle's defenders, the military level, and the occupation of the four lines.
/// </summary>
public static class ComputerMilitary
{
    // The occupation of the four lines for each level (the table at 0x46d5ff): 17 rows, the row of a level 16 minus the level; a row holds the lines
    // from the front line (the byte -1) back to the hinterland.
    static readonly int[] Rows =
    [
        4,
        4,
        4,
        4,
        4,
        4,
        4,
        3,
        4,
        4,
        4,
        2,
        4,
        4,
        3,
        2,
        4,
        4,
        3,
        1,
        4,
        4,
        2,
        1,
        4,
        3,
        2,
        1,
        4,
        3,
        2,
        0,
        4,
        3,
        1,
        0,
        4,
        3,
        0,
        0,
        4,
        2,
        0,
        0,
        4,
        1,
        0,
        0,
        3,
        1,
        0,
        0,
        2,
        1,
        0,
        0,
        2,
        0,
        0,
        0,
        1,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
    ];

    // The knights a building of each occupation holds, for the guard hut, the watchtower, and the large castle (the table at 0x46d643).
    static readonly int[][] Rooms =
    [
        [1, 1, 2, 2, 3],
        [1, 2, 3, 4, 6],
        [1, 3, 6, 9, 12],
    ];

    const int Lines = 4;
    const int Levels = 16;

    /// <summary>The plan for the state of the player (the inputs are the words the task reads).</summary>
    /// <param name="draw">The word the generator's step gives.</param>
    /// <param name="levelCap">The character's cap of the level (<c>+0x18e</c>).</param>
    /// <param name="strongBelow">The character's word the draw is held against (<c>+0x196</c>).</param>
    /// <param name="first">The countdown <c>+0x1b0</c>.</param>
    /// <param name="surge">The countdown <c>+0x170</c>.</param>
    /// <param name="knights">The knights by level (<c>-0xe</c> to <c>-6</c>).</param>
    /// <param name="waiting">The census's waiting settlers by job.</param>
    /// <param name="untyped">The words <c>+0x18</c>, <c>+0x2c</c>, and <c>+0x2e</c> of the block.</param>
    /// <param name="counts">The finished guard huts, watchtowers, and large castles by their enemy distance: 12 counts, the type's four after another.</param>
    /// <param name="storages">The player's storages.</param>
    public static MilitaryPlan Plan(
        ushort draw,
        ushort levelCap,
        ushort strongBelow,
        int first,
        int surge,
        ReadOnlySpan<ushort> knights,
        ReadOnlySpan<ushort> waiting,
        ReadOnlySpan<ushort> untyped,
        ReadOnlySpan<ushort> counts,
        IEnumerable<StorageSummary> storages
    )
    {
        var startSurge = first == 0 && surge == 0 && SurgeBelow(knights, waiting, untyped);
        var recruit = Recruit(storages);
        ushort total = 0;
        foreach (var count in knights)
        {
            total += count;
        }

        var defenders = Defenders(total);
        var free = (ushort)(total < defenders ? 0 : total - defenders);
        free -= (ushort)(free >> 3);
        var level = LevelOf(free, counts);
        var row = Levels - Math.Min(level, (int)levelCap);
        var occupation = new int[Lines];
        var kept = new int[Lines];
        for (var line = 0; line < Lines; line++)
        {
            var wanted = Rows[(row * Lines) + (Lines - 1 - line)];
            occupation[line] = wanted;
            kept[line] = line == Lines - 1 && wanted == 3 ? 1 : Math.Max(wanted + line - 4, 0);
        }

        return new MilitaryPlan
        {
            Strong = draw < strongBelow,
            StartSurge = startSurge,
            Recruit = recruit,
            Defenders = defenders,
            KnightTotal = total,
            Level = level,
            Occupation = occupation,
            Kept = kept,
        };
    }

    // 0x46cfa8 to 0x46d0b1: the waiting knights of the high levels against the knights at work and against the words +0x18, +0x2c, and +0x2e.
    // A sum that carries is 0xffff.
    static bool SurgeBelow(ReadOnlySpan<ushort> knights, ReadOnlySpan<ushort> waiting, ReadOnlySpan<ushort> untyped)
    {
        var above = Plus(Twice(Plus(Twice(waiting[26]), waiting[25])), waiting[24]);
        var weight = Twice(Plus(Twice(Plus(Twice(untyped[2]), untyped[1])), untyped[0]));

        return Word(weight) < Strength(knights, waiting) && Word(weight) < Word(above);
    }

    // A word that a carry saturates is held as an int past 0xffff (the original stops at the carry): a step on it stays there.
    const int Carried = 0x10000;

    static int Word(int value) => Math.Min(value, ushort.MaxValue);

    static int Twice(int value) => value >= Carried || value * 2 >= Carried ? Carried : value * 2;

    static int Plus(int value, int other) => value >= Carried || value + other >= Carried ? Carried : value + other;

    // 0x46cfed to 0x46d04b: the knights of the first three levels at work, weighted 4, 2, and 1. A carry of the first double or of a sum ends the sum
    // with 0xffff; the second double does not check its carry.
    static int Strength(ReadOnlySpan<ushort> knights, ReadOnlySpan<ushort> waiting)
    {
        var step = Plus(Twice((ushort)(knights[0] - waiting[22])), knights[1]);
        if (step >= Carried)
        {
            return ushort.MaxValue;
        }

        step = Plus((ushort)(2 * (ushort)(step - waiting[23])), knights[2]);

        return step >= Carried ? ushort.MaxValue : (ushort)(step - waiting[24]);
    }

    // 0x46d0f7 to 0x46d222: the knights the storages can make against the settlers without a job, of which the task keeps ten.
    static int Recruit(IEnumerable<StorageSummary> storages)
    {
        ushort jobless = 0;
        ushort makeable = 0;
        foreach (var storage in storages)
        {
            var count = (ushort)storage.Jobless;
            jobless += count;
            makeable += Math.Min(count, Math.Min((ushort)storage.Swords, (ushort)storage.Shields));
        }

        if (makeable == 0 || jobless < 10)
        {
            return 0;
        }

        var left = (ushort)(jobless - makeable);
        if (left >= 10)
        {
            return makeable;
        }

        var short_ = 10 - left;

        return makeable > short_ ? makeable - short_ : 0;
    }

    // 0x46d399 to 0x46d3dd: the castle's defenders grow with the knights, more slowly past 30 and past 50.
    static int Defenders(ushort total)
    {
        var defenders = (total >> 2) + 3;
        if (defenders >= 0x1e)
        {
            defenders = (defenders >> 1) + 0xf;
            if (defenders >= 0x32)
            {
                defenders = (defenders >> 1) + 0x19;
            }
        }

        return Math.Min(defenders, 0x63);
    }

    // 0x46d40d to 0x46d546: the highest level whose rows of occupations the free knights fill, 0 where none does.
    static int LevelOf(ushort free, ReadOnlySpan<ushort> counts)
    {
        for (var level = Levels - 1; level >= 0; level--)
        {
            var row = Levels - 1 - level;
            ushort sum = 0;
            for (var line = 0; line < Lines; line++)
            {
                var wanted = Rows[(row * Lines) + (Lines - 1 - line)];
                for (var kind = 0; kind < Rooms.Length; kind++)
                {
                    sum += (ushort)(Rooms[kind][wanted] * counts[(kind * Lines) + line]);
                }
            }

            if (free >= sum)
            {
                return level + 1;
            }
        }

        return 0;
    }
}
