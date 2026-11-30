using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition;

/// <summary>
/// The miner's look (<c>0x43fdf5</c>): the work's constant for a figure byte from 0x80 and the walk's below it. The frames of a carried good
/// belong to the slices that port the job's work.
/// </summary>
/// <param name="tables">The tables of the exe: the miner's adds.</param>
sealed class MinerLook(RuleTables tables) : HistoryEditionLook<Miner>
{
    readonly WorkerFigureAdds _adds = tables.Get<WorkerFigureAdds>(new Miner());

    /// <inheritdoc />
    public override int Add(SettlerDraw draw, int figure) => FigureBytes.IsWork(figure) ? _adds.Work : _adds.Walk;
}
