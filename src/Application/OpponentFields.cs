namespace OpenSettlers.Simulation;

/// <summary>
/// The fields of a computer player's block that the goal conditions read
/// (<c>docs/rules/computer-survey.md</c>, "The goal conditions"). They are the opponent's own state. The original's census and setup write them;
/// the engine's setup writes the start stock level, and the words the census writes keep their start value, a zeroed block's, until its task is ported.
/// </summary>
public sealed class OpponentFields
{
    /// <summary>The word at <c>+0x368</c> of the player block; the flag condition (<c>0x476b2d</c>) tests it. Start value 0.</summary>
    public ushort Field368 { get; set; }

    /// <summary>The word at <c>+0x3ac</c> of the player block; the flag condition (<c>0x476b39</c>) tests it when the word at <c>+0x368</c> is 0. Start value 0.</summary>
    public ushort Field3ac { get; set; }

    /// <summary>
    /// The byte at <c>+0x162</c>, the player's start stock level (0 to 49, <c>docs/rules/castle.md</c>, "The start stock"); the castle condition
    /// (<c>0x478d97</c>) picks its last factors by it. The player setup writes it (<c>0x42055e</c>); the engine takes it from the setup
    /// (<see cref="PlayerSetup.StockLevel"/>), and a setup that names none gives the level the game hands its castles.
    /// </summary>
    public byte StartStock { get; set; }

    /// <summary>
    /// Byte <c>+3</c> of the player block, of which the build-site evaluator writes bits 0 and 1 (<see cref="SiteBits"/>); the survey reads them
    /// for the goal mask (<c>0x474f95</c> to <c>0x474fc4</c>). Bit 0 is written only where the evaluator reaches its scan, so it keeps its
    /// value from an earlier judgment. Start value 0.
    /// </summary>
    public byte SiteBits { get; set; }

    /// <summary>The four arrays of counters the ring searches fill (<c>+0x1dc</c>); the arrays a search does not copy into keep their words from the last one.</summary>
    public OpponentCounters Counters { get; } = new();
}
