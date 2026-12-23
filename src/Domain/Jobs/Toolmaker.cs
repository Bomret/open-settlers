using System;
using System.Collections.Generic;

namespace OpenSettlers.Domain.Jobs;

/// <summary>The toolmaker, the worker of the toolmaker's building; he needs a hammer and a saw (`docs/rules/mining-buildings.md`).</summary>
[JobName(
    "toolmaker",
    "Toolmaker; the handler 0x42e522 of the building type 0x13 asks for job 0x12 with the hammer and the saw (stock words 0x22 and 0x2c), and the manual's iron worker needs both (PDF page 58); inferred name, docs/rules/mining-buildings.md"
)]
public sealed record Toolmaker : Job
{
    /// <summary>The job's number.</summary>
    public const int Number = 18;

    /// <inheritdoc />
    public override int? OriginalCode => Number;

    /// <inheritdoc />
    public override IReadOnlyList<Type> Data => [typeof(WorkerFigureAdds)];
}
