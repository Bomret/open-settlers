namespace OpenSettlers.Simulation;

/// <summary>
/// The fields of a computer player's block that the goal conditions read and that no rule of the engine writes yet
/// (<c>docs/rules/computer-survey.md</c>, "The goal conditions"). They are the opponent's own state. The original's census and setup write them;
/// the engine's census task and setup do so when they are ported, and until then each holds its start value: a block that is zeroed.
/// </summary>
public sealed class OpponentFields
{
    /// <summary>The word at <c>+0x368</c> of the player block; the flag condition (<c>0x476b2d</c>) tests it. Start value 0.</summary>
    public ushort Field368 { get; set; }

    /// <summary>The word at <c>+0x3ac</c> of the player block; the flag condition (<c>0x476b39</c>) tests it when the word at <c>+0x368</c> is 0. Start value 0.</summary>
    public ushort Field3ac { get; set; }

    /// <summary>
    /// The byte at <c>+0x162</c>, the player's start stock level (0 to 49, <c>docs/rules/castle.md</c>, "The start stock"); the castle condition
    /// (<c>0x478d97</c>) picks its last factors by it. The setup writes it, so the survey's caller hands the game's level where it runs a computer
    /// player; the zeroed start value is level 0.
    /// </summary>
    public byte StartStock { get; set; }
}
