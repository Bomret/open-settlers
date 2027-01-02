using OpenSettlers.Application.History;
using OpenSettlers.Domain.Testing;

namespace OpenSettlers.Adapters.Testing;

/// <summary>A game over a layout's map.</summary>
public static class LayoutGames
{
    /// <summary>A game on the layout's map with the made-up tables of <see cref="MadeProgram.MadeTables"/>: every step takes 100 clock units and the flag's object class is 3.</summary>
    public static Game NewGame(Layout layout, int keptEvents = EventStore.Limit) =>
        GameFactory.Create(
            MadeProgram.MadeTables(),
            layout.BuildMap(),
            setup: layout.Setup,
            keptEvents: keptEvents
        );
}
