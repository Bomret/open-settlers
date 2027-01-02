using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;

namespace OpenSettlers.Saves;

/// <summary>
/// The ten places a person saves a game to, each a file of its own in one folder: <c>slot-01.save</c> to <c>slot-10.save</c>. The folder is created with
/// the first save.
/// </summary>
/// <param name="folder">The folder of the files.</param>
public sealed class SaveSlots(string folder)
{
    /// <summary>The number of slots; the first one is the slot 1.</summary>
    public const int Count = 10;

    /// <summary>The ten slots in order, each with the name of its save, as empty, or with what is wrong with its file.</summary>
    public IReadOnlyList<SaveSlot> List() =>
        [
            .. Enumerable
                .Range(1, Count)
                .Select(number => new SaveSlot
                {
                    Number = number,
                    Name = Opened(number, out var problem)?.Name,
                    Problem = problem,
                }),
        ];

    /// <summary>
    /// Reads the save in a slot. It gives no save and says why where the slot is empty, or its file is damaged, cut short, of another format version, made
    /// with other rules, or unreadable.
    /// </summary>
    /// <param name="number">The slot, 1 to 10.</param>
    /// <param name="tables">The rules of the content set the game is to go on with.</param>
    /// <param name="save">The save, where there is one.</param>
    /// <param name="problem">Why there is none.</param>
    public bool TryRead(
        int number,
        RuleTables tables,
        [NotNullWhen(true)] out Save? save,
        [NotNullWhen(false)] out string? problem
    )
    {
        save = null;
        if (Opened(number, out problem) is not { } file)
        {
            problem ??= $"The save slot {number} is empty.";

            return false;
        }

        problem = file.TryRead(tables, out save, out var reason) ? null : Refusal(number, reason);

        return save is not null;
    }

    /// <summary>
    /// Saves to a slot and replaces the save in it. Where that fails, or where the save is one that <see cref="TryRead"/> refuses, the slot keeps what it
    /// held.
    /// </summary>
    /// <param name="number">The slot, 1 to 10.</param>
    /// <param name="save">The save.</param>
    /// <param name="tables">The rules the game runs on.</param>
    /// <returns>Null, or why the save failed.</returns>
    public string? Write(int number, Save save, RuleTables tables) => Write(number, save, tables, replaces: true);

    string? Write(int number, Save save, RuleTables tables, bool replaces)
    {
        var path = PathOf(number);
        var written = SaveFile.Written(save, tables);
        // A save that no load takes would cost the person the game, so it is read back while the game still runs.
        if (
            !SaveFile.TryOpen(written, out var readBack, out var reason) || !readBack.TryRead(tables, out _, out reason)
        )
        {
            return $"The game was not saved to slot {number}: no load would take it, because it {reason}.";
        }

        // The save is whole on the disk before it takes the slot's place, so a full disk or a power cut costs no earlier save.
        var fresh = path + ".new";
        try
        {
            Directory.CreateDirectory(folder);
            using (var file = new FileStream(fresh, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                file.Write(written);
                file.Flush(flushToDisk: true);
            }

            File.Move(fresh, path, replaces);

            return null;
        }
        catch (Exception failed) when (failed is IOException or UnauthorizedAccessException)
        {
            Discard(fresh);

            return $"The game was not saved to slot {number}: {failed.Message}";
        }
    }

    /// <summary>Saves to the first empty slot. Where none is empty it saves nothing.</summary>
    /// <param name="save">The save.</param>
    /// <param name="tables">The rules the game runs on.</param>
    /// <returns>The message for the person: the slot and the name of the save, or why there is none.</returns>
    public string WriteToEmpty(Save save, RuleTables tables) =>
        List().FirstOrDefault(slot => slot.IsEmpty) is { Number: var number }
            ? Write(number, save, tables, replaces: false) ?? $"Saved to slot {number}: {save.Name}."
            : $"The game was not saved: none of the {Count} save slots is empty.";

    // The file of a slot, or none: with a problem where it is refused, and without one where the slot is empty.
    SaveFile? Opened(int number, out string? problem)
    {
        var path = PathOf(number);
        problem = null;
        if (!Path.Exists(path))
        {
            return null;
        }

        try
        {
            if (!SaveFile.TryOpen(File.ReadAllBytes(path), out var file, out var reason))
            {
                problem = Refusal(number, reason);
            }

            return file;
        }
        catch (Exception unread) when (unread is IOException or UnauthorizedAccessException)
        {
            problem = Refusal(number, $"cannot be read: {unread.Message}");

            return null;
        }
    }

    static string Refusal(int number, string reason) => $"The save in slot {number} {reason.TrimEnd('.')}.";

    static void Discard(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception kept) when (kept is IOException or UnauthorizedAccessException)
        {
            // The next save to the slot writes over it.
        }
    }

    string PathOf(int number)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, Count);

        return Path.Combine(folder, $"slot-{number:00}.save");
    }
}
