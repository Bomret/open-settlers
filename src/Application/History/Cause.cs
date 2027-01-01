using System;
using System.Collections.Generic;

namespace OpenSettlers.Application.History;

/// <summary>
/// Why a change happened (<c>CONTEXT.md</c>, ADR 0011): the player's command that started the chain of changes
/// (<see cref="PlacedKind"/> or <see cref="RazedKind"/>, with the ID of the thing commanded), the rule area that acted on its
/// own where no command started it (<see cref="Settlers"/>, <see cref="Carriers"/>, ...), or <see cref="Layout"/> for the
/// entries of a layout.
/// </summary>
public sealed record Cause
{
    /// <summary>The name of the cause: <c>placed</c>, <c>razed</c>, a rule area, or <c>layout</c>.</summary>
    public required string Kind { get; init; }

    /// <summary>The thing the command was given for; null for a rule area and for a layout.</summary>
    public ThingId? Thing { get; init; } = null;

    /// <summary>The goal or task of the computer opponent that sent the command (<see cref="CommandSink"/>); null for a person's command and for every other cause. History only.</summary>
    public string? Sender { get; init; }

    /// <summary>The kind of a place command.</summary>
    public const string PlacedKind = "placed";

    /// <summary>The kind of a raze command.</summary>
    public const string RazedKind = "razed";

    /// <summary>The kind of a layout's entry.</summary>
    public const string LayoutKind = "layout";

    /// <summary>The rule area of the castle's settlers, the buildings' requests, and the walk to a door (<c>settlers</c>).</summary>
    public static Cause Settlers { get; } = new() { Kind = "settlers" };

    /// <summary>The rule area of the roads' carriers (<c>carriers</c>).</summary>
    public static Cause Carriers { get; } = new() { Kind = "carriers" };

    /// <summary>The rule area of the woodcutter's work (<c>woodcutting</c>).</summary>
    public static Cause Woodcutting { get; } = new() { Kind = "woodcutting" };

    /// <summary>The rule area of the stonecutter's work (<c>stonecutting</c>).</summary>
    public static Cause Stonecutting { get; } = new() { Kind = "stonecutting" };

    /// <summary>The rule area of the forester's work (<c>forestry</c>).</summary>
    public static Cause Forestry { get; } = new() { Kind = "forestry" };

    /// <summary>The rule area of the farmer's work (<c>farming</c>).</summary>
    public static Cause Farming { get; } = new() { Kind = "farming" };

    /// <summary>The rule area of the fisher's work (<c>fishing</c>).</summary>
    public static Cause Fishing { get; } = new() { Kind = "fishing" };

    /// <summary>The geologist's search and tests (<c>docs/rules/geologist.md</c>).</summary>
    public static Cause Geology { get; } = new() { Kind = "geology" };

    /// <summary>The rule area of the walk home to a storage (<c>walk-home</c>).</summary>
    public static Cause WalkHome { get; } = new() { Kind = "walk-home" };

    /// <summary>The rule area of the goods on the flags (<c>goods</c>).</summary>
    public static Cause Goods { get; } = new() { Kind = "goods" };

    /// <summary>The rule area of taking things down (<c>removal</c>).</summary>
    public static Cause Removal { get; } = new() { Kind = "removal" };

    /// <summary>The cause of a layout's entry (<c>layout</c>).</summary>
    public static Cause Layout { get; } = new() { Kind = LayoutKind };

    /// <summary>The cause of the first event of each thing of a restored game (<c>restore</c>).</summary>
    public static Cause Restore { get; } = new() { Kind = "restore" };

    /// <summary>Every kind a cause has, for a check of a name.</summary>
    public static IReadOnlyList<string> Kinds { get; } =
    [
        PlacedKind,
        RazedKind,
        "settlers",
        "carriers",
        "woodcutting",
        "stonecutting",
        "walk-home",
        "goods",
        "removal",
        LayoutKind,
        "forestry",
        "farming",
        "fishing",
        "geology",
        "restore",
    ];

    /// <summary>The cause of a place command for <paramref name="thing"/>.</summary>
    public static Cause Placed(ThingId thing) => new() { Kind = PlacedKind, Thing = thing };

    /// <summary>The cause of a raze command for <paramref name="thing"/>.</summary>
    public static Cause Razed(ThingId thing) => new() { Kind = RazedKind, Thing = thing };

    /// <summary>Whether a player's command is the cause; only such a cause a settler carries on (<see cref="GameHistory.CarryCause"/>).</summary>
    public bool IsCommand => Kind is PlacedKind or RazedKind;

    /// <summary>The kind, then the thing commanded where there is one: <c>placed building#1.1</c>.</summary>
    public override string ToString() =>
        (Thing is { } thing ? $"{Kind} {thing}" : Kind) + (Sender is { } sender ? $" by {sender}" : "");
}
