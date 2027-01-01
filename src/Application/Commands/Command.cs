using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Application.Commands;

/// <summary>
/// A player's action that the simulation takes at a given tick. <c>Kind</c> names the action; its codes belong to
/// the slices that add actions. <c>X</c> and <c>Y</c> are the tile the action aims at. Two commands are equal when
/// their fields (the <c>Setting</c> and the <c>Value</c> included), their <c>Directions</c> and their <c>Settlers</c>, element by element, and their <c>Stock</c>, good by good, are equal; a
/// good a stock does not name counts 0 there.
/// </summary>
public readonly record struct Command : IEquatable<Command>
{
    /// <summary>The tick whose <see cref="Game.Tick"/> applies the command; counted from 0.</summary>
    public required long Tick { get; init; }

    /// <summary>The player who gives the command.</summary>
    public required int Player { get; init; }

    /// <summary>The action.</summary>
    public required int Kind { get; init; }

    /// <summary>The tile column.</summary>
    public required int X { get; init; }

    /// <summary>The tile row.</summary>
    public required int Y { get; init; }

    /// <summary>The directions of a road, one of 0 to 5 for each step (<see cref="Road.Directions"/>); null for every other action.</summary>
    public IReadOnlyList<int>? Directions { get; init; }

    /// <summary>
    /// The type of the building a <see cref="CommandKind.PlaceBuilding"/> places; null for every other action. A placement with
    /// no type is refused.
    /// </summary>
    public BuildingType? Building { get; init; }

    /// <summary>
    /// The goods the castle a <see cref="CommandKind.PlaceCastle"/> places holds in place of its start stock, each good by stable name
    /// with its count; a good it does not name counts 0. Null for the start stock and for every other action. Only a layout's castle
    /// names it (<c>docs/rules/layouts.md</c>), an engine stand-in.
    /// </summary>
    public IReadOnlyDictionary<Good, int>? Stock { get; init; }

    /// <summary>
    /// The settlers that wait in the castle a <see cref="CommandKind.PlaceCastle"/> places in place of its 20 first settlers, after its
    /// castle settler, in order; null for the 20 first settlers and for every other action. Only a layout's castle names them
    /// (<c>docs/rules/layouts.md</c>), an engine stand-in.
    /// </summary>
    public IReadOnlyList<Job>? Settlers { get; init; }

    /// <summary>
    /// The distribution setting a <see cref="CommandKind.SetSetting"/> changes, by stable name; null for every other action. A command with
    /// no setting, or one that names no setting of the game, changes nothing.
    /// </summary>
    public DistributionSetting? Setting { get; init; }

    /// <summary>
    /// The military setting a <see cref="CommandKind.SetSetting"/> changes, by stable name; null for every other action and for a command
    /// that names a distribution setting. A command that names both kinds of setting, or one that names a setting of no game, changes
    /// nothing.
    /// </summary>
    public MilitarySetting? Military { get; init; }

    /// <summary>
    /// The value a <see cref="CommandKind.SetSetting"/> sets the setting to: for a distribution setting the slider step, 0 to
    /// <see cref="DistributionSetting.MaxStep"/>; for a military setting a value of that setting's own range
    /// (<see cref="MilitarySetting.Minimum"/> to <see cref="MilitarySetting.Maximum"/>); null for every other action.
    /// A command with no value, or one out of that range, changes nothing.
    /// </summary>
    public int? Value { get; init; }

    /// <summary>
    /// The exact word a <see cref="CommandKind.SetSetting"/> gives a distribution setting, 0 to 65535, instead of a slider step (<see cref="Value"/>): the
    /// computer opponent's settings task writes words that no step of the bar makes (<c>docs/rules/computer-settings.md</c>). A command that holds both
    /// a step and a word, a word with a military setting, or a word outside the range changes nothing. Null for every other action.
    /// </summary>
    public int? Word { get; init; }

    /// <summary>The switch a <see cref="CommandKind.SetSwitch"/> sets; null for every other action. A command with no switch changes nothing.</summary>
    public StorageSwitch? Switch { get; init; }

    /// <summary>The setting a <see cref="CommandKind.SetSwitch"/> gives the switch; null for every other action. A command with no setting changes nothing.</summary>
    public SwitchMode? Mode { get; init; }

    /// <summary>The command with its own copy of the directions, the stock, and the settlers.</summary>
    internal Command Copied() =>
        this with
        {
            Directions = Directions?.ToArray(),
            Stock = Stock is null ? null : new Dictionary<Good, int>(Stock),
            Settlers = Settlers?.ToArray(),
        };

    /// <inheritdoc/>
    public bool Equals(Command other) =>
        Tick == other.Tick
        && Player == other.Player
        && Kind == other.Kind
        && X == other.X
        && Y == other.Y
        && Building == other.Building
        && Setting == other.Setting
        && Military == other.Military
        && Value == other.Value
        && Word == other.Word
        && Switch == other.Switch
        && Mode == other.Mode
        && (Directions ?? []).SequenceEqual(other.Directions ?? [])
        && (Stock is null) == (other.Stock is null)
        && Holds(Stock ?? Empty, other.Stock ?? Empty)
        && Holds(other.Stock ?? Empty, Stock ?? Empty)
        && (Settlers is null) == (other.Settlers is null)
        && (Settlers ?? []).SequenceEqual(other.Settlers ?? []);

    static readonly IReadOnlyDictionary<Good, int> Empty = new Dictionary<Good, int>();

    // Whether every count of a holds in b, where a good b does not name counts 0.
    static bool Holds(IReadOnlyDictionary<Good, int> a, IReadOnlyDictionary<Good, int> b) =>
        a.All(pair => b.GetValueOrDefault(pair.Key) == pair.Value);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = HashCode.Combine(
            Tick,
            Player,
            Kind,
            X,
            Y,
            Building,
            HashCode.Combine(Setting, Military, Value, Word, Switch, Mode)
        );
        foreach (var direction in Directions ?? [])
        {
            hash = HashCode.Combine(hash, direction);
        }

        return hash;
    }
}
