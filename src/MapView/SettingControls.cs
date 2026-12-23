using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.MapView;

/// <summary>
/// The stand-in controls of the distribution settings (<c>docs/controls.md</c>): what the game view shows for each setting and the command
/// a press sends. The original's panels are sliders; the stand-in is a pair of buttons for each setting that move its slider step by one
/// (<see cref="SettingPresses"/>; the Godot host draws them, INV-0004).
/// </summary>
public static class SettingControls
{
    /// <summary>The label of a setting's row: its stable name and its word, <c>coal-mine-food: 13100 (step 10)</c>.</summary>
    public static string Readout(DistributionSettings settings, DistributionSetting setting) =>
        $"{setting.Name}: {settings.Word(setting)} (step {settings.Step(setting)})";

    /// <summary>
    /// The label of a military setting's row: its stable name and its value, the attackers as <c>weak</c> or <c>strong</c>, the castle's
    /// defenders with the knights standing in it (the panel at <c>0x45558b</c> shows both counts).
    /// </summary>
    public static string Readout(Game game, MilitarySetting setting)
    {
        var value = game.Players.Military[0].Value(setting);

        return setting.Name == MilitarySetting.Attackers.Name ? $"{setting.Name}: {(value == 1 ? "strong" : "weak")}"
            : setting.Name == MilitarySetting.CastleDefenders.Name
                ? $"{setting.Name}: {value} (standing {game.Players.Defenders[0]})"
            : $"{setting.Name}: {value}";
    }

    /// <summary>The command that sets the military setting to the value, for the tick the game is at or the later <paramref name="tick"/>.</summary>
    public static Command To(Game game, MilitarySetting setting, int value, long? tick = null) =>
        new()
        {
            Tick = tick ?? game.TickCount,
            Player = 0,
            Kind = CommandKind.SetSetting,
            X = 0,
            Y = 0,
            Military = setting,
            Value = value,
        };

    /// <summary>
    /// The command that sets a storage's switch (<see cref="CommandKind.SetSwitch"/>) for the player of the game view, for the tick the game is at
    /// or the later <paramref name="tick"/>: the storage is the one whose building stands on the node.
    /// </summary>
    public static Command To(Game game, int x, int y, StorageSwitch which, SwitchMode mode, long? tick = null) =>
        new()
        {
            Tick = tick ?? game.TickCount,
            Player = 0,
            Kind = CommandKind.SetSwitch,
            X = x,
            Y = y,
            Switch = which,
            Mode = mode,
        };

    /// <summary>The command that sets the setting to the slider step, for the tick the game is at or the later <paramref name="tick"/>.</summary>
    public static Command To(Game game, DistributionSetting setting, int step, long? tick = null) =>
        new()
        {
            Tick = tick ?? game.TickCount,
            Player = 0,
            Kind = CommandKind.SetSetting,
            X = 0,
            Y = 0,
            Setting = setting,
            Value = step,
        };
}
