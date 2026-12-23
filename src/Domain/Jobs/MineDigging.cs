namespace OpenSettlers.Domain.Jobs;

/// <summary>
/// What a mine digs (INV-0014): the type of the deposit its miner takes down and the good each dig brings out. The deposit type is the
/// type of a map node's <see cref="Node.DepositType"/> (1 to 4: gold, iron ore, coal, stone, <c>docs/rules/mining.md</c>). A mine's entry
/// of the content catalog holds it (<see cref="BuildingEntry.Digs"/>); no rule derives it from the mine's code.
/// </summary>
public sealed record MineDigging
{
    /// <summary>The type of the deposit the mine digs, 1 to 4.</summary>
    public required int Deposit { get; init; }

    /// <summary>The good a dig brings out: the miner carries it to the mine's flag.</summary>
    public required Good Yields { get; init; }
}
