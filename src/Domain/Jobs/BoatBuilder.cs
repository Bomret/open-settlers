using System;
using System.Collections.Generic;

namespace OpenSettlers.Domain.Jobs;

/// <summary>The boat builder, the worker of the boat builder's house; he needs a hammer (<c>docs/rules/boat-builder.md</c>).</summary>
[JobName(
    "boat-builder",
    "Boat builder; the handler 0x42e429 of the building type 3 asks for job 17 with the hammer (stock word 0x22), and the manual's boat builder makes boats (PDF page 56); inferred name, docs/rules/boat-builder.md"
)]
public sealed record BoatBuilder : Job
{
    /// <summary>The job's number.</summary>
    public const int Number = 17;

    /// <inheritdoc />
    public override int? OriginalCode => Number;

    /// <inheritdoc />
    public override IReadOnlyList<Type> Data => [typeof(FoodHutFigureAdds)];
}
