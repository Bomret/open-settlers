using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.MapView;

/// <summary>
/// The presses of the stand-in controls (<see cref="SettingControls"/>), counted in press order. A press moves from the step the last
/// press queued while that command still waits, so two raises of one tick raise twice. The queue orders the commands of one tick by value, not
/// by arrival, so a press whose setting has a command waiting is queued for the tick after it, and the presses apply in the order made. A military
/// press that the other nibble of its line holds back is queued for the tick after that nibble's waiting command.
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
    /// minimum at the occupation) as that nibble stands after the commands queued for it, as the original's click stops there. The press so queues a value the setting accepts.
    /// </summary>
    public Command Press(Game game, MilitarySetting setting, int delta)
    {
        Serve(game);
        var from =
            _lastMilitary.TryGetValue(setting, out var last) && last.Tick >= game.TickCount
                ? last.Step
                : game.Players.Military[0].Value(setting);

        var settings = game.Players.Military[0];
        var after = -1L;
        var low = setting.Minimum;
        var high = setting.Maximum;
        if (setting.IsOccupation)
        {
            low = System.Math.Max(
                low,
                Other(game, MilitarySetting.Kept(setting.Line), settings.KeptOf(setting.Line), ref after)
            );
        }
        else if (setting.IsKept)
        {
            high = System.Math.Min(
                high,
                Other(game, MilitarySetting.Occupation(setting.Line), settings.OccupationOf(setting.Line), ref after)
            );
        }

        return Queue(game, setting, System.Math.Clamp(from + delta, low, high), after + 1);
    }

    /// <summary>The command that sets the military setting to the value, queued after any command of the setting still waiting.</summary>
    public Command Set(Game game, MilitarySetting setting, int value)
    {
        Serve(game);

        return Queue(game, setting, value, 0);
    }

    Command Queue(Game game, MilitarySetting setting, int value, long notBefore)
    {
        var tick =
            _lastMilitary.TryGetValue(setting, out var last) && last.Tick >= game.TickCount
                ? last.Tick + 1
                : game.TickCount;
        tick = System.Math.Max(tick, notBefore);
        _lastMilitary[setting] = (tick, value);

        return SettingControls.To(game, setting, value, tick);
    }

    /// <summary>
    /// The value of the other nibble of a line: the last one queued for this tick or later, else the <paramref name="present"/> one. A
    /// queued one raises <paramref name="after"/> to its tick, so that the press it clamps applies after it.
    /// </summary>
    int Other(Game game, MilitarySetting other, int present, ref long after)
    {
        if (!_lastMilitary.TryGetValue(other, out var last) || last.Tick < game.TickCount)
        {
            return present;
        }

        after = System.Math.Max(after, last.Tick);

        return last.Step;
    }

    int From(Game game, DistributionSetting setting) =>
        _last.TryGetValue(setting, out var last) && last.Tick >= game.TickCount
            ? last.Step
            : game.Settings.Step(setting);
}
