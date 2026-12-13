using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace OpenSettlers.Import.ContentSet;

/// <summary>
/// The content descriptor of a content set in the content format (ADR 0025, INV-0022): the file <see cref="File"/> that
/// marks the set's folder and names the content format, the format version, and the set's name.
/// </summary>
public sealed record ContentDescriptor
{
    /// <summary>The descriptor file, by its name in the content set's folder.</summary>
    public const string File = "content.json";

    /// <summary>The content format a descriptor names.</summary>
    public const string FormatName = "open-settlers";

    /// <summary>The format version the engine reads. A descriptor of another version is refused.</summary>
    public const int ReadVersion = 1;

    /// <summary>The set's name.</summary>
    public required string Name { get; init; }

    /// <summary>The content format version the set meets.</summary>
    public required int Version { get; init; }

    /// <summary>
    /// Opens the descriptor of the content set in <paramref name="folder"/>. Returns false with a <c>problem</c> that names
    /// the folder or the file and the fault.
    /// </summary>
    public static bool TryOpen(
        string folder,
        [NotNullWhen(true)] out ContentDescriptor? descriptor,
        [NotNullWhen(false)] out string? problem
    )
    {
        descriptor = null;
        if (System.IO.File.Exists(folder))
        {
            problem = $"not a folder: {folder}";

            return false;
        }

        if (!Directory.Exists(folder))
        {
            problem = $"content folder not found: {folder}";

            return false;
        }

        var file = Find(folder);
        if (file == null)
        {
            problem = $"no {File} in {folder}, so it is not a set in the content format";

            return false;
        }

        problem = Read(file, out descriptor);
        problem = problem == null ? null : $"{file}: {problem}";

        return descriptor != null;
    }

    /// <summary>
    /// Whether <paramref name="folder"/> holds a descriptor file in any letter case, whether or not it parses. False for a
    /// missing folder and for a path that names a file.
    /// </summary>
    public static bool IsPresent(string folder) => Find(folder) != null;

    // The descriptor file in the folder, its name matched without regard to letter case: where names differ only in case,
    // the exact spelling wins, otherwise the first in ordinal order. Null when no spelling exists or the folder cannot be
    // listed. The rule is the one by which an install finds its program.
    static string? Find(string folder)
    {
        string[] names;
        try
        {
            names = Directory.GetFiles(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var matches = names
            .Where(candidate => string.Equals(Path.GetFileName(candidate), File, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return matches.FirstOrDefault(candidate => Path.GetFileName(candidate) == File)
            ?? matches.OrderBy(Path.GetFileName, StringComparer.Ordinal).FirstOrDefault();
    }

    // The fault of the descriptor file, or null with the descriptor read.
    static string? Read(string file, out ContentDescriptor? descriptor)
    {
        descriptor = null;
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(System.IO.File.ReadAllText(file));
        }
        catch (JsonException e)
        {
            return $"not valid JSON: {e.Message}";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"cannot be read: {e.Message}";
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return "the root is not an object";
            }

            var fields = new Dictionary<string, JsonElement>();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (!fields.TryAdd(property.Name, property.Value))
                {
                    return $"{property.Name}: duplicate key";
                }
            }

            if (Text(fields, "format", out var format) is { } formatFault)
            {
                return formatFault;
            }

            if (format != FormatName)
            {
                return $"format: \"{format}\" is not the content format {FormatName}";
            }

            if (Integer(fields, "version", out var version) is { } versionFault)
            {
                return versionFault;
            }

            if (version != ReadVersion)
            {
                return $"version: the content set has format version {version}, and the engine reads version {ReadVersion}";
            }

            if (Text(fields, "name", out var name) is { } nameFault)
            {
                return nameFault;
            }

            descriptor = new ContentDescriptor { Name = name, Version = version };

            return null;
        }
    }

    static string? Text(Dictionary<string, JsonElement> fields, string key, out string value)
    {
        value = "";
        if (!fields.TryGetValue(key, out var element))
        {
            return $"{key}: missing";
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            return $"{key}: not a string";
        }

        value = element.GetString()!;

        return value.Length == 0 ? $"{key}: empty" : null;
    }

    static string? Integer(Dictionary<string, JsonElement> fields, string key, out int value)
    {
        value = 0;
        if (!fields.TryGetValue(key, out var element))
        {
            return $"{key}: missing";
        }

        return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value)
            ? null
            : $"{key}: not an integer";
    }
}
