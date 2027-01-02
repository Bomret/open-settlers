using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using OpenSettlers.Domain.Computer;

namespace OpenSettlers.Tests;

// Game states in which every field of every record holds a value that no new object has, found by reflection: a record, a field, and an activity
// that is added to the state is in the next sample by itself. The states have the right types and no meaning, so no game can be built from one.
sealed class StateSamples(RuleTables tables)
{
    // The number of an owner, a direction, a terrain, and every other small value, in turn, so that two fields side by side differ.
    static readonly int[] Numbers = [4, 5];

    readonly Dictionary<Type, object> _known = new()
    {
        [typeof(Good)] = Good.Plank,
        [typeof(BuildingType)] = BuildingType.Sawmill,
        [typeof(DistributionSetting)] = DistributionSetting.MillGrain,
        [typeof(MilitarySetting)] = MilitarySetting.Kept(2),
        [typeof(MapSize)] = MapSize.Offered[2],
        [typeof(Recipe)] = tables.Catalog.Buildings.First(building => building.Recipe is not null).Recipe!,
        [typeof(string)] = "text",
    };

    int _made;

    public GameState State() => (GameState)Made(typeof(GameState));

    /// <summary>A value of the type, each field of it set. An abstract type gives a value of each of its kinds in a list, and the first one elsewhere.</summary>
    object Made(Type type)
    {
        if (_known.TryGetValue(type, out var known))
        {
            return known;
        }

        if (Nullable.GetUnderlyingType(type) is { } underlying)
        {
            return Made(underlying);
        }

        if (type.IsEnum)
        {
            return Enum.GetValues(type).GetValue(Enum.GetValues(type).Length - 1)!;
        }

        if (type == typeof(bool))
        {
            return true;
        }

        if (type.IsPrimitive)
        {
            return Convert.ChangeType(Numbers[_made++ % Numbers.Length], type, null);
        }

        if (type.IsGenericType && typeof(IEnumerable).IsAssignableFrom(type))
        {
            return MadeCollection(type);
        }

        return type.IsAbstract ? Kinds(type).First() : MadeRecord(type);
    }

    object MadeRecord(Type type)
    {
        var record = RuntimeHelpers.GetUninitializedObject(type);
        for (var at = type; at is not null; at = at.BaseType)
        {
            foreach (
                var field in at.GetFields(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly
                )
            )
            {
                field.SetValue(record, Made(field.FieldType));
            }
        }

        return record;
    }

    object MadeCollection(Type type)
    {
        var arguments = type.GetGenericArguments();
        if (arguments.Length == 2)
        {
            return Generic(nameof(Entries), arguments).Invoke(null, [Made(arguments[0]), Made(arguments[1])])!;
        }

        // A list of settlers holds one of each activity, job, errand, and purpose.
        var items =
            arguments[0] == typeof(SettlerState) ? Settlers()
            : arguments[0].IsAbstract ? Kinds(arguments[0])
            : [Made(arguments[0]), Made(arguments[0])];

        return Generic(
                type.GetGenericTypeDefinition() == typeof(ImmutableArray<>) ? nameof(Array) : nameof(List),
                arguments
            )
            .Invoke(null, [items.ToArray()])!;
    }

    IEnumerable<object> Settlers() =>
        Kinds(typeof(Activity))
            .Cast<Activity>()
            .Concat(Kinds(typeof(Errand)).Select(errand => new Leaving { Errand = (Errand)errand }))
            .Concat(
                Kinds(typeof(Purpose))
                    .Select(purpose => new KnightWalks
                    {
                        Trip = new Trip { Remaining = new Vector(-3, 7), Purpose = (Purpose)purpose },
                    })
            )
            .Select(activity => (SettlerState)Made(typeof(SettlerState)) with { Activity = activity })
            .Concat(Kinds(typeof(Job)).Select(job => (SettlerState)Made(typeof(SettlerState)) with { Job = (Job)job }));

    // The jobs by their names, and the figure of a dying knight, which has none. Each kind is made when it is asked for, because an activity can hold
    // another one.
    IEnumerable<object> Kinds(Type type) =>
        type == typeof(Job)
            ? [.. tables.Catalog.Jobs.Select(job => Job.Named(job.Name)!), Dying.Figure]
            : type.Assembly.GetTypes().Where(kind => !kind.IsAbstract && kind.IsAssignableTo(type)).Select(MadeRecord);

    static MethodInfo Generic(string name, Type[] arguments) =>
        typeof(StateSamples)
            .GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(arguments);

    static ImmutableDictionary<TKey, TValue> Entries<TKey, TValue>(TKey key, TValue value)
        where TKey : notnull => ImmutableDictionary<TKey, TValue>.Empty.Add(key, value);

    static ImmutableArray<T> Array<T>(object[] items) => [.. items.Cast<T>()];

    static List<T> List<T>(object[] items) => [.. items.Cast<T>()];
}
