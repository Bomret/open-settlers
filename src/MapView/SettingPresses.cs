using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.MapView;

/// <summary>
/// The presses of the stand-in controls (<see cref="SettingControls"/>), counted in press order. A press moves from the step the last
/// press queued while that command still waits, so two raises of one tick raise twice. The queue orders the commands of one tick by value, not
/// by arrival, so a press whose setting has a command waiting is queued for the tick after it, and the presses apply in the order made.
/// The presses belong to one game: a press for another game forgets them, since a new game counts its ticks from 0.
/// </summary>
public sealed class SettingPresses
{
    readonly System.Collections.Generic.Dictionary<DistributionSetting, (long Tick, int Step)> _last = [];
    readonly System.Collections.Generic.Dictionary<MilitarySetting, (long Tick, int Step)> _lastMilitary = [];
    Game? _game;

    void Serve(Game game)
    {
        if (!ReferenceEquals(_game, game))
        {
            _last.Clear();
            _lastMilitary.Clear();
            _game = game;
        }
    }

    /// <summary>
    /// The command that moves the setting's slider step by <paramref name="delta"/> steps, from the step its last queued command sets or else
    /// its present step, held to 0 to <see cref="DistributionSetting.MaxStep"/>.
    /// </summary>
    public Command Press(Game game, DistributionSetting setting, int delta)
    {
        Serve(game);
        return Set(game, setting, System.Math.Clamp(From(game, setting) + delta, 0, DistributionSetting.MaxStep));
    }

    /// <summary>The command that sets the setting to the slider step, queued after any command of the setting still waiting.</summary>
    public Command Set(Game game, DistributionSetting setting, int step)
    {
        Serve(game);
        var tick =
            _last.TryGetValue(setting, out var last) && last.Tick >= game.TickCount ? last.Tick + 1 : game.TickCount;
        _last[setting] = (tick, step);

        return SettingControls.To(game, setting, step, tick);
    }

    /// <summary>
    /// The command that moves the military setting by <paramref name="delta"/>, from the value its last queued command sets or else its
    /// present value, held to the setting's range and to the other nibble of its line (an occupation stops at the kept minimum, a kept
    /// minimum at the occupation), as the original's click stops there. The press so queues a value the setting accepts.
    /// </summary>
    public Command Press(Game game, MilitarySetting setting, int delta)
    {
        Serve(game);
        var from =
            _lastMilitary.TryGetValue(setting, out var last) && last.Tick >= game.TickCount
                ? last.Step
                : game.Players.Military[0].Value(setting);

        var settings = game.Players.Military[0];
        var low = setting.IsOccupation
            ? System.Math.Max(setting.Minimum, settings.KeptOf(setting.Line))
            : setting.Minimum;
        var high = setting.IsKept
            ? System.Math.Min(setting.Maximum, settings.OccupationOf(setting.Line))
            : setting.Maximum;

        return Set(game, setting, System.Math.Clamp(from + delta, low, high));
    }

    /// <summary>The command that sets the military setting to the value, queued after any command of the setting still waiting.</summary>
    public Command Set(Game game, MilitarySetting setting, int value)
    {
        Serve(game);
        var tick =
            _lastMilitary.TryGetValue(setting, out var last) && last.Tick >= game.TickCount
                ? last.Tick + 1
                : game.TickCount;
        _lastMilitary[setting] = (tick, value);

        return SettingControls.To(game, setting, value, tick);
    }

    int From(Game game, DistributionSetting setting) =>
        _last.TryGetValue(setting, out var last) && last.Tick >= game.TickCount
            ? last.Step
            : game.Settings.Step(setting);
}
