using System;
using System.Globalization;
using System.Linq;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.MapView;

/// <summary>
/// The <c>&lt;what&gt;</c> of an <c>expect-at</c> or <c>expect-count</c> step: a kind (<c>object</c>, <c>settler</c>,
/// <c>building</c>, <c>flag</c>, <c>road</c>), a name from the name table or the stable name of a building type, or <c>object:0xNN</c> for one raw map
/// object code. A name several codes share matches a thing of any of them.
/// </summary>
public sealed record ThingSelector
{
    /// <summary>The selector as written.</summary>
    public required string Text { get; init; }

    /// <summary>The raw object code of <c>object:0xNN</c>; null for a kind or a name.</summary>
    public required int? RawCode { get; init; }

    /// <summary>The kinds a game view lists; the map view lists <see cref="Thing.ObjectKind"/> only.</summary>
    static readonly string[] Kinds = [Thing.ObjectKind, "settler", "building", "flag", "road"];

    const string RawPrefix = "object:0x";

    /// <summary>
    /// Reads <paramref name="text"/>; the selector, or the problem when it is a malformed raw code. A script is read before a game and its
    /// catalog exist, so a text that is no kind, no name of the name table, and no job is taken as the stable name of a building type,
    /// which <see cref="Unknown"/> checks against the game's catalog when the step runs.
    /// </summary>
    public static (ThingSelector? Selector, string? Problem) Parse(string text)
    {
        if (text.StartsWith("object:", StringComparison.Ordinal))
        {
            var digits = text.StartsWith(RawPrefix, StringComparison.Ordinal) ? text[RawPrefix.Length..] : "";
            if (digits.Length == 0 || !digits.All(Uri.IsHexDigit))
            {
                return (
                    null,
                    $"'{text}' is a malformed raw code, use object:0x followed by hex digits, such as object:0x0a"
                );
            }

            if (
                !int.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code)
                || code > 0xff
            )
            {
                return (null, $"'{text}' is over 0xff");
            }

            return (new ThingSelector { Text = text, RawCode = code }, null);
        }

        return (
            new ThingSelector
            {
                Text = text,
                RawCode = null,
                UnlistedInMapView = UnlistedKind(text),
                NamesBuildingType =
                    Array.IndexOf(Kinds, text) < 0 && !NameTable.IsName(text) && Job.Named(text) is null,
            },
            null
        );
    }

    /// <summary>
    /// Whether the selector stands for the stable name of a building type, which only the game's catalog can confirm: the map view, which
    /// has none, cannot tell such a name from a misspelled one.
    /// </summary>
    public bool NamesBuildingType { get; private init; }

    /// <summary>
    /// The problem of a selector that names a building type the catalog lacks: no type the placement builds for
    /// <paramref name="catalog"/> (<see cref="BuildingPlacement.PlaceableOf"/>), and neither the castle nor the storehouse. Null for any
    /// other selector, and where no catalog is given (the map view, which lists no building).
    /// </summary>
    public string? Unknown(ContentCatalog? catalog) =>
        NamesBuildingType
        && catalog is not null
        && !BuildingPlacement
            .PlaceableOf(catalog)
            .Append(BuildingType.Castle)
            .Append(BuildingType.Storehouse)
            .Any(type => type.Name == Text)
            ? $"unknown name '{Text}', use a kind ({string.Join(", ", Kinds)}), a name of the name table, the stable name of a building type of the content set, the stable name of a job, or object:0xNN"
            : null;

    /// <summary>
    /// The kind or name the selector names that a map view cannot list: a kind but <c>object</c>, or a name that is no
    /// object name (a job, state, or building type); null for any other selector.
    /// </summary>
    public string? UnlistedInMapView { get; private init; }

    static string? UnlistedKind(string text) =>
        text != Thing.ObjectKind && (Array.IndexOf(Kinds, text) >= 0 || !NameTable.IsObjectName(text)) ? text : null;

    /// <summary>
    /// Whether <paramref name="thing"/> is what the selector names: its kind, or any one of its names (a settler's name
    /// is its job name and its state name, joined by a space).
    /// </summary>
    public bool Matches(Thing thing)
    {
        if (RawCode is { } code)
        {
            return thing.Kind == Thing.ObjectKind
                && thing.Values.Any(v =>
                    v.Field == "code"
                    && v.Value.StartsWith("0x", StringComparison.Ordinal)
                    && int.TryParse(
                        v.Value.AsSpan(2),
                        NumberStyles.HexNumber,
                        CultureInfo.InvariantCulture,
                        out var raw
                    )
                    && raw == code
                );
        }

        return thing.Kind == Text || (thing.Name?.Split(' ').Contains(Text) ?? false);
    }
}
