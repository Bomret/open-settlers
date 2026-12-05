using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The values the original keeps in a player's block that a rule reads for that player (<c>docs/rules/program-index.md</c>, "Player
/// blocks"), as far as the engine holds them. The owned nodes (<c>+0x112</c>) live in <see cref="Territory"/>. Player 0's counts of knights
/// are not held, since no rule of player 0 reads them; a second party's are, since the mission start counts the knights it creates
/// (<c>0x41f2d2</c>). Every player has its military settings (<see cref="Military"/>) and its count of knights defending the castle.
/// </summary>
/// <remarks>Blocks whose military settings start from <paramref name="militaryDefaults"/>.</remarks>
/// <param name="militaryDefaults">The start values of the military settings (<see cref="RuleTables.MilitaryDefaults"/>).</param>
public sealed class PlayerBlocks(IReadOnlyDictionary<MilitarySetting, int> militaryDefaults)
{
    /// <summary>The knights the player has made (the dword <c>+0x11a</c>).</summary>
    public int[] KnightsMade { get; } = new int[Territory.Players];

    /// <summary>The player's count of knights among its settlers (the word <c>-0xe</c>).</summary>
    public int[] Knights { get; } = new int[Territory.Players];

    /// <summary>The knights that stand as defenders in the player's castle, state <c>0x4b</c> (the word <c>+0x18c</c>).</summary>
    public int[] Defenders { get; } = new int[Territory.Players];

    /// <summary>The player's military settings (the bytes <c>-4</c> to <c>-1</c>, byte 2 bit 1, and the word <c>+0x18a</c>).</summary>
    public MilitarySettings[] Military { get; } =
    [.. Enumerable.Range(0, Territory.Players).Select(_ => new MilitarySettings(militaryDefaults))];

    /// <summary>
    /// Gives the player the military settings the mission start writes for a mission's second party (<c>0x41eeeb</c> stores
    /// <c>0x44444444</c> at <c>-4</c> of its block, before its first building): occupation 4 and kept minimum 4 on all four lines, so its
    /// buildings want their full room whatever the enemy distance. A game with no second party never calls it and keeps its digest.
    /// </summary>
    public void StartSecondParty(int player)
    {
        for (var line = 0; line < MilitarySetting.Lines; line++)
        {
            Military[player].TrySet(MilitarySetting.Occupation(line), 4);
            Military[player].TrySet(MilitarySetting.Kept(line), 4);
        }
    }
}
