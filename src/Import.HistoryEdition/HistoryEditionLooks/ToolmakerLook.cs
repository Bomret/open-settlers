using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition.HistoryEditionLooks;

/// <summary>
/// The toolmaker's look (<c>0x4401e1</c>): the work's constant for a figure byte from 0x80 and the walk's below it. The handler has no add
/// for a carried good, so the step out with the tool draws with the walk's (<c>docs/rules/mining-buildings.md</c>).
/// </summary>
/// <param name="tables">The tables of the exe: the toolmaker's adds.</param>
sealed class ToolmakerLook(RuleTables tables) : HistoryEditionLook<Toolmaker>
{
    readonly WorkerFigureAdds _adds = tables.Get<WorkerFigureAdds>(new Toolmaker());

    /// <inheritdoc />
    public override int Add(SettlerDraw draw, int figure) => FigureBytes.IsWork(figure) ? _adds.Work : _adds.Walk;
}
