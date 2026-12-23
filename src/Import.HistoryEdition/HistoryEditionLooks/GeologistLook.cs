using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition.HistoryEditionLooks;

/// <summary>
/// The geologist's look (<c>0x4403f5</c>): the work's constant for a figure byte from 0x80 and the walk's below it. The handler has no add
/// for a carried good (<c>docs/rules/mining-buildings.md</c>).
/// </summary>
/// <param name="tables">The tables of the exe: the geologist's adds.</param>
sealed class GeologistLook(RuleTables tables) : HistoryEditionLook<Geologist>
{
    readonly WorkerFigureAdds _adds = tables.Get<WorkerFigureAdds>(new Geologist());

    /// <inheritdoc />
    public override int Add(SettlerDraw draw, int figure) => FigureBytes.IsWork(figure) ? _adds.Work : _adds.Walk;
}
