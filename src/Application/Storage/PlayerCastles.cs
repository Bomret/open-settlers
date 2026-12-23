namespace OpenSettlers.Application.Storage;

/// <summary>The castle of every player. <see cref="PlayerBlocks"/> holds it and states what each member answers.</summary>
sealed class PlayerCastles
{
    readonly Castle?[] _castles = new Castle?[Territory.Players];

    public bool HasCastle(int player) => _castles[Territory.CheckPlayer(player)] is not null;

    public Castle? CastleOf(int player) => _castles[Territory.CheckPlayer(player)];

    public void PlaceCastle(int player, Castle castle) => _castles[Territory.CheckPlayer(player)] = castle;
}
