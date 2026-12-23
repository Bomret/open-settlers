using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Adapters.Simulation;

// Puts the steps of a layout in a game. A refusal names the file and the entry and stops the build.
static class LayoutBuilder
{
    public static string? Apply(Game game, IReadOnlyList<LayoutStep> steps, string file)
    {
        game.SetLayoutMode(true);
        try
        {
            return Build(game, steps, file);
        }
        finally
        {
            game.SetLayoutMode(false);
        }
    }

    // The entries one at a time; the game records their events with the cause layout (Causes.InLayout).
    static string? Build(Game game, IReadOnlyList<LayoutStep> steps, string file)
    {
        foreach (var step in steps)
        {
            if (step.Place is not null)
            {
                if (step.Place(game) is { } reason)
                {
                    return $"{file}: {step.Name}: {reason}";
                }

                continue;
            }

            if (step.Check?.Invoke(game) is { } refused)
            {
                return $"{file}: {step.Name}: {refused}";
            }

            var revision = game.Revision;
            game.Enqueue(step.Command with { Tick = game.TickCount });
            game.ApplyCommands();
            if (game.Revision == revision)
            {
                return $"{file}: {step.Name}: {Refusal(step.Command.Kind)}";
            }
        }

        return null;
    }

    // Why the original refuses each kind of command (the documentation of the command kind).
    static string Refusal(int kind) =>
        kind switch
        {
            CommandKind.PlaceCastle => "the node is no castle site, the original refuses it there",
            CommandKind.PlaceFlag =>
                "the original's flag button does not allow a flag on the node: the castle must stand, and the node "
                    + "must hold no flag, no building, and no object that blocks it",
            CommandKind.BuildRoad =>
                "a step is not allowed where the original's road drawing allows it, or the last step reaches no "
                    + "flag; list the flag at the end before the road",
            _ => BuildingRefusal,
        };

    const string BuildingRefusal =
        "the node is no site for a building of the type's size with its flag south-east of it, and the castle must stand";

    // The game's setup decides the path, not the file's order: a player with a castle entry has an economy, one without is a second party.
    // A second party is not in the game (0x42055e), and the mission start places its buildings (0x41eeeb), so it is tested first.
    public static string? PlaceBuilding(
        Game game,
        BuildingType type,
        string given,
        int x,
        int y,
        int player,
        Job[]? knights
    ) =>
        game.Players.IsSecondParty(player) ? PlaceSecondParty(game, type, given, x, y, player, knights)
        : !game.Players.IsInGame(player)
            ? $"player {player} is no second party of this game and has no economy: its setup names none (build the game from the layout's setup)"
        : PlaceFinished(game, type, given, x, y, player, knights);

    // The building types a finished-building entry may name (docs/rules/layouts.md): the types the placement builds for the
    // catalog, by stable name in ordinal order.
    static IEnumerable<string> PlaceableNames(ContentCatalog catalog) =>
        BuildingPlacement.PlaceableOf(catalog).Select(type => type.Name).Order(StringComparer.Ordinal);

    // The mission start creates a building's settlers inside it: the huts of the jobs whose rules let their settler stand in the
    // hut (the woodcutter's, the stonecutter's, and the forester's) stand with their workers, taken from the player's own castle.
    static string? PlaceFinished(
        Game game,
        BuildingType type,
        string given,
        int x,
        int y,
        int player,
        Job[]? knights
    ) =>
        PlaceableNames(game.Tables.Catalog).ToList() is var placeable && !placeable.Contains(type.Name)
            ? $"the building type {given} is no stable name of a building type of this content set, use {string.Join(", ", placeable)}"
        : !game.PlaceFinishedBuilding(type, x, y, player) ? BuildingRefusal
        : knights is not null ? game.StandKnightsInBuilding(x, y, knights)
        : game.StandWorkerInFinishedHut(type, x, y);

    // A second party's building entry (docs/rules/military-buildings.md, "A second party's buildings"): a military building of the content
    // set, with the knights the entry names or, with none named, the full room of level-0 knights as 0x41f2d2 fills it. Everything that can
    // refuse it is judged before the game changes: the type, the room, then the placement, which gives back what it seeded where it refuses.
    static string? PlaceSecondParty(
        Game game,
        BuildingType type,
        string given,
        int x,
        int y,
        int player,
        Job[]? knights
    )
    {
        var catalog = game.Tables.Catalog;
        var military = catalog
            .Buildings.Where(entry => entry.KnightRoom > 0)
            .Select(entry => entry.Name)
            .Order(StringComparer.Ordinal)
            .ToList();
        var room = catalog.EntryOf(type)?.KnightRoom ?? 0;
        if (room == 0)
        {
            return $"the building type {given} is no military building of this content set: the second party has no castle and no "
                + $"storage, its buildings are {string.Join(", ", military)}";
        }

        if (knights is not null && knights.Length > room)
        {
            return $"{knights.Length} knights are more than the {room} that the {type.Name} has room for";
        }

        var created = knights?.Length ?? room;
        if (created > game.SettlerRoom)
        {
            return $"{created} knights are more than the settler table has room for";
        }

        return !game.PlaceFinishedBuilding(type, x, y, player)
            ? SecondPartyRefusal
            : game.StandKnightsInBuilding(x, y, knights);
    }

    const string SecondPartyRefusal =
        "the node is no site for a building of the type's size with its flag south-east of it, or the other party owns it";

    public static string? PlaceGood(Game game, Good good, string given, int x, int y, int place) =>
        good.IsNone || game.Tables.Catalog.EntryOf(good) is null
            ? $"the good {given} is no stable name of a good of this content set, use {string.Join(", ", game.Tables.Catalog.Goods.Select(entry => entry.Name))}"
            : game.PlaceGood(x, y, place, good);

    // The game's catalog is not known while the file is read: a good of the castle's stock that the catalog lacks is refused when
    // the layout is built, with the names the game's content set knows.
    public static string? StockRefusal(Game game, IReadOnlyDictionary<Good, int> stock) =>
        stock.Keys.Where(good => game.Tables.Catalog.EntryOf(good) is null).Select(good => good.Name).FirstOrDefault()
            is { } unknown
            ? $"stock: the good {unknown} is no stable name of a good of this content set, use {string.Join(", ", game.Tables.Catalog.Goods.Select(entry => entry.Name))}"
            : null;
}
