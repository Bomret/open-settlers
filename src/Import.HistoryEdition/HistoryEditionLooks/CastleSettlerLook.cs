using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition.HistoryEditionLooks;

/// <summary>
/// The look of a storage's keeper (<c>0x43f8a4</c>): the carrier's figure. On the step out of the door that lays a good down next (state 5
/// with state 0xd next) it adds the word of the good (byte 11), as the carrier's look does; on his other steps he holds none.
/// </summary>
/// <param name="tables">The tables of the exe: for each good the word a carrier carrying it adds.</param>
sealed class CastleSettlerLook(RuleTables tables) : HistoryEditionLook<CastleSettler>
{
    readonly FigureTables _figures = tables.Figures;

    /// <inheritdoc />
    public override int Add(SettlerDraw draw, int figure) =>
        draw.Activity is WaitsOutStep { Then: PutsDownGood putting } && GoodTables.CodeOf(putting.Good) is { } code
            ? _figures.CarriedWord(code)
            : 0;
}
