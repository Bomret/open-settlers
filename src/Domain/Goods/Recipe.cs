using System.Collections.Immutable;

namespace OpenSettlers.Domain.Goods;

/// <summary>
/// What an added converter makes and how (ADR 0022, INV-0014): the goods its worker takes from the building's fill, the good he lays on
/// the flag, and the stretches of the work between. A converter's entry of the content catalog holds it
/// (<see cref="BuildingEntry.Recipe"/>); no rule derives it from the building's code. Its worker is the converter worker, whose
/// rules play every recipe. A test of an original converter states a recipe with the original's constants and an
/// <see cref="Encoding"/>; a content set's own recipe states none.
/// </summary>
public sealed record Recipe
{
    /// <summary>The goods the worker takes in: one to two, each with the rank its request starts from. A worker waits until every input is on site and takes one of each.</summary>
    public required ImmutableArray<RecipeInput> Inputs { get; init; }

    /// <summary>The good the worker lays on the building's flag.</summary>
    public required Good Output { get; init; }

    /// <summary>
    /// The stretches of the work in order, at least one. The first starts where the worker takes the inputs out of the fill and sets the
    /// timer; the work ends after the last.
    /// </summary>
    public required ImmutableArray<RecipeStretch> Stretches { get; init; }

    /// <summary>
    /// The frame of the worker while a stretch holds the node (the figure byte of the work): a byte, and from 0x80 for a recipe with no
    /// <see cref="Encoding"/>, since a look draws only the figures from 0x80 as work.
    /// </summary>
    public required int WorkFrame { get; init; }

    /// <summary>
    /// How the exporters write the work's state and mode: the original's, for a test of an original converter. Null for a recipe of an
    /// added converter, whose work every exporter writes as the one shared state (<c>converts</c>).
    /// </summary>
    public RecipeEncoding? Encoding { get; init; }
}

/// <summary>One input of a <see cref="Recipe"/>: the good and the rank its request starts from.</summary>
public sealed record RecipeInput
{
    /// <summary>The good the worker takes from the building's fill.</summary>
    public required Good Good { get; init; }

    /// <summary>
    /// The rank the flag's request for the good starts from, which the handler shifts right by the goods the building holds
    /// (<c>0xff</c> asks for the most).
    /// </summary>
    public byte RankBase { get; init; } = 0xff;

    /// <summary>
    /// A distribution setting whose rank the request starts from instead of <see cref="RankBase"/>: a test of an original converter
    /// whose handler reads a player's word (the mill's grain). Null for a constant, which a content set's own recipe states.
    /// </summary>
    public DistributionSetting? RankSetting { get; init; }
}

/// <summary>One stretch of a <see cref="Recipe"/>'s work.</summary>
public sealed record RecipeStretch
{
    /// <summary>The clock units the stretch takes: what the timer is set to, or what it adds; within the timer's 16 bits, 0 to 0xffff.</summary>
    public required int Time { get; init; }

    /// <summary>Whether the worker holds the building's node and shows at his work (the work frame) while the stretch runs, or lets the node go.</summary>
    public required bool HoldsNode { get; init; }

    /// <summary>Whether the building is marked as working (<see cref="Building.AtWork"/>) from the start of the stretch, or not.</summary>
    public required bool AtWork { get; init; }

    /// <summary>
    /// Whether the stretch adds <see cref="Time"/> to the timer, which a stretch that follows another leaves running, where a stretch that
    /// adds none sets it. A stretch that adds and does not carry the timer out of its 16 bits ends at once, and the next one follows.
    /// The first stretch always sets the timer.
    /// </summary>
    public bool AddsTime { get; init; }
}

/// <summary>The original's encoding of a recipe's work, for the exporters of a test of an original converter.</summary>
public sealed record RecipeEncoding
{
    /// <summary>The code of the original's settler state the work stands for (byte 10).</summary>
    public required int State { get; init; }

    /// <summary>How byte 11 reads the work.</summary>
    public required RecipeMode Mode { get; init; }

    /// <summary>
    /// The byte 13 the start routine at the door writes into the worker's residue, which tells the types of one job apart (the smelters:
    /// 0 for the iron smelter, 0xff for the gold smelter); null where the start routine writes none.
    /// </summary>
    public byte? TypeMark { get; init; }
}

/// <summary>How the original's byte 11 reads a converter worker's work.</summary>
public enum RecipeMode
{
    /// <summary>The byte counts the stretches from 1, and is 0 while the worker waits for his inputs.</summary>
    Stretch,

    /// <summary>The byte is 0xff while the worker works and 0 while he waits for his inputs.</summary>
    Working,

    /// <summary>
    /// The byte is 0xff while the worker works and 0 while he waits for his inputs, and the low byte of the word at 12 counts the stretches
    /// left, from the recipe's stretch count less one at the first stretch down to 0 at the last, while he works.
    /// </summary>
    Countdown,
}
