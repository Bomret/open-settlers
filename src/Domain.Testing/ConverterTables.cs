using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Domain.Testing;

// Made-up tables for the tests of the converter worker (ADR 0022): a converter of a set's own, which has no original code, a recipe of one
// input, and the converter worker as its worker. The made-up recipe takes a log, works two stretches, the first with the node held and the
// second with it free, and makes a stone, so the output tells the converter from the sawmill. The goods' request classes are those of
// ConstructionTables. A catalog test adds the building type `test-converter`; a game plays the converter on the entry of the mill.
public static class ConverterTables
{
    /// <summary>The building type the catalog tests add as the made-up converter.</summary>
    public static readonly BuildingType Type = new() { Name = "test-converter" };

    /// <summary>The made-up frame of the worker at his work: a work figure, from 0x80.</summary>
    public const int WorkFrame = 0x90;

    /// <summary>The clock units of the made-up recipe's first stretch, which holds the node.</summary>
    public const int FirstStretch = 0x200;

    /// <summary>The clock units of the made-up recipe's second stretch, which adds them to the timer with the node free.</summary>
    public const int SecondStretch = 0x300;

    /// <summary>The made-up recipe: a log in, two stretches, a stone out.</summary>
    public static Recipe Recipe() =>
        new()
        {
            Inputs = [new RecipeInput { Good = Good.Log }],
            Output = Good.Stone,
            Stretches =
            [
                new RecipeStretch
                {
                    Time = FirstStretch,
                    HoldsNode = true,
                    AtWork = true,
                },
                new RecipeStretch
                {
                    Time = SecondStretch,
                    HoldsNode = false,
                    AtWork = true,
                    AddsTime = true,
                },
            ],
            WorkFrame = WorkFrame,
        };

    /// <summary>
    /// The made-up recipe of two inputs: a grain (the first request word) and a log (the second), one stretch with the node held, a stone
    /// out.
    /// </summary>
    public static Recipe TwoInputRecipe() =>
        new()
        {
            Inputs = [new RecipeInput { Good = Good.Grain }, new RecipeInput { Good = Good.Log }],
            Output = Good.Stone,
            Stretches =
            [
                new RecipeStretch
                {
                    Time = FirstStretch,
                    HoldsNode = true,
                    AtWork = true,
                },
            ],
            WorkFrame = WorkFrame,
        };

    /// <summary>The made-up worker of the converter: the converter worker, who needs no tool.</summary>
    public static WorkerRequest Worker() => new() { Job = new ConverterWorker(), Tool = Good.None };

    /// <summary>
    /// <paramref name="catalog"/> with the converter <see cref="Type"/> added: the entry of its mill with no original code, the recipe given,
    /// and the worker given. Throws what <see cref="ContentCatalog"/> throws where it refuses the result.
    /// </summary>
    public static ContentCatalog Added(ContentCatalog catalog, Recipe? recipe, WorkerRequest? worker) =>
        new(
            catalog.Goods,
            [
                .. catalog.Buildings,
                catalog.Require(BuildingType.Mill) with
                {
                    Name = Type.Name,
                    NameEvidence = null,
                    OriginalCode = null,
                    TieRank = catalog.Buildings.Max(entry => entry.TieRank) + 1,
                    Worker = worker,
                    Recipe = recipe,
                },
            ],
            catalog.Jobs
        );

    /// <summary>The goods of the made-up tables with the request classes of <see cref="ConstructionTables"/>, and the converter added.</summary>
    public static ContentCatalog Catalog(Recipe? recipe = null, WorkerRequest? worker = null) =>
        Added(
            TestCatalog.Of(classes: ConstructionTables.Classes(), buildings: TestCatalog.Buildings(door: 8)),
            recipe ?? Recipe(),
            worker ?? Worker()
        );

    /// <summary>
    /// The building type a game of the made-up tables plays the converter on: a placement builds the types of the original's list only, so
    /// the converter of a set's own stands as its entry of the mill's name, with no original code (<see cref="Converter"/>).
    /// </summary>
    public static readonly BuildingType Played = BuildingType.Mill;

    /// <summary>
    /// The mill's entry of <paramref name="catalog"/> turned into a converter of a set's own: no original code, the recipe given, and the
    /// converter worker as its worker. A game of it leaves out the miller's rules module, which the mill's name would otherwise call.
    /// </summary>
    public static BuildingEntry Converter(ContentCatalog catalog, Recipe recipe) =>
        catalog.Require(Played) with
        {
            NameEvidence = null,
            OriginalCode = null,
            Worker = Worker(),
            Recipe = recipe,
        };

    /// <summary>The made-up tables of <see cref="ConstructionTables"/> with <see cref="Played"/> turned into the converter.</summary>
    public static RuleTables Tables(Recipe? recipe = null)
    {
        var tables = ConstructionTables.Tables();
        var catalog = tables.Catalog;

        return tables.WithCatalog(
            new ContentCatalog(
                catalog.Goods,
                catalog.Buildings.Select(entry =>
                    entry.Name == Played.Name ? Converter(catalog, recipe ?? Recipe()) : entry
                ),
                catalog.Jobs
            )
        );
    }
}
