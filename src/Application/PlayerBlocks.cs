namespace OpenSettlers.Simulation;

/// <summary>
/// The values the original keeps in a player's block that a rule reads for that player (<c>docs/rules/program-index.md</c>, "Player
/// blocks"), as far as the engine holds them. The owned nodes (<c>+0x112</c>) live in <see cref="Territory"/>. Player 0's counts of knights
/// are not held, since no rule of player 0 reads them; a second party's are, since the mission start counts the knights it creates
/// (<c>0x41f2d2</c>).
/// </summary>
public sealed class PlayerBlocks
{
    /// <summary>The knights the player has made (the dword <c>+0x11a</c>).</summary>
    public int[] KnightsMade { get; } = new int[Territory.Players];

    /// <summary>The player's count of knights among its settlers (the word <c>-0xe</c>).</summary>
    public int[] Knights { get; } = new int[Territory.Players];
}
