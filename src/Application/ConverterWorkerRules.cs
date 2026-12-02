using System;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The converters of the content catalog that have a recipe (<see cref="BuildingEntry.Recipe"/>, ADR 0022) and their converter worker. The
/// work is the one the original's converter modules play, read from the recipe instead of from constants (<see cref="SawmillerRules"/>,
/// <see cref="MillerRules"/>, <see cref="BakerRules"/>, <see cref="ButcherRules"/>): the building's turn keeps the rank of its flag's
/// request for each input, the start routine at the door makes those requests (each input in its own word), and the work waits until every
/// input is on site, takes one of each out of the building's fill,
/// works the recipe's stretches, and sends the worker out with the output (state 0xb, <see cref="HutWork.StepOutWithGood"/>), who lays it
/// on the flag and goes back in. **Not ported:** the player statistic the step out counts (the goods made). **Two inputs:** a recipe of two inputs
/// keeps the rank of each input's request, asks for both at the door (<see cref="TwoInputRequest"/>), and waits until both are on site,
/// then takes one of each (the smelters, <see cref="SmelterWorkerRules"/>).
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class ConverterWorkerRules(JobParts parts) : JobRules<ConverterWorker>(parts)
{
    readonly SettlerMovement _movement = parts.Movement;
    readonly FlagTable _flags = parts.Flags;
    readonly GameHistory _history = parts.History;
    readonly HutWork _hut = parts.Hut;
    readonly DistributionSettings _settings = parts.Settings;

    // The fill byte counts the input on site in its high nibble.
    const int OnSite = 0xf0;
    const int OneOnSite = 0x10;

    /// <summary>Registers the behaviour of the converter worker's work.</summary>
    public override void Register(ActivityRegistry registry) =>
        registry.Register<Converts>((slot, settler, _) => Work(slot, settler));

    /// <summary>
    /// The turn of each building that is no site and has a recipe, as the turn of the original's converter handlers (<c>0x42da0b</c>,
    /// <c>0x42e2a0</c>, <c>0x42e37e</c>, <c>0x42e1b3</c>): with the worker inside, or where the request it just made found no worker, the
    /// rank of the flag's request for each input is the recipe's rank base shifted right by the goods the building holds of that input, on
    /// site and on the way, and 0 where it holds eight or more. A recipe of one input keeps that one request; a recipe of two keeps the
    /// request of each input in its own word. A building with no recipe is left alone: its own job's module keeps its request.
    /// </summary>
    public override void Turn(Building building)
    {
        if (_movement.Tables.RecipeOf(building.Type) is not { } recipe || !FoodHutRequest.KeepsRank(building))
        {
            return;
        }

        foreach (var input in recipe.Inputs)
        {
            var rankBase = input.RankSetting is { } setting ? _settings.Rank(setting) : input.RankBase;
            FoodHutRequest.SetRank(
                _movement,
                _flags,
                building,
                input.Good,
                FoodHutRequest.RankOf(building, _movement.Tables.FillCounterOf(input.Good), rankBase)
            );
        }
    }

    /// <summary>
    /// The start routine at the door, run where the worker has stepped through it: he leaves the converter's node, and where the mode byte he
    /// walked in with is not 0 (the first time, not after he put the output down) the flag asks for the inputs, with rank 0. A recipe of one
    /// input asks for it in its word and clears the other word; a recipe of two asks for each input in its own word. He then waits until
    /// every input is on site.
    /// </summary>
    public override void Start(int slot, Settler settler, Building building)
    {
        var recipe =
            _movement.Tables.RecipeOf(building.Type)
            ?? throw new InvalidOperationException(
                $"The converter worker works in the building type '{building.Type.Name}', which has no recipe."
            );
        _movement.Release(_movement.Map.Index(settler.X, settler.Y));
        var residue = _movement.ResidueOf(settler.Activity);
        if (residue.Mode != 0)
        {
            if (recipe.Inputs.Length == 2)
            {
                TwoInputRequest.Ask(_movement, _flags, building, recipe.Inputs[0].Good, recipe.Inputs[1].Good);
            }
            else
            {
                FoodHutRequest.Ask(_movement, _flags, building, recipe.Inputs[0].Good);
            }
        }

        var next = new Converts { Recipe = recipe, Phase = 0 };
        if (recipe.Encoding?.TypeMark is { } mark)
        {
            // The type mark takes byte 13 and the mode byte is 0, as the smelter worker's start routine writes them (0x43d035).
            _movement.Become(settler, next, residue with { Mode = 0, Target = (residue.Target & 0xff) | (mark << 8) });
        }
        else
        {
            _movement.Become(settler, next);
        }
    }

    // Waiting (stretch 0), unless every input is on site (the high nibble of its fill byte) he changes nothing: a building with only one of
    // two inputs keeps him waiting. With every input on site he takes one of each out of the fill and starts the first stretch. In a stretch the time since the stamp comes off the timer, and where it has run out the next
    // stretch starts; after the last he steps out with the output.
    void Work(int slot, Settler settler)
    {
        var activity = (Converts)settler.Activity;
        var recipe = activity.Recipe;
        var node = _movement.Map.Index(settler.X, settler.Y);
        var done = false;
        if (activity.Phase == 0)
        {
            // The handover counts each input on site in the high nibble of the byte its good's entry names.
            if (_movement.BuildingAt(node) is { } building && recipe.Inputs.All(input => OnSiteIn(building, input)))
            {
                foreach (var input in recipe.Inputs)
                {
                    var counter = _movement.Tables.HandoverCounterOf(input.Good);
                    building.SetFill(counter, building.FillOf(counter) - OneOnSite);
                }

                Enter(slot, settler, node, recipe, 1);
                settler.Stamp = _movement.Clock;
            }
        }
        else if (_movement.TimerRan(settler))
        {
            done = NextStretch(slot, settler, node, recipe, activity.Phase);
        }

        _history.RecordSettler(slot, EventType.Converts, Cause.Settlers);
        if (done)
        {
            _hut.StepOutWithGood(slot, settler);
        }
    }

    bool OnSiteIn(Building building, RecipeInput input) =>
        (building.FillOf(_movement.Tables.HandoverCounterOf(input.Good)) & OnSite) != 0;

    // The loop over the stretches that follow one that ran out: a stretch that sets the timer waits for it, a stretch that adds to it waits
    // where the sum carries out of the timer's 16 bits and else the next one follows at once. True where the output is ready.
    bool NextStretch(int slot, Settler settler, int node, Recipe recipe, int phase)
    {
        while (true)
        {
            phase++;
            if (phase > recipe.Stretches.Length)
            {
                Finish(settler, node, recipe);

                return true;
            }

            if (Enter(slot, settler, node, recipe, phase))
            {
                return false;
            }
        }
    }

    // The start of the stretch with the number <paramref name="phase"/>: the building is marked as working or not, the worker holds the
    // node and shows at his work or lets it go, and the timer is set or added to. True where the stretch waits for the timer.
    bool Enter(int slot, Settler settler, int node, Recipe recipe, int phase)
    {
        var stretch = recipe.Stretches[phase - 1];
        if (_movement.BuildingAt(node) is { } building)
        {
            building.AtWork = stretch.AtWork;
        }

        _movement.Become(settler, new Converts { Recipe = recipe, Phase = phase });
        if (stretch.HoldsNode)
        {
            settler.Frame = recipe.WorkFrame;
            _movement.Occupy(node, slot);
        }
        else
        {
            _movement.Release(node);
        }

        if (stretch.AddsTime && phase > 1)
        {
            return SettlerMovement.AddToTimer(settler, stretch.Time);
        }

        settler.Timer = (ushort)stretch.Time;

        return true;
    }

    // The end of the work: the building is no longer working, the node goes free where the last stretch held it, and the worker steps out
    // with the output.
    void Finish(Settler settler, int node, Recipe recipe)
    {
        if (_movement.BuildingAt(node) is { } building)
        {
            building.AtWork = false;
        }

        if (recipe.Stretches[^1].HoldsNode)
        {
            _movement.Release(node);
        }

        _movement.Become(settler, new StepsOutWithGood { Good = recipe.Output });
    }
}
