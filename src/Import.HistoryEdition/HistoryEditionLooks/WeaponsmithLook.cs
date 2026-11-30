using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition;

/// <summary>
/// The weaponsmith's look (<c>0x44034c</c>): the work's constant for a figure byte from 0x80 and the walk's below it. The frames of a carried good
/// belong to the slices that port the job's work.
/// </summary>
/// <param name="tables">The tables of the exe: the weaponsmith's adds.</param>
sealed class WeaponsmithLook(RuleTables tables) : HistoryEditionLook<Weaponsmith>
{
    readonly WorkerFigureAdds _adds = tables.Get<WorkerFigureAdds>(new Weaponsmith());

    /// <inheritdoc />
    public override int Add(SettlerDraw draw, int figure) => FigureBytes.IsWork(figure) ? _adds.Work : _adds.Walk;
}
