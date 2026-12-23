using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition.HistoryEditionLooks;

/// <summary>
/// The miner's look (<c>0x43fdf5</c>): the work's constant for a figure byte from 0x80; below it the constant of the good of a dig where he
/// has it in his hands (state 0x1d with the good of his last try, or the step out with it), by the good's number (10 stone, 11 iron ore, 13
/// coal, else gold ore); else the walk's.
/// </summary>
/// <param name="tables">The tables of the exe: the miner's adds.</param>
sealed class MinerLook(RuleTables tables) : HistoryEditionLook<Miner>
{
    readonly MinerFigureAdds _adds = tables.Get<MinerFigureAdds>(new Miner());

    /// <inheritdoc />
    public override int Add(SettlerDraw draw, int figure)
    {
        if (FigureBytes.IsWork(figure))
        {
            return _adds.Work;
        }

        var carried = draw.Activity switch
        {
            Mines mines => mines.Dug,
            WaitsOutStep { Then: PutsDownGood putting } => putting.Good,
            _ => Good.None,
        };
        if (carried.IsNone)
        {
            return _adds.Walk;
        }

        return GoodTables.CodeOf(carried) switch
        {
            10 => _adds.Stone,
            11 => _adds.IronOre,
            13 => _adds.Coal,
            _ => _adds.GoldOre,
        };
    }
}
