using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace OpenSettlers.Testing;

/// <summary>
/// The check that a captured state holds every mutable field: it gives each field another value in a sample of live objects, takes the sample's state,
/// builds the objects from it again, and looks the field up at the same place. A field the state leaves out comes back with its old value.
/// </summary>
public sealed class FieldRoundTrip
{
    const BindingFlags Fields =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    // A value of a class is described down to this depth; no state nests deeper.
    const int Deepest = 12;

    /// <summary>Makes the live objects, the same ones at each call, with at least one object of every type that holds a field.</summary>
    public required Func<object[]> Sample { get; init; }

    /// <summary>Builds the objects again from the state of the ones given, in the same order.</summary>
    public required Func<object[], object[]> Restored { get; init; }

    /// <summary>The fields that hold no state of a game, by the name <see cref="MutableFields.NameOf"/> gives, each with the reason.</summary>
    public required IReadOnlyDictionary<string, string> Exempt { get; init; }

    /// <summary>Two different values of each type that the check cannot make a value of, such as an abstract record.</summary>
    public IReadOnlyDictionary<Type, (object, object)> Values { get; init; } = new Dictionary<Type, (object, object)>();

    /// <summary>
    /// What is wrong with the fields: each one the state does not hold, each one the sample has no object for, and each exempt name that names none of
    /// them. Empty where the state holds every field.
    /// </summary>
    public IReadOnlyList<string> Problems(IReadOnlyList<FieldInfo> fields)
    {
        var names = fields.Select(MutableFields.NameOf).ToHashSet();
        // The places of the restored objects: an object made at its first use stands in the sample alone.
        var places = Places(Restored(Sample()));

        return
        [
            .. Exempt.Keys.Where(name => !names.Contains(name)).Select(name => $"{name}: exempt, and no mutable field"),
            .. fields
                .Where(field => !Exempt.ContainsKey(MutableFields.NameOf(field)))
                .Select(field => Problem(field, places))
                .OfType<string>(),
        ];
    }

    string? Problem(FieldInfo field, Dictionary<Type, Step[]> places)
    {
        var name = MutableFields.NameOf(field);
        if (!places.TryGetValue(field.DeclaringType!, out var place))
        {
            return $"{name}: the sample holds no {field.DeclaringType!.Name}, so nothing shows that the state holds the field";
        }

        var sample = Sample();
        Step[] way = [.. place, new Step(field)];
        if (Changed(field.FieldType, Read(sample, way)) is not { } changed)
        {
            return $"{name}: the sample holds nothing in it, so nothing shows that the state holds the field";
        }

        Write(sample, way, 0, changed);
        var expected = Describe(Read(sample, way), 0);
        var actual = Describe(Read(Restored(sample), way), 0);

        return actual == expected ? null : $"{name}: the state does not hold it ({expected} came back as {actual})";
    }

    // One step of the way from the sample to a value: a field, or an entry of a list or a dictionary.
    sealed record Step(object By)
    {
        public object? Of(object holder) =>
            By is FieldInfo field ? field.GetValue(holder)
            : holder is IDictionary entries ? entries[By]
            : ((IList)holder)[(int)By];

        public void Put(object holder, object? value)
        {
            switch (By)
            {
                case FieldInfo field:
                    field.SetValue(holder, value);

                    break;
                case var key when holder is IDictionary entries:
                    entries[key] = value;

                    break;
                default:
                    ((IList)holder)[(int)By] = value;

                    break;
            }
        }
    }

    static object? Read(object from, IEnumerable<Step> way) =>
        way.Aggregate<Step, object?>(from, (holder, step) => step.Of(holder!));

    // A struct on the way is a copy, so each holder takes its changed value back.
    static void Write(object holder, Step[] way, int at, object? value)
    {
        if (at == way.Length - 1)
        {
            way[at].Put(holder, value);

            return;
        }

        var next = way[at].Of(holder)!;
        Write(next, way, at + 1, value);
        if (next.GetType().IsValueType)
        {
            way[at].Put(holder, next);
        }
    }

    // The way to the first object of each type of the sample's libraries.
    static Dictionary<Type, Step[]> Places(object[] sample)
    {
        var libraries = sample.Select(root => root.GetType().Assembly).ToHashSet();
        var places = new Dictionary<Type, Step[]>();
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var open = new Queue<(object Value, Step[] Way)>();
        open.Enqueue((sample, []));
        while (open.TryDequeue(out var found))
        {
            var type = found.Value.GetType();
            if (!type.IsValueType && !seen.Add(found.Value))
            {
                continue;
            }

            foreach (var (step, value) in Inside(found.Value, libraries))
            {
                if (value is not null)
                {
                    open.Enqueue((value, [.. found.Way, step]));
                }
            }

            if (IsOf(libraries, type))
            {
                places.TryAdd(type, found.Way);
            }
        }

        return places;
    }

