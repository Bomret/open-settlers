namespace OpenSettlers.Domain.Settlers;

/// <summary>Where a settler walks along the roads to, or from a castle on its way out: a building, a road, or a storage.</summary>
public abstract record Errand
{
    private protected Errand() { }

    /// <summary>The slot of the flag the errand is bound to.</summary>
    public abstract int Flag { get; }
}

/// <summary>The walk of a worker to the building at a flag, which takes it as its worker.</summary>
public sealed record ToBuilding : Errand
{
    /// <summary>The slot of the building's flag.</summary>
    public required int At { get; init; }

    /// <inheritdoc />
    public override int Flag => At;
}

/// <summary>
/// The walk of a geologist to the flag he is sent to (<c>docs/rules/geologist.md</c>): there he takes state 0x2a and searches from the
/// flag. No building takes him: the flag needs none.
/// </summary>
public sealed record ToFlag : Errand
{
    /// <summary>The slot of the flag.</summary>
    public required int At { get; init; }

    /// <inheritdoc />
    public override int Flag => At;
}

/// <summary>The walk of a carrier to a road: the road that leaves a flag in a direction.</summary>
public sealed record ToRoad : Errand
{
    /// <summary>The slot of the flag the road leaves.</summary>
    public required int At { get; init; }

    /// <summary>The direction the road leaves the flag in.</summary>
    public required Direction Direction { get; init; }

    /// <inheritdoc />
    public override int Flag => At;
}

/// <summary>
/// The walk along the roads to a storage. The walk home has no target when it begins: it picks the nearest storage once, at the first flag it
/// reaches (<c>StorageSearch.Pick</c>, <c>0x45d09b</c>), and keeps the pick as the settler's target word to the end (<c>docs/rules/settlers.md</c>); the
/// settler is sent home again where that storage is gone (<c>0x4312ed</c>). A settler a storage's request sends to another storage has the target from
/// the start (<c>0x42be63</c> with the job 21). The errand's flag is the target, 0 before the pick (the encoded byte).
/// </summary>
public sealed record ToStorage : Errand
{
    /// <summary>The slot of the flag of the storage the walk goes to, or null for the walk home before its pick.</summary>
    public int? Target { get; init; }

    /// <inheritdoc />
    public override int Flag => Target ?? 0;
}

/// <summary>
/// The leave of a settler a storage's settlers switch empties out (mode <c>0xfd</c> of the settler, <c>0x438f68</c>): the settler steps out of the
/// storage and wanders off (<see cref="Wanders"/>, state <c>0x49</c>) instead of walking anywhere along the roads.
/// </summary>
public sealed record ToWander : Errand
{
    /// <inheritdoc />
    public override int Flag => 0;
}

/// <summary>A good a carrier carries, and the flag it goes to.</summary>
public readonly record struct Load
{
    /// <summary>The good.</summary>
    public required Good Good { get; init; }

    /// <summary>The slot of the flag the good is to go to, or null where it has none.</summary>
    public required int? Destination { get; init; }
}
