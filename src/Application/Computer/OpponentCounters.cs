using System;
using System.Collections.Immutable;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The four arrays of counters a computer player's ring searches fill (player block <c>+0x1dc</c> to <c>+0x33b</c>, <c>docs/rules/computer-survey.md</c>):
/// each array is 0x58 bytes, 44 words, and the four lie one after the other. The first array holds the counts of all rings of a search and
/// the others the running sum after the first rings (the arrays 3, 2, and 1 after the rings that <see cref="RingSearches"/> names). A counter
/// is named by its byte offset in the array, as the original's tables name it, so an offset past the array's end reaches the next array, as it
/// does in the original's memory.
/// </summary>
public sealed class OpponentCounters
{
    /// <summary>The number of arrays.</summary>
    public const int Arrays = 4;

    /// <summary>The number of words of an array.</summary>
    public const int ArrayWords = 44;

    readonly ushort[] _words = new ushort[Arrays * ArrayWords];

    /// <summary>The words of the arrays, one array after the other.</summary>
    internal ImmutableArray<ushort> State() => [.. _words];

    /// <summary>Takes back the words <see cref="State"/> gave. Throws <see cref="ArgumentException"/> where they are more or fewer.</summary>
    internal void Restore(ImmutableArray<ushort> words) =>
        StateList.Take(words, _words, nameof(OpponentState.Counters));

    /// <summary>The word of an array, counted from 0; the counter at byte offset 2 * <paramref name="word"/>.</summary>
    public ushort this[int array, int word] => _words[(array * ArrayWords) + word];

    /// <summary>Puts a word of an array; a test starts the arrays from known words with it.</summary>
    public void Set(int array, int word, ushort value) => _words[(array * ArrayWords) + word] = value;

    /// <summary>Adds a weight to the counter at a byte offset of the first array; the word wraps at 16 bits.</summary>
    internal void Add(int offset, int weight) => _words[offset / 2] += (ushort)weight;

    /// <summary>Puts a word at a byte offset of the first array.</summary>
    internal void Put(int offset, ushort value) => _words[offset / 2] = value;

    /// <summary>Clears the first array (<c>0x478f52</c>).</summary>
    internal void ClearFirst() => Array.Clear(_words, 0, ArrayWords);

    /// <summary>Copies the first array over another (the steps <c>0x479a9a</c>, <c>0x479abc</c>, and <c>0x479ade</c>).</summary>
    internal void CopyFirstTo(int array) => Array.Copy(_words, 0, _words, array * ArrayWords, ArrayWords);
}
