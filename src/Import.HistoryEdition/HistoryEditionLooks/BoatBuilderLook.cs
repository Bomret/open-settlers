using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition.HistoryEditionLooks;

/// <summary>
/// The boat builder's look (<c>0x440151</c>): the work's constant for a figure byte from 0x80, the carried good's for the step that
/// takes it out (state 5 with state 0xd next), and the walk's for every other.
/// </summary>
/// <param name="tables">The tables of the exe: the boat builder's adds.</param>
sealed class BoatBuilderLook(RuleTables tables) : HistoryEditionLook<BoatBuilder>
{
    readonly FoodHutFigureAdds _adds = tables.Get<FoodHutFigureAdds>(new BoatBuilder());

    /// <inheritdoc />
    public override int Add(SettlerDraw draw, int figure) =>
        FigureBytes.IsWork(figure) ? _adds.Work
        : draw.Activity is WaitsOutStep { Then: PutsDownGood } ? _adds.Carrying
        : _adds.Walk;
}
