namespace OpenSettlers.Domain.Jobs;

/// <summary>
/// The converter worker, who works in every converter a content set adds (ADR 0022): he takes the inputs of the building's recipe from its
/// fill, works the recipe's stretches, and carries the output out to the flag. The job is the engine's own: the original has no job like it,
/// so it has no number.
/// </summary>
[JobName(
    "converter-worker",
    "The engine's own job (ADR 0022); the original has no job of this kind, so it has no number, and a content set's converter names it as its worker"
)]
public sealed record ConverterWorker : Job
{
    /// <inheritdoc />
    public override int? OriginalCode => null;
}
