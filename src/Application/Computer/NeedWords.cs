using System.Linq;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The words of a computer player's block that the build task's need routines read and write (<c>docs/rules/computer-build.md</c>), under the
/// original's byte offsets. The words <c>+0x2</c> to <c>+0x2e</c> count the finished buildings of the type <c>(offset - 2) / 2</c>, the words
/// <c>+0x30</c> to <c>+0x5e</c> its building sites; the census words, the goal timers, the site lists, and the needs follow
/// (<c>docs/rules/computer-executor.md</c>); the words <c>-0x80</c> to <c>-0x70</c> are the tool weights of the distribution settings. A routine
/// reads and writes words only.
/// </summary>
public sealed class NeedWords
{
    // The image starts at -0x100 and ends at 0xa00.
    const int Bias = 0x100;

    const int Length = (Bias + 0xa00) / 2;

    readonly ushort[] _words = new ushort[Length];

    /// <summary>The word at the byte offset <paramref name="offset"/> of the block (even, from -0x100 below 0x900).</summary>
    public ushort this[int offset]
    {
        get => _words[(offset + Bias) >> 1];
        set => _words[(offset + Bias) >> 1] = value;
    }

    /// <summary>The 25 need words (<c>+0x3d0</c> on), the need of the goal <c>k + 1</c> at index <c>k</c>.</summary>
    internal ushort[] Needs() => [.. Enumerable.Range(0, 25).Select(goal => this[0x3d0 + 2 * goal])];

    /// <summary>The sum of the eight scores of the site list at <paramref name="list"/> divided by 8 (<c>0x47403d</c>): its entries are 6 bytes apart, the score first.</summary>
    internal int ListAverage(int list)
    {
        var sum = 0;
        for (var entry = 0; entry < 8; entry++)
        {
            sum += this[list + 6 * entry];
        }

        return sum >> 3;
    }

    /// <summary>
    /// What the second list helper (<c>0x4740e4</c>) gives: its eight steps all compare the first score of the list (the original's loop adds no
    /// displacement), so the result is that score with its low bit cleared (the sum of its two halves).
    /// <b>Oddity:</b> the helper is meant to rank the entries; the engine does as the original does.
    /// </summary>
    internal ushort ListTop(int list) => (ushort)(this[list] & 0xfffe);
}
