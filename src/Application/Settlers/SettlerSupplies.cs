using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Application.Settlers;

/// <summary>
/// The settler supply of each player of the game (<c>docs/rules/new-settlers.md</c>): one <see cref="SettlerSupply"/> for each of the four
/// players, each at its player's own settler rate and started by its own castle's placement. A player that is not in the game takes part in
/// no step here: the supplies turn, and the caps are worked out, for the players in the game in player order.
/// </summary>
/// <param name="rates">The settler rate of each of the four players, by its number, 0 to 40; any other rate is refused.</param>
/// <param name="clock">The game clock.</param>
/// <param name="storages">The storages: each supply makes settlers in its player's.</param>
/// <param name="buildings">The building table: a new settler stands on the node of its storage's building.</param>
/// <param name="settlers">The settler table.</param>
/// <param name="history">The history the made settlers are recorded in.</param>
/// <param name="players">The players' blocks: which players are in the game, and the knights made.</param>
/// <param name="territory">The territory: the nodes each player owns.</param>
public sealed class SettlerSupplies(
    IReadOnlyList<int> rates,
    GameClock clock,
    StorageTable storages,
    BuildingTable buildings,
    SettlerTable settlers,
    GameHistory history,
    PlayerBlocks players,
    Territory territory
)
{
    // The share of the table a player is sure of: an eighth of it (the word at +0x58, Map_SetGeometry 0x42195c).
    const int FloorDivisor = 8;

    // A shifted land count fits 16 bits (Player_UpdateSettlerCaps, 0x42a3f1).
    const long CountLimit = 0xffff;

    readonly SettlerSupply[] _supplies =
    [
        .. Enumerable
            .Range(0, Territory.Players)
            .Select(player => new SettlerSupply(
                rates[player],
                clock,
                storages,
                buildings,
                player,
                settlers,
                history,
                players
            )),
    ];

    /// <summary>The supply of the player. Throws <see cref="ArgumentOutOfRangeException"/> for a player outside 0 to 3, naming it.</summary>
    public SettlerSupply Of(int player) => _supplies[Territory.CheckPlayer(player)];

    /// <summary>The state of each player's supply, by its number.</summary>
    internal ImmutableArray<SupplyState> State() => [.. _supplies.Select(supply => supply.State())];

    /// <summary>Each player's supply goes on from its state. Throws <see cref="ArgumentException"/> where a player has none.</summary>
    internal void Restore(ImmutableArray<SupplyState> state)
    {
        StateList.Check(state, _supplies.Length, nameof(GameState.Supplies));
        for (var player = 0; player < _supplies.Length; player++)
        {
            _supplies[player].Restore(state[player]);
        }
    }

    // The players whose byte 2 bit 6 is set, in player order: the only ones Player_MakeSettlers (0x428a75) acts on. A player out of the game
    // (PlayerSetup.OutOfGame) gives commands but takes no part.
    IEnumerable<int> InGamePlayers => Enumerable.Range(0, _supplies.Length).Where(players.HasGameBit);

    /// <summary>The turn of each supply of a player in the game, in player order, after the objects' turn (<c>Player_MakeSettlers</c>).</summary>
    public void Turn()
    {
        // 0x428a75 first sends each player's weight counter (+0x116) back to 0 where it has reached 0xffff0000 (a take-down that outweighed what was
        // counted wraps it), before it tests the in-game bit.
        for (var player = 0; player < _supplies.Length; player++)
        {
            if (players.Weight[player] > 0xfffeffff)
            {
                players.Weight[player] = 0;
            }
        }

        foreach (var player in InGamePlayers)
        {
            _supplies[player].Turn();
        }
    }

    /// <summary>
    /// The caps at phase 32 of each cycle (<c>Player_UpdateSettlerCaps</c>, <c>0x42a3f1</c>): where the settler table has fewer free slots
    /// than there are players in the game, no cap changes; else each player in the game, in player order, takes its share of the table by
    /// the nodes it owns (<c>Player_UpdateSettlerCap</c>, <c>0x42a567</c>), and its supply may make settlers while the player holds fewer.
    /// </summary>
    public void UpdateCaps()
    {
        var inGame = InGamePlayers.Count();
        if (settlers.Room < inGame)
        {
            return;
        }

        // The table's size is C, each player is sure of B = C / 8, and the players share C - B * p (0x42195c). The count p reads the byte the
        // in-game bit comes from (0x42055e), so it is the players in the game; a second party is not in the game, so it counts in neither p nor
        // n (docs/rules/new-settlers.md).
        var floor = settlers.Capacity / FloorDivisor;
        var shared = settlers.Capacity - (floor * inGame);
        var total = InGamePlayers.Sum(player => (long)territory.OwnedNodes(player));
        foreach (var player in InGamePlayers)
        {
            _supplies[player].UpdateCap(CapOf(territory.OwnedNodes(player), total, shared, floor));
        }
    }

    /// <summary>
    /// A player's cap: its share of <paramref name="shared"/> by the nodes it owns of the <paramref name="total"/> the players in the game
    /// own, plus the <paramref name="floor"/>. Both counts shift right until the total fits 16 bits; the share is the whole of
    /// <paramref name="shared"/> where the shifted counts are equal, else the player's fraction of 65536 taken of it, rounded down at both steps.
    /// </summary>
    internal static int CapOf(long owned, long total, int shared, int floor)
    {
        var shift = 0;
        while ((total >> shift) > CountLimit)
        {
            shift++;
        }

        var own = owned >> shift;
        var all = total >> shift;
        var share = own == all ? shared : (int)(own * 65536 / all * shared / 65536);

        return share + floor;
    }
}
