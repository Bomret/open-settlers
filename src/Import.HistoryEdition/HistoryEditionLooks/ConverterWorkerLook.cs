using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition.HistoryEditionLooks;

/// <summary>
/// The converter worker's look, a stand-in: the original has no figure handler for the engine's own job (ADR 0022), so an added
/// converter's worker takes the sawmiller's figures (<c>0x43fc21</c>), the saw's constant for a figure byte from 0x80, the plank's for the
/// step that takes the output out, and the walk's for every other. The figures stay inside this source (INV-0010).
/// </summary>
/// <param name="tables">The tables of the exe: the sawmiller's adds.</param>
sealed class ConverterWorkerLook(RuleTables tables) : HistoryEditionLook<ConverterWorker>
{
    readonly SawmillerFigureAdds _adds = tables.Get<SawmillerFigureAdds>(new Sawmiller());

    /// <inheritdoc />
    public override int Add(SettlerDraw draw, int figure) =>
        FigureBytes.IsWork(figure) ? _adds.Saw
        : draw.Activity is WaitsOutStep { Then: PutsDownGood } ? _adds.Carrying
        : _adds.Walk;
}
