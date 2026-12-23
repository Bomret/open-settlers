namespace OpenSettlers.Domain.Jobs;

/// <summary>
/// The history of a finished mine's cycles (<c>docs/rules/mining.md</c>, "The word of the cycles and the empty report"): each cycle shifts
/// the record left and takes a 1 for a cycle that brought a good. The original keeps it in the word at 12 of the building, which build
/// progress also uses; <see cref="Word"/> is that word.
/// </summary>
public sealed class MineHistory
{
    // The word that says the mine has gone 15 cycles with no good since the cycle that last brought one (0x434699).
    const ushort RanDryWord = 0x8000;

    MineHistory(ushort word) => Word = word;

    /// <summary>The raw word at 12 that the exporter writes.</summary>
    public ushort Word { get; private set; }

    /// <summary>Whether the mine has gone 15 cycles with no good (stretch 9 of the miner, <c>0x434699</c>).</summary>
    public bool RanDry => Word == RanDryWord;

    /// <summary>A history that holds the word a building is left with or a recording shows.</summary>
    public static MineHistory FromWord(ushort word) => new(word);

    /// <summary>Records a cycle: the word shifts left and takes a 1 where the cycle brought a good (<c>0x43463a</c>).</summary>
    public void Record(bool dug) => Word = (ushort)((Word << 1) + (dug ? 1 : 0));
}
