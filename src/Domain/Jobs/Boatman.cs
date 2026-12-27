using System;
using System.Collections.Generic;

namespace OpenSettlers.Domain.Jobs;

/// <summary>The boatman, who takes a water road and carries goods along it (<c>docs/rules/carriers.md</c>, "The boatman").</summary>
[JobName("boatman", "Boatman; docs/rules/carriers.md")]
public sealed record Boatman : Job
{
    /// <summary>The job's number.</summary>
    public const int Number = 1;

    /// <inheritdoc />
    public override int? OriginalCode => Number;

    /// <inheritdoc />
    public override IReadOnlyList<Type> Data => [typeof(BoatmanFigureAdds)];
}
