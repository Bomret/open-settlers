using System;
using System.Collections.Generic;

namespace OpenSettlers.Domain.Jobs;

/// <summary>The miner, the worker of the four mines (`docs/rules/mining-buildings.md`).</summary>
[JobName(
    "miner",
    "Miner; the handlers 0x42dab6, 0x42db94, 0x42dc72, and 0x42dd50 of the building types 5 to 8 ask for job 9 with the tool of the stock word 0x2e (good 23), and the manual's miner (PDF page 58) needs a pickaxe; inferred name, docs/rules/mining-buildings.md"
)]
public sealed record Miner : Job
{
    /// <summary>The job's number.</summary>
    public const int Number = 9;

    /// <inheritdoc />
    public override int? OriginalCode => Number;

    /// <inheritdoc />
    public override IReadOnlyList<Type> Data => [typeof(MinerFigureAdds)];
}
