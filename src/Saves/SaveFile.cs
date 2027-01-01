using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace OpenSettlers.Saves;

/// <summary>
/// The content of a save's file: its name and world number, and the compressed state (<see cref="StateFormat"/>). The name stands in front, so the list
/// of the slots reads no state.
/// </summary>
sealed class SaveFile
{
    /// <summary>The name of the save.</summary>
    public required string Name { get; init; }

    /// <summary>The world number of the game's map.</summary>
    public required string WorldNumber { get; init; }

    /// <summary>The compressed state.</summary>
    public required byte[] State { get; init; }

    /// <summary>The bytes of a save.</summary>
    public static byte[] Written(Save save, RuleTables tables)
    {
        using var content = new MemoryStream();
        using var writer = new BinaryWriter(content, Encoding.UTF8);
        writer.Write(save.Name);
        writer.Write(save.WorldNumber);
        writer.Flush();
        using (var packed = new GZipStream(content, CompressionLevel.Fastest, leaveOpen: true))
        {
            StateFormat.Write(packed, save.State, tables.Catalog);
        }

        return Envelope.Wrapped(content.ToArray());
    }

    /// <summary>The save file of the bytes; false with what is wrong with them, as the end of a sentence about the save.</summary>
    public static bool TryOpen(
        byte[] bytes,
        [NotNullWhen(true)] out SaveFile? file,
        [NotNullWhen(false)] out string? problem
    )
    {
        file = null;
        if (!Envelope.TryUnwrap(bytes, out var content, out problem))
        {
            return false;
        }

        try
        {
            using var reader = new BinaryReader(new MemoryStream(content), Encoding.UTF8);
            file = new SaveFile
            {
                Name = reader.ReadString(),
                WorldNumber = reader.ReadString(),
                State = reader.ReadBytes(content.Length),
            };

            return true;
        }
        catch (Exception unread) when (unread is IOException or FormatException)
        {
            problem = Damaged(unread.Message);

            return false;
        }
    }

    /// <summary>The save with its state; false with what is wrong with the state, as the end of a sentence about the save.</summary>
    public bool TryRead(RuleTables tables, [NotNullWhen(true)] out Save? save, [NotNullWhen(false)] out string? problem)
    {
        save = null;
        problem = null;
        try
        {
            using var packed = new GZipStream(new MemoryStream(State), CompressionMode.Decompress);
            save = new Save
            {
                Name = Name,
                WorldNumber = WorldNumber,
                State = StateFormat.Read(packed, tables.Catalog),
            };

            return true;
        }
        catch (Exception unread) when (unread is JsonException or InvalidDataException or ArgumentException)
        {
            problem = Damaged(unread.Message);

            return false;
        }
    }

    // The checksums are right, so the file was written with these values.
    static string Damaged(string reason) => $"is damaged: it holds no state of a game ({reason})";
}
