using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace OpenSettlers.Saves;

/// <summary>
/// The form a game state has in a save: JSON that follows the records of the state, so a member added to one of them is written and read by itself. A
/// good, a building type, a job, and a setting stand as their stable names, and an activity, an errand, and a purpose as the name of their type. An object
/// on the map keeps the number the domain holds.
/// </summary>
static class StateFormat
{
    // The figure of a dying knight is a job without a stable name.
    const string DyingFigure = "dying";

    // The metadata of the records is found by reflection once for each catalog.
    static readonly ConditionalWeakTable<ContentCatalog, JsonSerializerOptions> ByCatalog = [];

    /// <summary>Writes the state. The same state gives the same bytes.</summary>
    public static void Write(Stream to, GameState state, ContentCatalog catalog) =>
        JsonSerializer.Serialize(to, state, ByCatalog.GetValue(catalog, Options));

    /// <summary>
    /// Reads what <see cref="Write"/> wrote. Throws <see cref="JsonException"/> where the text is none of a state: a member is missing or unknown, or a
    /// name is none of the catalog's or the engine's.
    /// </summary>
    public static GameState Read(Stream from, ContentCatalog catalog)
    {
        // The reader of .NET 11 gets the text in one piece. From a stream it gets it in parts, and it takes a required member for missing where a part ends
        // at one place in the record.
        using var text = new MemoryStream();
        from.CopyTo(text);

        return JsonSerializer.Deserialize<GameState>(
                text.GetBuffer().AsSpan(0, (int)text.Length),
                ByCatalog.GetValue(catalog, Options)
            ) ?? throw new JsonException("The save holds no state.");
    }

    static JsonSerializerOptions Options(ContentCatalog catalog) =>
        new()
        {
            // The entries of a tuple are fields.
            IncludeFields = true,
            // A member without a setter is computed from the others.
            IgnoreReadOnlyProperties = true,
            RespectNullableAnnotations = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            AllowDuplicateProperties = false,
            Converters =
            {
                new JsonStringEnumConverter(allowIntegerValues: false),
                new NameConverter<Good>(
                    good => good.Name,
                    name =>
                        name.Length == 0 || catalog.Goods.Any(good => good.Name == name)
                            ? new Good { Name = name }
                            : throw Unknown(name)
                ),
                new NameConverter<BuildingType>(
                    type => type.Name,
                    name =>
                        name.Length == 0 || catalog.Buildings.Any(building => building.Name == name)
                            ? new BuildingType { Name = name }
                            : throw Unknown(name)
                ),
                new NameConverter<Job>(
                    job => job.Equals(Dying.Figure) ? DyingFigure : job.Name,
                    name => name == DyingFigure ? Dying.Figure : Job.Named(name) ?? throw Unknown(name)
                ),
                new NameConverter<DistributionSetting>(
                    setting => setting.Name,
                    name => DistributionSetting.Named(name) ?? throw Unknown(name)
                ),
                new NameConverter<MilitarySetting>(
                    setting => setting.Name,
                    name => MilitarySetting.Named(name) ?? throw Unknown(name)
                ),
                // The recipe a converter plays is its building type's.
                new NameConverter<Recipe>(
                    recipe => catalog.Buildings.First(building => building.Recipe == recipe).Name,
                    name =>
                        catalog.Buildings.FirstOrDefault(building => building.Name == name)?.Recipe
                        ?? throw Unknown(name)
                ),
                new SortedEntriesConverter(),
                new MapSizeConverter(),
                new DirectionConverter(),
                new VectorConverter(),
                new NodesConverter(),
            },
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { NameKinds } },
        };

    static JsonException Unknown(string name) => new($"The name '{name}' is unknown.");

    // An abstract record of the state (an activity, an errand, a purpose) is written with the name of its kind, whichever kinds the domain has.
    static void NameKinds(JsonTypeInfo info)
    {
        if (info.Kind != JsonTypeInfoKind.Object || !info.Type.IsAbstract)
        {
            return;
        }

        info.PolymorphismOptions = new JsonPolymorphismOptions { TypeDiscriminatorPropertyName = "kind" };
        foreach (
            var kind in info.Type.Assembly.GetTypes().Where(type => !type.IsAbstract && type.IsAssignableTo(info.Type))
        )
        {
            info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(kind, kind.Name));
        }
    }
}
