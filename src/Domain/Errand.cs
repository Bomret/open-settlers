namespace OpenSettlers.Domain;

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
/// The walk along the roads to a storage. The walk home picks the nearest storage at each flag it reaches (<c>StorageSearch.Pick</c>) and has no
/// target flag of its own (<c>docs/rules/settlers.md</c>): its flag is the first pick (<see cref="Picked"/>) as the settler's encoded target, 0 before it. A settler a storage's request sends to another storage walks to that storage's flag (<c>0x42be63</c> with the job 21).
/// </summary>
public sealed record ToStorage : Errand
{
    /// <summary>The slot of the flag of the storage the walk goes to, or null for the walk home, which picks the nearest storage.</summary>
    public int? Target { get; init; }

    /// <summary>
    /// The flag of the first storage the walk home picked (0x45d09b), which the original stores in the settler's target word at that pick and keeps
    /// to the end of the walk; null before the pick. The walk itself picks again at each flag, so this is the encoded target only.
    /// </summary>
    public int? Picked { get; init; }

    /// <inheritdoc />
    public override int Flag => Target ?? Picked ?? 0;
}

/// <summary>A good a carrier carries, and the flag it goes to.</summary>
public readonly record struct Load
{
    /// <summary>The good.</summary>
    public required Good Good { get; init; }

    /// <summary>The slot of the flag the good is to go to, or null where it has none.</summary>
    public required int? Destination { get; init; }
}
