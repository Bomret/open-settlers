using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition.HistoryEditionLooks;

/// <summary>
/// The smelter-worker's look (<c>0x43fe85</c>): the work's constant for a figure byte from 0x80 and the walk's below it. The handler has no add
/// for a carried good, so the step out with the metal draws with the walk's (<c>docs/rules/mining-buildings.md</c>).
/// </summary>
/// <param name="tables">The tables of the exe: the smelter-worker's adds.</param>
sealed class SmelterWorkerLook(RuleTables tables) : HistoryEditionLook<SmelterWorker>
{
    readonly WorkerFigureAdds _adds = tables.Get<WorkerFigureAdds>(new SmelterWorker());

    /// <inheritdoc />
    public override int Add(SettlerDraw draw, int figure) => FigureBytes.IsWork(figure) ? _adds.Work : _adds.Walk;
}
