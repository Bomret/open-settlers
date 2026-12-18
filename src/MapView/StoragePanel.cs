using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.MapView;

/// <summary>
/// The model of the stand-in storage panel, kept out of the Godot control so the tests run it. The original's panel (<c>0x447956</c> to
/// <c>0x447bf5</c>, <c>docs/rules/storehouse.md</c>, "The switches") is a window the engine does not draw: the control shows the storage's stock and
/// the six switch buttons, and a button sends the command <see cref="Switch"/> builds. The panel reads the game and never writes it (INV-0016).
/// </summary>
public static class StoragePanel
{
    /// <summary>The goods the storage holds, each with its count, in the catalog's order; a good it holds none of is left out.</summary>
    public static IReadOnlyList<(string Name, int Count)> Stock(StorageItem item) =>
        [
            .. item
                .Catalog.Goods.Select(entry => (entry.Name, Count: item.Count(new Good { Name = entry.Name })))
                .Where(good => good.Count > 0),
        ];

    /// <summary>
    /// The command a click on a switch button sends: it sets the switch <paramref name="which"/> of the storage <paramref name="item"/> to
    /// <paramref name="mode"/>. The storage is named by its building's node, as the command handler reads it.
    /// </summary>
    public static Command Switch(Game game, StorageItem item, StorageSwitch which, SwitchMode mode)
    {
        var building = game.Buildings[item.BuildingSlot];

        return SettingControls.To(game, building.X, building.Y, which, mode);
    }

    /// <summary>
    /// Whether the panel of <paramref name="item"/> stays open: its item is still in the storage table and its building is still player 0's
    /// and does not burn. A storage taken down or burning, captured, or freed closes it.
    /// </summary>
    public static bool IsOpen(Game game, StorageItem item) =>
        game.Storages.IsUsed(item.Slot)
        && ReferenceEquals(game.Storages[item.Slot], item)
        && item.BuildingSlot >= 0
        && item.BuildingSlot < game.Buildings.Count
        && game.Buildings[item.BuildingSlot] is { Player: 0, IsDemolishing: false };

    /// <summary>The name of a switch's mode on its button.</summary>
    public static string Word(SwitchMode mode) =>
        mode switch
        {
            SwitchMode.Accept => "Accept",
            SwitchMode.Refuse => "Refuse",
            _ => "Empty out",
        };
}
