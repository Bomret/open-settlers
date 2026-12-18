namespace OpenSettlers.Simulation;

public sealed partial class PlayerBlocks
{
    readonly Castle?[] _castles = new Castle?[Territory.Players];

    /// <summary>
    /// Whether the player's castle bit is set (bit 0 of byte 2 of its block, <c>docs/rules/castle.md</c>): the player's castle was placed.
    /// The bit is state of the player and stays set where the castle's storage item is gone. Throws <see cref="System.ArgumentOutOfRangeException"/>
    /// for a player outside 0 to 3, naming it.
    /// </summary>
    public bool HasCastle(int player) => _castles[Territory.CheckPlayer(player)] is not null;

    /// <summary>The node of the player's castle, or null while the castle bit is clear. It stays with the player beside the bit.</summary>
    public Castle? CastleOf(int player) => _castles[Territory.CheckPlayer(player)];

    /// <summary>The player's castle stands on <paramref name="castle"/>: the castle bit is set.</summary>
    public void PlaceCastle(int player, Castle castle) => _castles[Territory.CheckPlayer(player)] = castle;
}
