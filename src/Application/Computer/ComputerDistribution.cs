using System;
using System.Collections.Generic;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The words the settings task's distribution half (<c>0x473795</c>, <c>docs/rules/computer-settings.md</c>) works out for a computer player from the
/// nodes it owns, the occupation of its front line, and its stock: the nine tool weights and the fourteen request words. The arithmetic is the
/// original's 16-bit arithmetic, word by word.
/// </summary>
public static class ComputerDistribution
{
    // The share of the base each tool's need takes: the shifts of the nine tools in the order of the weights (-0x80 on).
    static readonly int[] ToolShifts = [2, 0, 2, 3, 2, 2, 3, 1, 3];

    // The first stock entry of the nine tools (the word +0x3ba).
    const int FirstToolEntry = 15;

    /// <summary>
    /// The words of the player's 23 distribution settings, in the order of <see cref="DistributionSetting.All"/>.
    /// </summary>
    /// <param name="owned">The nodes the player owns (the dword <c>+0x112</c>).</param>
    /// <param name="frontOccupation">The occupation of the front line, 0 to 4 (the high nibble of the byte <c>-1</c>).</param>
    /// <param name="stock">The census's 26 stock words (<see cref="OpponentFields.Stock"/>).</param>
    public static IReadOnlyList<(DistributionSetting Setting, ushort Word)> Words(
        long owned,
        int frontOccupation,
        ReadOnlySpan<ushort> stock
    )
    {
        var words = new Dictionary<int, ushort>();

        // 0x473795 to 0x4737bd: the owned nodes held to 0x400 to 0xfff, then a share of 256.
        var low = owned >= 0x1000 ? 0xfff : (ushort)owned;
        if (low < 0x400)
        {
            low = 0x400;
        }

        var share = low >> 8;
        var most = 0;
        for (var tool = 0; tool < ToolShifts.Length; tool++)
        {
            var held = stock[FirstToolEntry + tool];
            var need = held == 0 ? 0x10 : Math.Max(0, (share >> ToolShifts[tool]) + 1 - held);
            most = tool == 0 ? need : Math.Max(most, need);
            words[-0x80 + (2 * tool)] = (ushort)(need * 0xfff);
        }

        var toolmaker = (ushort)(most * 0xfff);
        words[0x14c] = toolmaker;
        words[0x14e] = toolmaker;
        var inverse = (ushort)~toolmaker;
        var raised = Math.Min(inverse + 0xfa0, ushort.MaxValue);
        var (iron, coal) = frontOccupation switch
        {
            4 => (0, 0xffff),
            3 => (0x7530, 0x7530),
            2 => (0xc350, 0x4e20),
            1 => (0xea60, 0x2710),
            _ => (0xffff, 0x1388),
        };
        words[0x150] = (ushort)Math.Max(iron, inverse);
        var goldCoal = (ushort)Math.Max(coal, raised);
        if (stock[11] >= 10)
        {
            goldCoal = ushort.MaxValue;
        }

        words[0x154] = goldCoal;
        words[0x156] = 0xafc8;
        words[0x152] = (ushort)(((0x7f - Math.Min((int)stock[11], 0x7f)) << 8) + 0x8000);
        Grain(words, stock);
        Planks(words, stock, toolmaker);

        // 0x473ec6 to 0x474032: the food of the mines from the stock of the entries 8 to 13.
        var halves = FoodOfMines(stock, out var granite);
        words[0x140] = granite;
        var (coalFood, ironFood) = halves;
        if (granite >= 0xafc8)
        {
            coalFood >>= 1;
            ironFood >>= 1;
            if (granite >= 0xea60)
            {
                coalFood >>= 1;
                ironFood >>= 1;
            }
        }

        words[0x142] = coalFood;
        words[0x144] = ironFood;
        words[0x146] = Math.Min(ironFood, goldCoal);

        var result = new List<(DistributionSetting, ushort)>();
        foreach (var (setting, offset) in DistributionSetting.All)
        {
            result.Add((setting, words[offset]));
        }

        return result;
    }

    // 0x473da7 to 0x473e43: the grain of the pig farm and the mill from the stock of the entries 0, 2, and 5.
    static void Grain(Dictionary<int, ushort> words, ReadOnlySpan<ushort> stock)
    {
        var sum = stock[0] + stock[2];
        sum = sum > ushort.MaxValue ? ushort.MaxValue : sum + stock[5];
        if (sum > ushort.MaxValue)
        {
            sum = ushort.MaxValue;
        }

        var scaled = (ushort)(Math.Min(sum, 0x7f) << 8);
        scaled = (ushort)(scaled + scaled);
        if (scaled < 0x8000)
        {
            words[0x15a] = ushort.MaxValue;
            words[0x158] = (ushort)(scaled + 0x8000);
        }
        else
        {
            words[0x158] = ushort.MaxValue;
            words[0x15a] = (ushort)(~scaled + 0x8000);
        }
    }

    // 0x473e43 to 0x473ebc: the planks of a building site and of the boat builder.
    static void Planks(Dictionary<int, ushort> words, ReadOnlySpan<ushort> stock, ushort toolmaker)
    {
        var boat = (ushort)(Math.Max(0, 8 - stock[8]) << 11);
        if (toolmaker >= 0xc000)
        {
            words[0x148] = (ushort)~(ushort)(2 * (toolmaker - 0xc000));
            words[0x14a] = 0;
        }
        else
        {
            words[0x148] = ushort.MaxValue;
            words[0x14a] = boat;
        }
    }

    // 0x473ec6 to 0x473fe0: the coal mine's and the iron mine's food from the stock of the entries 10, 11, and 13, and the granite mine's word.
    static (ushort Coal, ushort Iron) FoodOfMines(ReadOnlySpan<ushort> stock, out ushort granite)
    {
        var quarter = (ushort)(stock[10] >> 2);
        var plus = (ushort)((ushort)(2 * stock[10]) - quarter);
        var sum = plus + stock[13];
        var supply = sum > ushort.MaxValue ? ushort.MaxValue : (ushort)sum;
        supply = (ushort)(supply + (ushort)(stock[11] - (stock[11] >> 2)));
        granite = (ushort)~(ushort)(Math.Min((int)stock[9], 0x17) << 11);
        if (supply >= quarter)
        {
            return (ushort.MaxValue, (ushort)~(ushort)(Math.Min(supply - quarter, 0xdb) << 8));
        }

        return ((ushort)~(ushort)(Math.Min(quarter - supply, 0xdb) << 8), ushort.MaxValue);
    }
}
