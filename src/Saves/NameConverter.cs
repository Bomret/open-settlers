using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSettlers.Saves;

/// <summary>Writes a value as its stable name.</summary>
/// <param name="name">The name of a value.</param>
/// <param name="named">The value of a name; it throws <see cref="JsonException"/> for a name of none.</param>
sealed class NameConverter<T>(Func<T, string> name, Func<string, T> named) : JsonConverter<T>
    where T : notnull
{
    /// <summary>The name of the value.</summary>
    public string NameOf(T value) => name(value);

    /// <summary>The value of the name.</summary>
    public T Named(string text) => named(text);

    /// <inheritdoc/>
    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        named(
            reader.TokenType == JsonTokenType.String
                ? reader.GetString()!
                : throw new JsonException("A name is missing.")
        );

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        writer.WriteStringValue(name(value));
}
