using System;

namespace OpenSettlers.Domain.Military;

/// <summary>
/// A player's morale, the word at +0x184 of its block. The original's player routine (0x42b1ce, once per player in phase 32)
/// forms it from the gold the player holds: <c>0x400</c> plus the player's share of the gold of the whole game, scaled by the
/// state's share word (+0x5a), then moved by the player's adjustment (+0x15e). The arithmetic keeps the routine's word widths.
/// </summary>
public readonly record struct Morale
{
    /// <summary>The morale word.</summary>
    public required int Value { get; init; }

    /// <summary>The base morale, and the morale of a player holding none of the game's gold.</summary>
    public const int Base = 0x400;

    /// <summary>The morale the routine writes where the game holds no gold at all (state +0x4c is 0).</summary>
    public const int NoGold = 0x1000;

    /// <summary>
    /// The morale of a player that holds <paramref name="gold"/> (the sum of its two accumulators) of <paramref name="totalGold"/>,
    /// the game's gold (state +0x4c), with the state's <paramref name="share"/> word and the player's <paramref name="adjustment"/>.
    /// </summary>
    public static Morale Of(long gold, long totalGold, int share, short adjustment)
    {
        var morale = NoGold;
        if (totalGold != 0)
        {
            // The routine halves both until the total fits a word, keeps the gold below the total, and takes its 16-bit fraction.
            var part = (uint)gold;
            var whole = (uint)totalGold;
            while (whole >= 0x10000)
            {
                whole >>= 1;
                part >>= 1;
            }

            if (part >= whole)
            {
                part = whole - 1;
            }

            var fraction = (uint)(((ulong)part << 16) / whole) & 0xFFFF;
            morale = (int)((((fraction * (uint)(ushort)share) >> 16) + Base) & 0xFFFF);
        }

        if (adjustment > 0)
        {
            morale = Math.Min(0xFFFF, morale + ((adjustment << 10) & 0xFFFF));
        }
        else if (adjustment < 0)
        {
            morale = morale < 0x3FF ? 1 : morale - 0x3FF;
        }

        return new Morale { Value = morale };
    }

    /// <summary>The gold total of a player, the word at +0x188: the sum of its two accumulators, capped at a word.</summary>
    public static int GoldTotal(long buildingGold, long castleGold) =>
        (int)Math.Min(0xFFFF, (uint)(buildingGold + castleGold));

    /// <summary>
    /// The strength ratio of a player, the word at +0x186: its knight <paramref name="strength"/> (+0x11a) weighted by
    /// <paramref name="morale"/>, against the <paramref name="others"/>, the sum of the other players' strengths, as a 16-bit
    /// fraction.
    /// </summary>
    public static int StrengthOf(long strength, Morale morale, long others)
    {
        var own = (uint)strength;
        var weight = (ushort)((ushort)morale.Value >> 5);
        while (own >= 0x10000)
        {
            own >>= 1;
            weight = (ushort)(weight << 1);
        }

        own = (own * weight) >> 7;
        var rest = (uint)others;
        while (own >= 0x10000 || rest >= 0x10000)
        {
            own >>= 1;
            rest >>= 1;
        }

        var ownWord = (ushort)(own >> 1);
        var restWord = (ushort)rest;
        if (ownWord == 0 || restWord == 0)
        {
            return 0;
        }

        // The routine's test is the sign of the 16-bit difference, so a gap of 0x8000 or more reads as "far ahead" too.
        var gap = (ushort)(restWord - ownWord);
        return gap == 0 || gap >= 0x8000 ? 0xFFFF : (int)(((uint)ownWord << 16) / restWord);
    }
}