    static IEnumerable<(Step, object?)> Inside(object value, HashSet<Assembly> libraries)
    {
        if (IsOf(libraries, value.GetType()))
        {
            return FieldsOf(value.GetType()).Select(field => (new Step(field), field.GetValue(value)));
        }

        return value switch
        {
            IDictionary entries => entries.Keys.Cast<object>().ToList().Select(key => (new Step(key), entries[key])),
            // The first entries stand for the others of a long list, such as the nodes of a map.
            IList list when HoldsObjects(list) => Enumerable
                .Range(0, Math.Min(list.Count, 16))
                .Select(index => (new Step(index), list[index])),
            _ => [],
        };
    }

    static bool HoldsObjects(IList list) =>
        list.Cast<object?>().FirstOrDefault(entry => entry is not null) is { } first
        && !(first is string || first.GetType().IsPrimitive);

    // An array's assembly is its elements', and it is a collection here.
    static bool IsOf(HashSet<Assembly> libraries, Type type) => !type.IsArray && libraries.Contains(type.Assembly);

    static IEnumerable<FieldInfo> FieldsOf(Type type)
    {
        for (var at = type; at is not null && at != typeof(object); at = at.BaseType)
        {
            foreach (var field in at.GetFields(Fields))
            {
                yield return field;
            }
        }
    }

    // Another value of the field's type than the one it holds; null where an empty collection gives nothing to change.
    object? Changed(Type type, object? value)
    {
        if (Values.TryGetValue(type, out var values))
        {
            return Describe(value, 0) == Describe(values.Item1, 0) ? values.Item2 : values.Item1;
        }

        if (Nullable.GetUnderlyingType(type) is { } underlying)
        {
            return Changed(underlying, value ?? RuntimeHelpers.GetUninitializedObject(underlying));
        }

        switch (value)
        {
            case bool flag:
                return !flag;
            case Enum word:
                return Enum.GetValues(type).Cast<object>().First(other => !other.Equals(word));
            case IConvertible number when type.IsPrimitive:
                return Convert.ChangeType(
                    number.ToInt64(null) == 0 ? 1 : 0,
                    type,
                    System.Globalization.CultureInfo.InvariantCulture
                );
            case string text:
                return text + "x";
            case IDictionary entries:
                return ChangedEntry(entries, entries.Keys.Cast<object>().FirstOrDefault());
            case IList list:
                return ChangedEntry(
                    list,
                    list.Count == 0
                        ? null
                        : Math.Max(0, list.Cast<object?>().ToList().FindIndex(entry => entry is not null))
                );
            case null:
                return type == typeof(string) ? "x" : RuntimeHelpers.GetUninitializedObject(type);
        }

        var other = value.GetType().IsValueType ? value : RuntimeHelpers.GetUninitializedObject(value.GetType());
        foreach (var field in FieldsOf(type).Take(1))
        {
            field.SetValue(other, Changed(field.FieldType, field.GetValue(value)));
        }

        return other;
    }

    // The collection with an entry changed; null where it has none to change. An entry that is an object with fields of its own is changed through
    // them, one by one.
    object? ChangedEntry(object collection, object? key)
    {
        if (key is null)
        {
            return null;
        }

        var step = new Step(key);
        var entry = step.Of(collection);
        if (entry is IList or IDictionary)
        {
            return Changed(entry.GetType(), entry) is null ? null : collection;
        }

        var type =
            entry?.GetType()
            ?? collection.GetType().GetElementType()
            ?? collection.GetType().GetGenericArguments().Last();
        if (type.IsClass && type != typeof(string) && !Values.ContainsKey(type))
        {
            return entry is null ? null : collection;
        }

        step.Put(collection, Changed(type, entry));

        return collection;
    }

    // A value as text: the same text for two objects that hold the same values.
    static string Describe(object? value, int depth) =>
        value switch
        {
            null => "null",
            string or Enum or bool => $"{value}",
            IConvertible number => number.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Delegate or Type => "code",
            _ when depth == Deepest => "...",
            IDictionary entries => "{"
                + string.Join(
                    ", ",
                    entries
                        .Keys.Cast<object>()
                        .Select(key => $"{Describe(key, depth + 1)}: {Describe(entries[key], depth + 1)}")
                        .Order(StringComparer.Ordinal)
                )
                + "}",
            IEnumerable list => "["
                + string.Join(", ", list.Cast<object?>().Take(4096).Select(entry => Describe(entry, depth + 1)))
                + "]",
            _ => value.GetType().Name
                + "("
                + string.Join(
                    ", ",
                    FieldsOf(value.GetType()).Select(field => Describe(field.GetValue(value), depth + 1))
                )
                + ")",
        };
}
