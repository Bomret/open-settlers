using System;
using System.Collections.Generic;

namespace OpenSettlers.Domain.Jobs;

/// <summary>The woodcutter, who cuts trees and carries the logs to his hut's flag (<c>docs/rules/woodcutting.md</c>).</summary>
[JobName("woodcutter", "Woodcutter; docs/rules/woodcutting.md")]
public sealed record Woodcutter : Job
{
    /// <summary>The job's number.</summary>
    public const int Number = 5;

    /// <inheritdoc />
    public override int? OriginalCode => Number;

    /// <inheritdoc />
    public override bool ArrivesHomeGenerically => false;

    /// <inheritdoc />
    public override IReadOnlyList<Type> Data => [typeof(FigureAdds)];
}
