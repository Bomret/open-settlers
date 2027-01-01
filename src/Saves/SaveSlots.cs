using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;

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
        if (!SaveFile.TryOpen(File.ReadAllBytes(PathOf(number)), out var file, out var reason))
        {
            problem = $"The save in slot {number} {reason}.";

            return false;
        }

        problem = file.TryRead(tables, out save, out reason) ? null : $"The save in slot {number} {reason}.";

        return save is not null;
    }

    /// <summary>
    /// Saves to a slot and replaces the save in it. Where that fails, the slot keeps what it held.
    /// </summary>
    /// <param name="number">The slot, 1 to 10.</param>
    /// <param name="save">The save.</param>
    /// <param name="tables">The rules the game runs on.</param>
    /// <returns>Null, or why the save failed.</returns>
    public string? Write(int number, Save save, RuleTables tables)
    {
        var path = PathOf(number);
        // The save is whole on the disk before it takes the slot's place, so a full disk or a power cut costs no earlier save.
        var fresh = path + ".new";
        try
        {
            Directory.CreateDirectory(folder);
            using (var file = new FileStream(fresh, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                file.Write(SaveFile.Written(save, tables));
                file.Flush(flushToDisk: true);
            }

            File.Move(fresh, path, overwrite: true);

            return null;
        }
        catch (Exception failed) when (failed is IOException or UnauthorizedAccessException)
        {
            Discard(fresh);

            return $"The game was not saved to slot {number}: {failed.Message}";
        }
    }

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
