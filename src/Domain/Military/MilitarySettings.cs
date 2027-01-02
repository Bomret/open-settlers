using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Domain.Military;

/// <summary>
/// A player's military settings (<see cref="MilitarySetting"/>), starting from the content set's defaults
/// (<see cref="RuleTables.MilitaryDefaults"/>). The original keeps the occupation and the kept minimum of a line as the two nibbles of one
/// player byte (<c>-4 + line</c>); the engine keeps each as a value of its own and holds them as the panels do: a line's kept minimum
/// never exceeds its ideal occupation (<c>docs/rules/military-settings.md</c>).
/// </summary>
public sealed class MilitarySettings
{
    readonly Dictionary<MilitarySetting, int> _values = [];
    readonly IReadOnlyDictionary<MilitarySetting, int> _defaults;

    /// <summary>Creates the settings of a new game: each value is the default's, 0 where the defaults name none.</summary>
    public MilitarySettings(IReadOnlyDictionary<MilitarySetting, int> defaults)
    {
        _defaults = defaults;
        foreach (var setting in MilitarySetting.All)
        {
            _values[setting] = defaults.GetValueOrDefault(setting);
        }
    }

    /// <summary>
    /// The settings in the state <paramref name="state"/> holds, as a value of each. Throws <see cref="ArgumentException"/> where the state leaves a
    /// setting out.
    /// </summary>
    public MilitarySettings(
        IReadOnlyDictionary<MilitarySetting, int> defaults,
        IReadOnlyDictionary<MilitarySetting, int> state
    )
        : this(defaults)
    {
        foreach (var setting in _values.Keys.ToArray())
        {
            _values[setting] = state.TryGetValue(setting, out var value)
                ? value
                : throw new ArgumentException(
                    $"The state holds no value of the setting {setting.Name}.",
                    nameof(state)
                );
        }
    }

    /// <summary>The whole state of the settings: a copy of the value of each.</summary>
    public ImmutableDictionary<MilitarySetting, int> State() => _values.ToImmutableDictionary();

    /// <summary>The setting's value; 0 for a setting that is none.</summary>
    public int Value(MilitarySetting setting) => _values.GetValueOrDefault(setting);

    /// <summary>Whether the attackers are the stronger knights.</summary>
    public bool StrongAttackers => Value(MilitarySetting.Attackers) == 1;

    /// <summary>The ideal occupation of a line, 0 to 4: the index into a military building's room table.</summary>
    public int OccupationOf(int line) => Value(MilitarySetting.Occupation(line));

    /// <summary>The minimum a line keeps when it attacks, 0 to 4.</summary>
    public int KeptOf(int line) => Value(MilitarySetting.Kept(line));

    /// <summary>The defenders the castle wants.</summary>
    public int WantedDefenders => Value(MilitarySetting.CastleDefenders);

    /// <summary>
    /// Sets the setting to the value, as a click of the original's panels does. Refuses, changing nothing, a setting that is none of the
    /// settings, a value outside the setting's own range, an occupation below its line's kept minimum, and a kept minimum above its
    /// line's occupation (the panels' clicks at <c>0x448c72</c> to <c>0x448d55</c> stop at the other nibble).
    /// </summary>
    public bool TrySet(MilitarySetting setting, int value)
    {
        // A setting built by name alone carries no line: the stable name's own setting does.
        if (MilitarySetting.Named(setting.Name) is not { } known)
        {
            return false;
        }

        setting = known;
        if (value < setting.Minimum || value > setting.Maximum)
        {
            return false;
        }

        if (setting.IsOccupation && value < KeptOf(setting.Line))
        {
            return false;
        }

        if (setting.IsKept && value > OccupationOf(setting.Line))
        {
            return false;
        }

        _values[setting] = value;

        return true;
    }

    /// <summary>The settings whose value differs from the default, in the order of <see cref="MilitarySetting.All"/>.</summary>
    public IEnumerable<(MilitarySetting Setting, int Value)> Changed() =>
        MilitarySetting
            .All.Where(setting => _values[setting] != _defaults.GetValueOrDefault(setting))
            .Select(setting => (setting, _values[setting]));
}
