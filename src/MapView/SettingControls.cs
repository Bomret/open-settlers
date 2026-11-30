using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.MapView;

/// <summary>
/// The stand-in controls of the distribution settings (<c>docs/controls.md</c>): what the game view shows for each setting and the command
/// a press sends. The original's panels are sliders; the stand-in is a pair of buttons for each setting that move its slider step by one
/// (the Godot host draws them, INV-0004).
/// </summary>
public static class SettingControls
{
    /// <summary>The label of a setting's row: its stable name and its word, <c>coal-mine-food: 13100 (step 10)</c>.</summary>
    public static string Readout(DistributionSettings settings, DistributionSetting setting) =>
        $"{setting.Name}: {settings.Word(setting)} (step {settings.Step(setting)})";

    /// <summary>
    /// The command that moves the setting's slider step by <paramref name="delta"/> steps from its present step, held to 0 to
    /// <see cref="DistributionSetting.MaxStep"/>, for the tick the game is at.
    /// </summary>
    public static Command Move(Game game, DistributionSetting setting, int delta) =>
        To(game, setting, System.Math.Clamp(game.Settings.Step(setting) + delta, 0, DistributionSetting.MaxStep));

    /// <summary>The command that sets the setting to the slider step, for the tick the game is at.</summary>
    public static Command To(Game game, DistributionSetting setting, int step) =>
        new()
        {
            Tick = game.TickCount,
            Player = 0,
            Kind = CommandKind.SetSetting,
            X = 0,
            Y = 0,
            Setting = setting,
            Value = step,
        };
}
