using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSettlers.Saves;

/// <summary>Writes a direction as its number, 0 to 5.</summary>
sealed class DirectionConverter : JsonConverter<Direction>
{
    /// <inheritdoc/>
    public override Direction Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetInt32() is >= 0 and < Direction.Count and var value
            ? value
            : throw new JsonException($"A direction is 0 to {Direction.Count - 1}.");

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, Direction value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value.Value);
}
