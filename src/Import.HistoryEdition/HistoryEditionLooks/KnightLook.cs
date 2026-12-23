using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition.HistoryEditionLooks;

/// <summary>
/// The knight's look (<c>0x4404ab</c> for the first level, <c>0x4404de</c> and the next three for the others): for a figure byte from 0xc0 the
/// high add, from 0x80 below it the fight's (after the sound call <c>0x440611</c>), and below 0x80 the walk's, each of the knight's own level
/// (<c>docs/rules/military-fight.md</c>, "Drawing the fight").
/// </summary>
/// <param name="tables">The tables of the exe: each level's adds.</param>
sealed class KnightLook(RuleTables tables) : HistoryEditionLook<Knight>
{
    // The handler tests the figure byte against 0xc0 after the test of bit 7 (0x4404b2).
    const int HighFigure = 0xc0;

    /// <inheritdoc />
    public override int Add(SettlerDraw draw, int figure)
    {
        if (!FigureBytes.IsWork(figure))
        {
            return tables.Get<FigureAdds>(draw.Job).Walk;
        }

        return figure >= HighFigure
            ? tables.Get<FigureAdds>(draw.Job).Cutting
            : tables.Get<FightFigureAdds>(draw.Job).Fight;
    }
}
