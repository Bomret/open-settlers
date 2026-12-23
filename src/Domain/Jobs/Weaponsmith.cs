using System;
using System.Collections.Generic;

namespace OpenSettlers.Domain.Jobs;

/// <summary>The weaponsmith, the worker of the weaponsmith's building; he needs a hammer and pliers (`docs/rules/mining-buildings.md`).</summary>
[JobName(
    "weaponsmith",
    "Weaponsmith; the handler 0x42e68c of the building type 0x14 asks for job 0x13 with the hammer and the pliers (stock words 0x22 and 0x30), and the manual's blacksmith needs both (PDF page 58); inferred name, docs/rules/mining-buildings.md"
)]
public sealed record Weaponsmith : Job
{
    /// <summary>The job's number.</summary>
    public const int Number = 19;

    /// <inheritdoc />
    public override int? OriginalCode => Number;

    /// <inheritdoc />
    public override IReadOnlyList<Type> Data => [typeof(WorkerFigureAdds)];
}
