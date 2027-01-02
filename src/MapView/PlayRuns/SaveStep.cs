namespace OpenSettlers.MapView.PlayRuns;

/// <summary><c>save &lt;slot&gt; &lt;name&gt;</c>: saves the running game to a save slot under a name and replaces the save in it. The view saves.</summary>
public sealed record SaveStep : PlayStep
{
    /// <summary>The number of save slots.</summary>
    public const int Slots = 10;

    /// <summary>The slot, 1 to <see cref="Slots"/>.</summary>
    public required int Slot { get; init; }

    /// <summary>The name of the save; the rest of the script's line, one space between its words.</summary>
    public required string Name { get; init; }
}
