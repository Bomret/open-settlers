using System;
using System.Collections.Generic;

namespace OpenSettlers.Domain.Military;

/// <summary>
/// One military setting of a player (<c>docs/rules/military-settings.md</c>): the choice of the attackers, the ideal occupation and the
/// minimum kept for one frontier line, or the castle's defenders. The stable name is the setting's whole identity
/// (<c>front-line-occupation</c>). Each has its own range: the attackers a choice of two, an occupation and a kept minimum a step of 0
/// to 4, the castle's defenders a count of 1 to 99.
/// </summary>
public readonly record struct MilitarySetting
{
    /// <summary>The frontier lines: the hinterland, the third line, the second line, and the front line, counted by the enemy distance (0 to 3).</summary>
    public const int Lines = 4;

    /// <summary>The highest step of an occupation or a kept minimum: the panels' words run 0 to this (<c>0x448cea</c>).</summary>
    public const int MaxStep = 4;

    /// <summary>The fewest defenders the castle wants (<c>0x4476a8</c>).</summary>
    public const int MinDefenders = 1;

    /// <summary>The most defenders the castle wants (<c>0x4476db</c>).</summary>
    public const int MaxDefenders = 99;

    readonly string? _name;

    /// <summary>The setting's stable name; empty for no setting.</summary>
    public string Name
    {
        get => _name ?? "";
        init => _name = value;
    }

    static MilitarySetting Make(string name) => new() { Name = name, Line = -1 };

    static MilitarySetting OfLine(string name, int line, bool occupation) =>
        new()
        {
            Name = name,
            Line = line,
            IsOccupation = occupation,
            IsKept = !occupation,
        };

    /// <summary>
    /// Which attackers a fight sends: 0 the weaker knights, 1 the stronger (bit 1 of the player block's byte 2, <c>0x4478e2</c>,
    /// <c>0x44791c</c>, read at <c>0x44b0a5</c>).
    /// </summary>
    public static MilitarySetting Attackers => Make("attackers");

    /// <summary>The castle's wanted defenders (<c>+0x18a</c>, <c>0x4476a8</c> and <c>0x4476db</c>, read at <c>0x42e808</c>).</summary>
    public static MilitarySetting CastleDefenders => Make("castle-defenders");

    static readonly string[] LineNames = ["hinterland", "third-line", "second-line", "front-line"];

    /// <summary>The ideal occupation of a frontier line (0 the hinterland to 3 the front line): the high nibble of the player byte <c>-4 + line</c>.</summary>
    public static MilitarySetting Occupation(int line) => OfLine(LineNames[line] + "-occupation", line, true);

    /// <summary>The minimum a frontier line keeps when it attacks: the low nibble of the player byte <c>-4 + line</c>.</summary>
    public static MilitarySetting Kept(int line) => OfLine(LineNames[line] + "-kept", line, false);

    /// <summary>Every setting in the order of the player block: the attackers, the lines from the hinterland to the front, the castle's defenders.</summary>
    public static IReadOnlyList<MilitarySetting> All { get; } = BuildAll();

    static MilitarySetting[] BuildAll()
    {
        var all = new List<MilitarySetting> { Attackers };
        for (var line = 0; line < Lines; line++)
        {
            all.Add(Occupation(line));
            all.Add(Kept(line));
        }

        all.Add(CastleDefenders);

        return [.. all];
    }

    /// <summary>The setting with this stable name, or null where none has it.</summary>
    public static MilitarySetting? Named(string name)
    {
        foreach (var setting in All)
        {
            if (setting.Name == name)
            {
                return setting;
            }
        }

        return null;
    }

    readonly int _line1;

    /// <summary>The frontier line of an occupation or a kept minimum, 0 to 3; -1 for the attackers and the defenders.</summary>
    public int Line
    {
        get => _line1 - 1;
        private init => _line1 = value + 1;
    }

    /// <summary>Whether the setting is the ideal occupation of a line.</summary>
    public bool IsOccupation { get; private init; }

    /// <summary>Whether the setting is the minimum a line keeps.</summary>
    public bool IsKept { get; private init; }

    /// <summary>The lowest value of the setting's own range.</summary>
    public int Minimum => Name == CastleDefenders.Name ? MinDefenders : 0;

    /// <summary>The highest value of the setting's own range: 1 for the attackers' choice, 4 for a step, 99 for the defenders' count.</summary>
    public int Maximum =>
        Name == Attackers.Name ? 1
        : Name == CastleDefenders.Name ? MaxDefenders
        : MaxStep;

    /// <summary>Whether <paramref name="other"/> has this stable name.</summary>
    public bool Equals(MilitarySetting other) => string.Equals(Name, other.Name, StringComparison.Ordinal);

    /// <summary>A hash of the name.</summary>
    public override int GetHashCode() => (int)Fnv1a.Of(Name);

    /// <inheritdoc/>
    public override string ToString() => Name;
}
