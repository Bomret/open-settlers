using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition.HistoryEditionLooks;

/// <summary>
/// The boatman's look (<c>0x43f92f</c>): in his boat on his road (state 3) he takes the word of the good he carries, or the
/// add of the empty boat where he carries none, which he also takes on the way ashore (states 0x1a and 0x1b). In every other
/// state he is a walker on land, when he hands a good over too. Waiting off his node he has no settler record
/// (<see cref="SettlerFigureTables.Pick"/> draws his boat).
/// </summary>
/// <param name="tables">The tables of the exe: the adds of the boatman.</param>
sealed class BoatmanLook(RuleTables tables) : HistoryEditionLook<Boatman>
{
    readonly BoatmanFigureAdds _adds = tables.Get<BoatmanFigureAdds>(new Boatman());

    /// <inheritdoc />
    public override int Add(SettlerDraw draw, int figure) =>
        draw.Activity switch
        {
            WalksRoad when GoodTables.CodeOf(draw.Carried) is { } code && code < _adds.Carried.Length => _adds.Carried[
                code
            ],
            WalksRoad or SeeksShore or RowsToShore => _adds.Rows,
            _ => _adds.Land,
        };
}
