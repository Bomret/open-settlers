using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Domain.Goods;

/// <summary>
/// A player's distribution settings (<see cref="DistributionSetting"/>): one 16-bit word for each, starting from the content set's
/// defaults (<see cref="RuleTables.DistributionDefaults"/>). The rules read the rank base of a request as the high byte of the word, as the
/// original's handlers do (<c>docs/rules/distribution.md</c>).
/// </summary>
public sealed class DistributionSettings
{
    readonly Dictionary<DistributionSetting, ushort> _words = [];
    readonly IReadOnlyDictionary<DistributionSetting, ushort> _defaults;

    /// <summary>Creates the settings of a new game: each word is the default's, 0 where the defaults name none.</summary>
    public DistributionSettings(IReadOnlyDictionary<DistributionSetting, ushort> defaults)
    {
        _defaults = defaults;
        foreach (var (setting, _) in DistributionSetting.All)
        {
            _words[setting] = defaults.GetValueOrDefault(setting);
        }
    }

    /// <summary>
    /// The settings in the state <paramref name="state"/> holds, as a word of each. Throws <see cref="ArgumentException"/> where the state leaves a
    /// setting out.
    /// </summary>
    public DistributionSettings(
        IReadOnlyDictionary<DistributionSetting, ushort> defaults,
        IReadOnlyDictionary<DistributionSetting, ushort> state
    )
        : this(defaults)
    {
        foreach (var setting in _words.Keys.ToArray())
        {
            _words[setting] = state.TryGetValue(setting, out var word)
                ? word
                : throw new ArgumentException($"The state holds no word of the setting {setting.Name}.", nameof(state));
        }
    }

    /// <summary>The whole state of the settings: a copy of the word of each.</summary>
    public ImmutableDictionary<DistributionSetting, ushort> State() => _words.ToImmutableDictionary();

    /// <summary>The setting's word.</summary>
    public ushort Word(DistributionSetting setting) => _words.GetValueOrDefault(setting);

    /// <summary>The rank a request starts from: the high byte of the setting's word.</summary>
    public byte Rank(DistributionSetting setting) => (byte)(Word(setting) >> 8);

    /// <summary>The slider step of the setting's word (the word divided by <see cref="DistributionSetting.WordsPerStep"/>, rounded down).</summary>
    public int Step(DistributionSetting setting) => Word(setting) / DistributionSetting.WordsPerStep;

    /// <summary>
    /// Sets the setting to the slider <paramref name="step"/>, as the original's panel click does: the word becomes the step times
    /// <see cref="DistributionSetting.WordsPerStep"/>. Refuses, changing nothing, a setting that is none of the settings and a step
    /// outside 0 to <see cref="DistributionSetting.MaxStep"/>.
    /// </summary>
    public bool TrySet(DistributionSetting setting, int step)
    {
        if (!_words.ContainsKey(setting) || step < 0 || step > DistributionSetting.MaxStep)
        {
            return false;
        }

        _words[setting] = DistributionSetting.WordOfStep(step);

        return true;
    }

    /// <summary>
    /// Sets the setting to the exact <paramref name="word"/>, as the computer opponent's settings task writes it (<c>0x473795</c>). Refuses,
    /// changing nothing, a setting that is none of the settings and a word outside 0 to 65535.
    /// </summary>
    public bool TrySetWord(DistributionSetting setting, int word)
    {
        if (!_words.ContainsKey(setting) || word < 0 || word > ushort.MaxValue)
        {
            return false;
        }

        _words[setting] = (ushort)word;

        return true;
    }

    /// <summary>The settings whose word differs from the default, in the order of <see cref="DistributionSetting.All"/>.</summary>
    public IEnumerable<(DistributionSetting Setting, ushort Word)> Changed()
    {
        foreach (var (setting, _) in DistributionSetting.All)
        {
            if (_words[setting] != _defaults.GetValueOrDefault(setting))
            {
                yield return (setting, _words[setting]);
            }
        }
    }
}
