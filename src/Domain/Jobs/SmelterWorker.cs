using System;
using System.Collections.Generic;

namespace OpenSettlers.Domain.Jobs;

/// <summary>The smelter worker, the worker of both smelters (`docs/rules/mining-buildings.md`).</summary>
[JobName(
    "smelter-worker",
    "Smelter worker; the handlers 0x42de2e and 0x42df73 of the building types 0x12 and 0x17 ask for job 10 with no tool, and the manual's caster works the foundries (PDF page 65); inferred name, docs/rules/mining-buildings.md"
)]
public sealed record SmelterWorker : Job
{
    /// <summary>The job's number.</summary>
    public const int Number = 10;

    /// <inheritdoc />
    public override int? OriginalCode => Number;

    /// <inheritdoc />
    public override IReadOnlyList<Type> Data => [typeof(WorkerFigureAdds)];
}
