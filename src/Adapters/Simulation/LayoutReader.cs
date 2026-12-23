using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace OpenSettlers.Adapters.Simulation;

// Reads one file's text and grids and collects every problem it can find; entries that depend on a bad entry are skipped.
// LayoutEntryReader reads the placed entries into the same problem list.
sealed class LayoutReader(string file)
{
    static readonly JsonDocumentOptions Options = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    readonly LayoutProblems _problems = new(file);

    public IReadOnlyList<string> Problems => _problems.Lines;

    public Layout? Read(string jsonc)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(jsonc, Options);
        }
        catch (JsonException e)
        {
            Fail("syntax", e.Message);

            return null;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                Fail("layout", "the file must hold one object");

                return null;
            }

            var entries = new Dictionary<string, JsonElement>();
            foreach (var property in root.EnumerateObject())
            {
                if (!entries.TryAdd(property.Name, property.Value))
                {
                    Fail(property.Name, "given twice");
                }
                else if (
                    property.Name
                    is not (
                        "size"
                        or "seed"
                        or "height"
                        or "terrain"
                        or "terrainLower"
                        or "lakes"
                        or "objects"
                        or "castle"
                        or "flags"
                        or "roads"
                        or "buildings"
                        or "settlers"
                        or "goods"
                    )
                )
                {
                    Fail(property.Name, "unknown entry");
                }
            }

            foreach (
                var name in new[] { "size", "seed", "height", "terrain" }.Where(name => !entries.ContainsKey(name))
            )
            {
                Fail(name, "missing");
            }

            var size = entries.TryGetValue("size", out var sizeEntry) ? ReadSize(sizeEntry) : null;
            var seed = entries.TryGetValue("seed", out var seedEntry) ? ReadSeed(seedEntry) : null;
            var height = entries.TryGetValue("height", out var heightEntry)
                ? ReadGrid("height", heightEntry, size, Layout.HeightCharacters, "a height character, 0-9 or a-v")
                : null;
            var terrain = ReadTerrain("terrain");
            var lower = entries.ContainsKey("terrainLower") ? ReadTerrain("terrainLower") : terrain;
            var lakes = entries.TryGetValue("lakes", out var lakesEntry)
                ? ReadGrid("lakes", lakesEntry, size, Layout.LakeCharacters, "a lake character, . or L")
                : null;
            var objects = entries.TryGetValue("objects", out var objectsEntry) ? ReadObjects(objectsEntry, size) : [];
            var steps = new LayoutEntryReader(_problems).ReadSteps(root, size);

            return
                size is null
                || seed is null
                || height is null
                || terrain is null
                || lower is null
                || (lakes is null && entries.ContainsKey("lakes"))
                || objects is null
                || steps is null
                ? null
                : new Layout(file, size, seed.Value, height, terrain, lower, lakes, objects, steps);

            string[]? ReadTerrain(string name) =>
                entries.TryGetValue(name, out var entry)
                    ? ReadGrid(
                        name,
                        entry,
                        size,
                        Layout.TerrainLetters,
                        $"a terrain letter, one of {Layout.TerrainLetters}"
                    )
                    : null;
        }
    }

    void Fail(string entry, string reason) => _problems.Fail(entry, reason);

    MapSize? ReadSize(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Number || !entry.TryGetInt32(out var value))
        {
            Fail("size", "must be a whole number, 1, 2, or 3");

            return null;
        }

        if (!MapSize.TryFromValue(value, out var size, out var problem))
        {
            Fail("size", problem);
        }

        return size;
    }

    Seed? ReadSeed(JsonElement entry)
    {
        var text = entry.ValueKind == JsonValueKind.String ? entry.GetString() : null;
        if (text is null)
        {
            Fail("seed", "must be a string of 16 digits from 1 to 8");

            return null;
        }

        if (!Simulation.Seed.TryParse(text, out var seed, out var problem))
        {
            Fail("seed", problem);

            return null;
        }

        return seed;
    }

    // A grid of one string for each row; the shape is checked against the size where the size is good.
    string[]? ReadGrid(string name, JsonElement entry, MapSize? size, string alphabet, string expected)
    {
        if (
            entry.ValueKind != JsonValueKind.Array
            || entry.EnumerateArray().Any(r => r.ValueKind != JsonValueKind.String)
        )
        {
            Fail(name, "must be a list of strings, one for each row");

            return null;
        }

        var rows = entry.EnumerateArray().Select(row => row.GetString()!).ToArray();
        var good = true;
        if (size is not null && rows.Length != size.Height)
        {
            Fail(name, $"has {rows.Length} rows, the map has {size.Height}");
            good = false;
        }

        for (var y = 0; y < rows.Length; y++)
        {
            if (size is not null && rows[y].Length != size.Width)
            {
                Fail($"{name}[{y}]", $"has {rows[y].Length} characters, the map is {size.Width} wide");
                good = false;
            }
            else if (rows[y].AsSpan().IndexOfAnyExcept(alphabet.AsSpan()) is var column and >= 0)
            {
                Fail($"{name}[{y}]", $"column {column}: '{rows[y][column]}' is not {expected}");
                good = false;
            }
        }

        return good ? rows : null;
    }

    List<PlacedObject>? ReadObjects(JsonElement entry, MapSize? size)
    {
        if (entry.ValueKind != JsonValueKind.Array)
        {
            Fail("objects", "must be a list of {\"x\", \"y\", \"code\"}");

            return null;
        }

        var objects = new List<PlacedObject>();
        var good = true;
        var index = -1;
        foreach (var drawn in entry.EnumerateArray())
        {
            index++;
            var name = $"objects[{index}]";
            if (drawn.ValueKind != JsonValueKind.Object)
            {
                Fail(name, "must be {\"x\", \"y\", \"code\"}");
                good = false;

                continue;
            }

            var unknown = drawn
                .EnumerateObject()
                .Select(p => p.Name)
                .FirstOrDefault(n => n is not ("x" or "y" or "code"));
            if (unknown is not null)
            {
                Fail(name, $"unknown key {unknown}, an object has x, y, and code");
                good = false;

                continue;
            }

            if (
                !LayoutEntryReader.Whole(drawn, "x", out var x)
                || !LayoutEntryReader.Whole(drawn, "y", out var y)
                || !LayoutEntryReader.Whole(drawn, "code", out var code)
            )
            {
                Fail(name, "x, y, and code must each be a whole number");
                good = false;

                continue;
            }

            if (code is < 1 or > 127)
            {
                Fail(name, $"the object code {code} is not from 1 to 127");
                good = false;
            }
            else if (size is not null && (x < 0 || x >= size.Width || y < 0 || y >= size.Height))
            {
                Fail(name, $"the tile {x},{y} lies outside the {size.Width} by {size.Height} map");
                good = false;
            }
            else if (objects.Any(o => o.X == x && o.Y == y))
            {
                Fail(name, $"the tile {x},{y} already holds an object");
                good = false;
            }
            else
            {
                objects.Add(
                    new PlacedObject
                    {
                        X = x,
                        Y = y,
                        Object = new MapObject { Code = (byte)code },
                    }
                );
            }
        }

        return good ? objects : null;
    }
}
