using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Adapters.Testing;

/// <summary>
/// An original converter played by the converter worker (ADR 0022): the install's rule tables with the entry of the original's building
/// type given a recipe and the converter worker for its worker, the game without the rules module of the original's job, and the castle's
/// settler of that job turned into a converter worker. The building type keeps its original code, so the fixtures of the original's
/// recordings (the sawmill's, the mill's, the bakery's, and the butcher's) place it as they always do, and the game must hold the recording's
/// bytes apart from the settler's job field (<see cref="WorkerHex"/> writes the original's job there).
/// <para>
/// The recipes restate the rules of the original's modules in the vocabulary of a recipe. The addresses are the original's:
/// the sawmill's work frame 0x7c and time 0x93f at 0x435a6d and 0x435a75, its request rank at 0x42da0b; the mill's frame 0x89 at 0x4338ea,
/// its grinding time 0x17f at 0x433998, its pause 0x5dc at 0x43398f, its request rank at 0x42e2a0; the bakery's frame 0x8a and times
/// 0x2ff and 0x5dc at 0x43370b, 0x433701, and 0x4337ec, its request rank at 0x42e405; the butcher's frame 0x8c and time 0x5ff at 0x43331f
/// and 0x433317, its request rank at 0x42e1de (docs/rules/sawmilling.md, milling.md, baking.md, butchering.md).
/// </para>
/// </summary>
public sealed class ConverterParity
{
    /// <summary>The sawmill: a log in, 0x93f units of sawing with the node held, a plank out.</summary>
    public static ConverterParity Sawmill { get; } =
        new(
            BuildingType.Sawmill,
            new Sawmiller(),
            new Recipe
            {
                Inputs = [new RecipeInput { Good = Good.Log }],
                Output = Good.Plank,
                Stretches =
                [
                    new RecipeStretch
                    {
                        Time = 0x93f,
                        HoldsNode = true,
                        AtWork = false,
                    },
                ],
                WorkFrame = 0x7c,
                Encoding = new RecipeEncoding { State = 0x18, Mode = RecipeMode.Working },
            }
        );

    /// <summary>The mill: a grain in at the rank of the setting for it, two grindings of 0x17f with the node held, each followed by a pause of 0x5dc, flour out.</summary>
    public static ConverterParity Mill { get; } =
        new(
            BuildingType.Mill,
            new Miller(),
            new Recipe
            {
                Inputs = [new RecipeInput { Good = Good.Grain, RankSetting = DistributionSetting.MillGrain }],
                Output = Good.Flour,
                Stretches = [Grinding, Pause, Grinding, Pause],
                WorkFrame = 0x89,
                Encoding = new RecipeEncoding { State = 0x23, Mode = RecipeMode.Stretch },
            }
        );

    /// <summary>The bakery: flour in, 0x2ff units of baking with the node held, a pause of 0x5dc, bread out.</summary>
    public static ConverterParity Baker { get; } =
        new(
            BuildingType.Baker,
            new Baker(),
            new Recipe
            {
                Inputs = [new RecipeInput { Good = Good.Flour }],
                Output = Good.Bread,
                Stretches =
                [
                    new RecipeStretch
                    {
                        Time = 0x2ff,
                        HoldsNode = true,
                        AtWork = false,
                    },
                    Pause,
                ],
                WorkFrame = 0x8a,
                Encoding = new RecipeEncoding { State = 0x24, Mode = RecipeMode.Stretch },
            }
        );

    /// <summary>The butcher's shop: a pig in, 0x5ff units of work with the node held, meat out.</summary>
    public static ConverterParity Butcher { get; } =
        new(
            BuildingType.Butcher,
            new Butcher(),
            new Recipe
            {
                Inputs = [new RecipeInput { Good = Good.Pig }],
                Output = Good.Meat,
                Stretches =
                [
                    new RecipeStretch
                    {
                        Time = 0x5ff,
                        HoldsNode = true,
                        AtWork = false,
                    },
                ],
                WorkFrame = 0x8c,
                Encoding = new RecipeEncoding { State = 0x26, Mode = RecipeMode.Working },
            }
        );

    static RecipeStretch Grinding =>
        new()
        {
            Time = 0x17f,
            HoldsNode = true,
            AtWork = true,
        };

    static RecipeStretch Pause =>
        new()
        {
            Time = 0x5dc,
            HoldsNode = false,
            AtWork = true,
            AddsTime = true,
        };

    ConverterParity(BuildingType type, Job original, Recipe recipe)
    {
        Type = type;
        Original = original;
        Recipe = recipe;
    }

    /// <summary>The original's building type, which the game keeps.</summary>
    public BuildingType Type { get; }

    /// <summary>The original's job of the building's worker, whose rules module the game leaves out.</summary>
    public Job Original { get; }

    /// <summary>The recipe the converter worker plays.</summary>
    public Recipe Recipe { get; }

    /// <summary>The job types whose rules modules the game leaves out.</summary>
    public IReadOnlyCollection<Type> WithoutModules => [Original.GetType()];

    /// <summary>The install's tables with the entry of the type given the recipe and the converter worker.</summary>
    public RuleTables Tables(RuleTables install)
    {
        var catalog = install.Catalog;

        return install.WithCatalog(
            new ContentCatalog(
                catalog.Goods,
                catalog.Buildings.Select(entry =>
                    entry.Name == Type.Name
                        ? entry with
                        {
                            Worker = new WorkerRequest { Job = new ConverterWorker(), Tool = entry.Worker!.Tool },
                            Recipe = Recipe,
                        }
                        : entry
                ),
                catalog.Jobs
            )
        );
    }

    /// <summary>
    /// Turns the castle's settlers of the original's job into converter workers, once the castle is placed: the sawmiller is among the
    /// castle's first settlers, and the castle makes the miller, the baker, and the butcher from a jobless settler on a request, as it
    /// makes a converter worker.
    /// </summary>
    public void TakeUp(Game game)
    {
        foreach (var settler in game.Settlers.Where(settler => settler.Job == Original).ToList())
        {
            settler.TakeUp(new ConverterWorker());
        }
    }

    /// <summary>The settler's 16 bytes as <see cref="WorkerHex"/> writes them for a converter, and as <see cref="WorkerBytes"/> for none.</summary>
    public static string Hex(ConverterParity? converter, Settler settler, int width) =>
        converter is null ? WorkerBytes.Hex(settler, width) : converter.WorkerHex(settler, width);

    /// <summary>The settler's 16 bytes with the original's job where the converter worker stands (<see cref="WorkerBytes.Hex(Settler, int, Job)"/>).</summary>
    public string WorkerHex(Settler settler, int width) =>
        WorkerBytes.Hex(settler, width, settler.Job is ConverterWorker ? Original : settler.Job);
}
