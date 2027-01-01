using OpenSettlers.Domain;

namespace OpenSettlers.MapView.Panels;

/// <summary>
/// The presses of the stand-in controls (<see cref="SettingControls"/>), counted in press order. A press moves from the step the last
/// press queued while that command still waits, so two raises of one tick raise twice. Every press is queued for the game's next tick, and
/// the queue applies the commands of one tick in the order given.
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
        var from =
            _last.TryGetValue(setting, out var last) && last.Tick == game.TickCount
                ? last.Step
                : game.Settings.Step(setting);

        return Set(game, setting, System.Math.Clamp(from + delta, 0, DistributionSetting.MaxStep));
    }

    /// <summary>The command that sets the setting to the slider step.</summary>
    public Command Set(Game game, DistributionSetting setting, int step)
    {
        Serve(game);
        _last[setting] = (game.TickCount, step);

        return SettingControls.To(game, setting, step);
    }

    /// <summary>
    /// The command that moves the military setting by <paramref name="delta"/>, from the value its last queued command sets or else its
    /// present value, held to the setting's range and to the other nibble of its line (an occupation stops at the kept minimum, a kept
    /// minimum at the occupation) as that nibble stands after the commands queued for it, as the original's click stops there. The press so queues a value the setting accepts.
    /// </summary>
    public Command Press(Game game, MilitarySetting setting, int delta)
    {
        Serve(game);
        var low = setting.Minimum;
        var high = setting.Maximum;
        if (setting.IsOccupation)
        {
            low = System.Math.Max(low, Value(game, MilitarySetting.Kept(setting.Line)));
        }
        else if (setting.IsKept)
        {
            high = System.Math.Min(high, Value(game, MilitarySetting.Occupation(setting.Line)));
        }

        return Set(game, setting, System.Math.Clamp(Value(game, setting) + delta, low, high));
    }

    /// <summary>The command that sets the military setting to the value.</summary>
    public Command Set(Game game, MilitarySetting setting, int value)
    {
        Serve(game);
        _lastMilitary[setting] = (game.TickCount, value);

        return SettingControls.To(game, setting, value);
    }

    // The value the setting's last command still waiting sets, or else its present value.
    int Value(Game game, MilitarySetting setting) =>
        _lastMilitary.TryGetValue(setting, out var last) && last.Tick == game.TickCount
            ? last.Step
            : game.Players.Military[0].Value(setting);
}
