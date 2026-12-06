using System;
using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The values the original keeps in a player's block that a rule reads for that player (<c>docs/rules/program-index.md</c>, "Player
/// blocks"), as far as the engine holds them. The owned nodes (<c>+0x112</c>) live in <see cref="Territory"/>. Every player has its
/// knights by level and their strength (<see cref="KnightsAt"/>, <see cref="Strength"/>), the gold its buildings and its castle hold
/// and the morale they set (<see cref="Morale"/>, <c>docs/rules/military-gold.md</c>), its military settings (<see cref="Military"/>),
/// and its count of knights defending the castle.
/// </summary>
/// <remarks>Blocks whose military settings start from <paramref name="militaryDefaults"/>.</remarks>
/// <param name="militaryDefaults">The start values of the military settings (<see cref="RuleTables.MilitaryDefaults"/>).</param>
public sealed class PlayerBlocks(IReadOnlyDictionary<MilitarySetting, int> militaryDefaults)
{
    /// <summary>The state's word <c>+0x5a</c> for one player in the game: <c>0x421cdc</c> multiplies the number of players by it.</summary>
    const int ShareOfOnePlayer = 0x2800;

    /// <summary>The player's knight strength (the dword <c>+0x11a</c>): each knight weighs 2 to the power of its level.</summary>
    public int[] Strength { get; } = new int[Territory.Players];

    /// <summary>The player's count of knights of each level 0 to 4 (the words <c>-0xe</c>, <c>-0xc</c>, <c>-0xa</c>, <c>-8</c>, <c>-6</c>).</summary>
    public int[][] KnightsAt { get; } =
    [.. Enumerable.Range(0, Territory.Players).Select(_ => new int[Knight.LastLevel + 1])];

    /// <summary>The gold the player's military buildings hold, summed by their handlers since the last morale step (the dword <c>+0x17c</c>).</summary>
    public int[] GoldInBuildings { get; } = new int[Territory.Players];

    /// <summary>The room for gold of the buildings that added their gold to <see cref="GoldInBuildings"/> (the dword <c>+0x178</c>).</summary>
    public int[] GoldRoom { get; } = new int[Territory.Players];

    /// <summary>The gold the player's castle holds, summed by its handler since the last morale step (the dword <c>+0x180</c>).</summary>
    public int[] CastleGold { get; } = new int[Territory.Players];

    /// <summary>The morale each morale step wrote (the word <c>+0x184</c>); 0 before the first step.</summary>
    public Morale[] Morale { get; } = new Morale[Territory.Players];

    /// <summary>The strength ratio each morale step wrote (the word <c>+0x186</c>).</summary>
    public int[] StrengthRatio { get; } = new int[Territory.Players];

    /// <summary>The gold total each morale step wrote (the word <c>+0x188</c>).</summary>
    public int[] GoldTotal { get; } = new int[Territory.Players];

    /// <summary>
    /// The adjustment of the morale (the word <c>+0x15e</c>): the morale step adds it to the player's morale. The capture of a castle
    /// raises the conqueror's by one (<see cref="CastleConquered"/>, <c>0x4304f6</c> to <c>0x430540</c>); it starts at 0.
    /// </summary>
    public short[] Adjustment { get; } = new short[Territory.Players];

    /// <summary>The knights that stand as defenders in the player's castle, state <c>0x4b</c> (the word <c>+0x18c</c>).</summary>
    public int[] Defenders { get; } = new int[Territory.Players];

    /// <summary>The player's military settings (the bytes <c>-4</c> to <c>-1</c>, byte 2 bit 1, and the word <c>+0x18a</c>).</summary>
    public MilitarySettings[] Military { get; } =
    [.. Enumerable.Range(0, Territory.Players).Select(_ => new MilitarySettings(militaryDefaults))];

    /// <summary>The number of players in the game, 1 until a second party starts.</summary>
    public int InGame { get; private set; } = 1;

    /// <summary>The state's word <c>+0x5a</c>: the share each player's gold is scaled by (<c>0x421cdc</c>, the players in the game times <c>0x2800</c>).</summary>
    public int Share => InGame * ShareOfOnePlayer;

    /// <summary>A knight of a level is made (<c>0x44333d</c> and <c>0x41f2d2</c>): its count and the player's strength rise.</summary>
    public void KnightMade(int player, int level = 0)
    {
        KnightsAt[player][level]++;
        Strength[player] += 1 << level;
    }

    /// <summary>A player takes another player's castle: the adjustment of the player's morale rises by one (<see cref="Adjustment"/>).</summary>
    public void CastleConquered(int player) => Adjustment[player]++;

    /// <summary>A knight is promoted from a level (<c>0x439635</c> and its siblings): its count moves up a level and its weight doubles.</summary>
    public void KnightPromoted(int player, int level)
    {
        KnightsAt[player][level]--;
        KnightsAt[player][level + 1]++;
        Strength[player] += 1 << level;
    }

    /// <summary>
    /// The morale step of the phase routine (<c>0x42b18d</c>, once for each of the four players): the gold the buildings and the castle added
    /// since the last step sets the player's gold total, morale, and strength ratio, and the accumulators go back to 0.
    /// </summary>
    /// <param name="totalGold">The gold of the whole game (the state's word <c>+0x4c</c>, <see cref="Map.Resource1Total"/>).</param>
    public void StepMorale(long totalGold)
    {
        for (var player = 0; player < Territory.Players; player++)
        {
            var held = (long)GoldInBuildings[player] + CastleGold[player];
            GoldTotal[player] = Domain.Morale.GoldTotal(GoldInBuildings[player], CastleGold[player]);
            var morale = Domain.Morale.Of(held, totalGold, Share, Adjustment[player]);
            Morale[player] = morale;
            var others = Enumerable
                .Range(0, Territory.Players)
                .Where(other => other != player)
                .Sum(other => (long)Strength[other]);
            StrengthRatio[player] = Domain.Morale.StrengthOf(Strength[player], morale, others);
            GoldInBuildings[player] = 0;
            GoldRoom[player] = 0;
            CastleGold[player] = 0;
        }
    }

    /// <summary>
    /// Gives the player the military settings the mission start writes for a mission's second party (<c>0x41eeeb</c> stores
    /// <c>0x44444444</c> at <c>-4</c> of its block, before its first building): occupation 4 and kept minimum 4 on all four lines, so its
    /// buildings want their full room whatever the enemy distance. A game with no second party never calls it and keeps its digest.
    /// </summary>
    public void StartSecondParty(int player)
    {
        InGame = Math.Max(InGame, player + 1);
        for (var line = 0; line < MilitarySetting.Lines; line++)
        {
            Military[player].TrySet(MilitarySetting.Occupation(line), 4);
            Military[player].TrySet(MilitarySetting.Kept(line), 4);
        }
    }
}
