using System.Collections.Immutable;

namespace OpenSettlers.Application.History;

/// <summary>
/// How often each slot of the settler, building, and flag tables was filled, by slot: the last part of a <see cref="ThingId"/>. A slot past the end of a
/// list was never filled.
/// </summary>
public sealed record ThingFills
{
    /// <summary>The fills of the settler slots.</summary>
    public required ImmutableArray<int> Settlers { get; init; }

    /// <summary>The fills of the building slots.</summary>
    public required ImmutableArray<int> Buildings { get; init; }

    /// <summary>The fills of the flag slots.</summary>
    public required ImmutableArray<int> Flags { get; init; }
}
