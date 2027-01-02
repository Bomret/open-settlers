namespace OpenSettlers.Saves;

/// <summary>One of the ten named places a person saves a game to, as the list of the slots shows it.</summary>
public sealed record SaveSlot
{
    /// <summary>The slot's number, 1 to 10.</summary>
    public required int Number { get; init; }

    /// <summary>The name of the save in the slot; null for an empty slot and for a file that <see cref="Problem"/> describes.</summary>
    public string? Name { get; init; }

    /// <summary>Why the slot's file gives no save: it is damaged, cut short, of another format version, or unreadable. Null where it gives one.</summary>
    public string? Problem { get; init; }

    /// <summary>Whether the slot holds no file. A slot with a <see cref="Problem"/> is not empty, so no save replaces its file unasked.</summary>
    public bool IsEmpty => Name is null && Problem is null;
}
