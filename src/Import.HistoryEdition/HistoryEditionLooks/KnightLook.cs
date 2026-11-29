using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition;

/// <summary>
/// The knight's look (<c>0x4404ab</c> for the first level, <c>0x4404de</c> and the next three for the others): the high add for a figure byte from
/// 0x80 (the original's 0xc0 and up, <see cref="KnightTables"/> names the fight frames between) and the walk's below it, of the
/// knight's own level.
/// </summary>
/// <param name="tables">The tables of the exe: each level's adds.</param>
sealed class KnightLook(RuleTables tables) : HistoryEditionLook<Knight>
{
    /// <inheritdoc />
    public override int Add(SettlerDraw draw, int figure)
    {
        var adds = tables.Get<FigureAdds>(draw.Job);

        return FigureBytes.IsWork(figure) ? adds.Cutting : adds.Walk;
    }
}
