namespace OpenSettlers.Domain.Buildings;

/// <summary>
/// What a building asks the castle for when it needs a worker (<c>Building_RequestWorker</c>, <c>0x42be63</c>): the job, and the tools
/// the job needs where no settler of the job waits and a jobless settler takes them (one, two for the toolmaker's and the weaponsmith's). The handlers of the building types and of the
/// building under construction pass both (<c>docs/rules/construction.md</c>). A request is never without a job.
/// </summary>
public sealed record WorkerRequest
{
    /// <summary>The good the jobless settler takes from the stock with the job, or <see cref="Good.None"/> for a job that needs none.</summary>
    public required Good Tool { get; init; }

    /// <summary>
    /// The second good the jobless settler takes from the stock with the job (the word at <c>+0x1c</c> of the handler's registers,
    /// <c>docs/rules/mining-buildings.md</c>), or <see cref="Good.None"/> for a job that needs one tool or none. The request makes the worker
    /// only where the stock holds each tool the request names, and takes each.
    /// </summary>
    public Good SecondTool { get; init; } = Good.None;

    readonly Job _job = null!;

    /// <summary>The job of the worker.</summary>
    /// <exception cref="System.ArgumentNullException">The job is null, at construction or in a copy made with <c>with</c>.</exception>
    public required Job Job
    {
        get => _job;
        init => _job = value ?? throw new System.ArgumentNullException(nameof(Job));
    }
}
