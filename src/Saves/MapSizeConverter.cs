using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSettlers.Saves;

/// <summary>Writes a map size as its value, 1 to 8.</summary>
sealed class MapSizeConverter : JsonConverter<MapSize>
{
    /// <inheritdoc/>
    public override MapSize Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        MapSize.TryFromValue(reader.GetInt32(), out var size, out var problem)
            ? size
            : throw new JsonException(problem);

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, MapSize value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value.Value);
}
