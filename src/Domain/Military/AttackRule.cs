namespace OpenSettlers.Domain.Military;

/// <summary>
/// What a military building is as a target of an attack (<c>docs/rules/military-attack.md</c>, INV-0014): the rings of nodes around it the
/// attack window counts the player's knights in, and the most knights the window offers against it. A source of the original's data reads
/// both from the program; a set of its own states them in its data.
/// </summary>
public sealed record AttackRule
{
    /// <summary>The rings of nodes around the target the window counts knights in, 1 to 32 (the original counts 32).</summary>
    public required int Reach { get; init; }

    /// <summary>The most knights the window offers against the type: the count it opens with is the knights found, capped here.</summary>
    public required int Offer { get; init; }
}
