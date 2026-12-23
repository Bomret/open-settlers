using System;
using System.Collections.Generic;

namespace OpenSettlers.Domain.Jobs;

/// <summary>The geologist, who searches the mountains for deposits (`docs/rules/mining-buildings.md`).</summary>
[JobName(
    "geologist",
    "Geologist; the start routine 0x43cc3f of job 20 enters state 0x2a, the castle starts with two settlers of the job, and the manual's geologist needs a hammer (PDF page 58); inferred name, docs/rules/mining-buildings.md"
)]
public sealed record Geologist : Job
{
    /// <summary>The job's number.</summary>
    public const int Number = 20;

    /// <inheritdoc />
    public override int? OriginalCode => Number;

    /// <inheritdoc />
    public override bool ArrivesHomeGenerically => false;

    /// <inheritdoc />
    public override IReadOnlyList<Type> Data => [typeof(WorkerFigureAdds)];
}
