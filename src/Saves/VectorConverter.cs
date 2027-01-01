using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSettlers.Saves;

/// <summary>Writes a vector as its nodes east and south, each a signed byte.</summary>
sealed class VectorConverter : JsonConverter<Vector>
{
    /// <inheritdoc/>
    public override Vector Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize<sbyte[]>(ref reader, options) is [var east, var south]
            ? new Vector(east, south)
            : throw new JsonException("A vector holds two numbers.");

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, Vector value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.East);
        writer.WriteNumberValue(value.South);
        writer.WriteEndArray();
    }
}
