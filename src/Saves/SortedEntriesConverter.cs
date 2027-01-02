using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSettlers.Saves;

/// <summary>
/// Writes a dictionary with its keys as names (<see cref="NameConverter{T}"/>) in their order, so that the same state gives the same bytes: the order of a
/// dictionary's entries can follow hash codes that change from run to run.
/// </summary>
sealed class SortedEntriesConverter : JsonConverterFactory
{
    /// <inheritdoc/>
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsGenericType
        && typeToConvert.GetGenericTypeDefinition() is var generic
        && (generic == typeof(ImmutableDictionary<,>) || generic == typeof(IReadOnlyDictionary<,>));

    /// <inheritdoc/>
    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)
            Activator.CreateInstance(
                typeof(Entries<,,>).MakeGenericType([typeToConvert, .. typeToConvert.GetGenericArguments()])
            )!;

    sealed class Entries<TEntries, TKey, TValue> : JsonConverter<TEntries>
        where TEntries : IReadOnlyDictionary<TKey, TValue>
        where TKey : notnull
    {
        public override TEntries Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var names = (NameConverter<TKey>)options.GetConverter(typeof(TKey));
            var entries =
                JsonSerializer.Deserialize<Dictionary<string, TValue>>(ref reader, options)
                ?? throw new JsonException("A table is missing.");

            return (TEntries)
                (object)entries.ToImmutableDictionary(entry => names.Named(entry.Key), entry => entry.Value);
        }

        public override void Write(Utf8JsonWriter writer, TEntries value, JsonSerializerOptions options)
        {
            var names = (NameConverter<TKey>)options.GetConverter(typeof(TKey));
            JsonSerializer.Serialize(
                writer,
                new SortedDictionary<string, TValue>(
                    value.ToDictionary(entry => names.NameOf(entry.Key), entry => entry.Value),
                    StringComparer.Ordinal
                ),
                options
            );
        }
    }
}
