using System;

namespace OpenSettlers.Launch;

/// <summary>The load of the save slot <c>--load</c> names.</summary>
public static class SaveLoad
{
    /// <summary>The exit code of a launch whose save slot is empty or whose save is refused.</summary>
    public const int RefusedExitCode = 7;

    /// <summary>
    /// Builds the game of the save in the slot <paramref name="slot"/>, a whole new one. Returns 0, the save, and the game. Returns
    /// <see cref="RefusedExitCode"/>, no game, and a message of the form <c>ERROR reason</c> where the slot is empty or its save is refused.
    /// </summary>
    public static int Run(
        SaveSlots slots,
        int slot,
        RuleTables tables,
        out Save? save,
        out Game? game,
        out string? message
    )
    {
        game = null;
        if (!slots.TryRead(slot, tables, out save, out var problem))
        {
            message = $"ERROR {problem}";

            return RefusedExitCode;
        }

        try
        {
            game = GameFactory.Restore(tables, save.State);
            message = null;

            return 0;
        }
        catch (ArgumentException refused)
        {
            save = null;
            message = $"ERROR The save in slot {slot} is damaged: it holds no state of a game ({refused.Message}).";

            return RefusedExitCode;
        }
    }
}
