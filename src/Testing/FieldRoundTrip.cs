using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace OpenSettlers.Testing;

/// <summary>
/// The check that a state holds the mutable fields: it gives each field another value in a sample of live objects, takes the sample's state, builds
/// the objects from it again, and looks the field up at the same place. A field the state leaves out comes back with its old value. Each field is looked
/// up at every place that holds an object of its type, and a field that holds objects counts as changed where something inside one of them is. The check
/// makes one change to a field at each place, in the first object there that has something to change. <c>docs/agents/CODING_PATTERNS.md</c>, "Fields of
/// the game state", lists the shapes of fields that the check does not see.
/// </summary>
public sealed class FieldRoundTrip
{
    // The first entries stand for the others of a long list, such as the nodes of a map.
    const int Entries = 16;

    // A failure shows this many characters of a value.
    const int Shown = 120;

    /// <summary>Makes the live objects, the same ones at each call, with at least one object of every type that holds a field.</summary>
    public required Func<object[]> Sample { get; init; }

    /// <summary>Builds the objects again from the state of the ones given, in the same order.</summary>
    public required Func<object[], object[]> Restored { get; init; }

    /// <summary>The fields that hold no state of a game, or that nothing writes, by the name <see cref="MutableFields.NameOf"/> gives, each with the reason.</summary>
    public required IReadOnlyDictionary<string, string> Exempt { get; init; }

    /// <summary>Two different values of each type that the check cannot make a value of, such as an abstract record, an interface, or a set.</summary>
    public IReadOnlyDictionary<Type, (object, object)> Values { get; init; } = new Dictionary<Type, (object, object)>();

    /// <summary>
    /// A change to an object of each type of another library that holds state, through its public members. The check reads no other member of such a
    /// type (INV-0013), so it names a field that holds one where the change is missing.
    /// </summary>
    public IReadOnlyDictionary<Type, Action<object>> Changes { get; init; } = new Dictionary<Type, Action<object>>();

    /// <summary>
    /// What is wrong with the fields: each one the state does not hold, each static one, each one that the check cannot try, and each exempt name that
    /// names none of them or several. Two kinds of read-only field are checked beside them: one that holds an object of another library with state of its
    /// own, and one that holds nothing or an object of another type in the restored sample. Empty where the check found nothing.
    /// </summary>
    public IReadOnlyList<string> Problems(IReadOnlyList<FieldInfo> fields)
    {
        var check = new Check(this, fields);
        var tried = fields.Concat(check.ReadOnlyFields).ToLookup(MutableFields.NameOf);

        return
        [
            .. Exempt.Keys.Where(name => !tried.Contains(name)).Select(name => $"{name}: exempt, and no mutable field"),
            .. Exempt
                .Keys.Where(name => tried[name].Count() > 1)
                .Select(name => $"{name}: exempt, and the name of {tried[name].Count()} fields"),
            .. tried
                .Where(named => !Exempt.ContainsKey(named.Key))
                .SelectMany(named => named)
                .Select(check.Problem)
                .OfType<string>(),
        ];
    }

    // One step of the way from the sample to a value: a member, or an entry of a list or a dictionary.
    sealed class Step(object by)
    {
        public FieldInfo? Field => by as FieldInfo;

        // Null where the holder has no such place: a sample and its restored one can differ.
        public object? Of(object? holder) =>
            (by, holder) switch
            {
                (FieldInfo or PropertyInfo, _) when !((MemberInfo)by).DeclaringType!.IsInstanceOfType(holder) => null,
                (FieldInfo field, _) => field.GetValue(holder),
                (PropertyInfo property, _) => property.GetValue(holder),
                (_, IDictionary entries) => entries.Contains(by) ? entries[by] : null,
                (int at, IList list) => at < list.Count ? list[at] : null,
                _ => null,
            };

        public void Put(object holder, object? value)
        {
            switch (by)
            {
                case FieldInfo field:
                    field.SetValue(holder, value);

                    break;
                case PropertyInfo property:
                    property.SetValue(holder, value);

                    break;
                case var key when holder is IDictionary entries:
                    entries[key] = value;

                    break;
                default:
                    ((IList)holder)[(int)by] = value;

                    break;
            }
        }
    }

    // The ways to the objects of one type in one field, such as the items of a table. The field is null for an object of the sample itself.
    sealed class Place(FieldInfo? holder)
    {
        public FieldInfo? Holder => holder;

        // Each way with the type that declares the fields: a generic one differs from object to object.
        public List<(Type Type, Step[] Steps)> Ways { get; } = [];
    }

    // One check of a library's fields.
    sealed class Check
    {
        readonly FieldRoundTrip _trip;
        readonly VisibleMembers _visible;
        readonly ILookup<Type, FieldInfo> _mutable;
        readonly object[] _unchanged;
        readonly Dictionary<Type, Dictionary<string, Place>> _places = [];
        readonly Dictionary<(Module, int), FieldInfo> _readOnly = [];

        // The objects the check looked into for its present change, so that two that hold each other end the search.
        readonly HashSet<object> _tried = [with(ReferenceEqualityComparer.Instance)];

        public Check(FieldRoundTrip trip, IReadOnlyList<FieldInfo> fields)
        {
            _trip = trip;
            var sample = trip.Sample();
            _visible = new VisibleMembers(sample.Select(root => root.GetType().Assembly).ToHashSet());
            _mutable = fields
                .Where(field => !field.IsStatic && !trip.Exempt.ContainsKey(MutableFields.NameOf(field)))
                .ToLookup(field => field.DeclaringType!);
            // The places of the restored objects: an object made at its first use stands in the sample alone.
            _unchanged = trip.Restored(sample);
            FindPlaces(sample);
            foreach (var field in fields)
            {
                _readOnly.Remove((field.Module, field.MetadataToken));
            }
        }

        // The read-only fields that the check tries beside the listed ones.
        public IEnumerable<FieldInfo> ReadOnlyFields => _readOnly.Values;

        // A state can refuse the changed value, or the check a type it has no case for: the field is named, and the others are checked.
        public string? Problem(FieldInfo field)
        {
            try
            {
                return Found(field);
            }
            catch (Exception refused)
            {
                var cause = refused is TargetInvocationException { InnerException: { } inner } ? inner : refused;

                return $"{MutableFields.NameOf(field)}: the check cannot try it ({cause.GetType().Name}: {cause.Message})";
            }
        }

        string? Found(FieldInfo field)
        {
            var name = MutableFields.NameOf(field);
            if (field.IsStatic)
            {
                return $"{name}: static, so no state of a game can hold it";
            }

            if (!_places.TryGetValue(Definition(field.DeclaringType!), out var places))
            {
                return $"{name}: the sample holds no {field.DeclaringType!.Name}, so nothing shows that the state holds the field";
            }

            // One place with something to change is enough: a collection can be empty at the others.
            var found = places.Values.Select(place => (place.Holder, Loss: Loss(field, place))).ToList();
            if (found.All(at => at.Loss is null))
            {
                return $"{name}: the sample holds nothing in it that the check can change, so nothing shows that the state holds the field";
            }

            var lost = found.Where(at => at.Loss is { Length: > 0 }).ToList();
            var holders = lost.Select(at => at.Holder)
                .OfType<FieldInfo>()
                .Select(MutableFields.NameOf)
                .Distinct()
                .Order(StringComparer.Ordinal)
                .ToList();

            return lost.Count == 0
                ? null
                : $"{name}: the state does not hold it{(holders.Count == 0 ? "" : " in " + string.Join(", ", holders))} ({lost[0].Loss})";
        }

        // What the field lost at the place, empty where the state holds it, and null where no object at the place has anything to change. The unchanged
        // sample is compared as well: a changed value can equal the one a new object starts with.
        string? Loss(FieldInfo field, Place place)
        {
            var sample = _trip.Sample();
            foreach (var (type, steps) in place.Ways)
            {
                Step[] way = [.. steps, new Step(In(type, field))];
                var before = Text(sample, way);
                var unchanged = Text(_unchanged, way);
                if (unchanged != before)
                {
                    return Difference(before, unchanged);
                }

                _tried.Clear();
                if (Changed(In(type, field).FieldType, Read(sample, way)) is not { } changed)
                {
                    continue;
                }

                Write(sample, way, 0, changed);
                var after = Text(sample, way);
                if (after == before)
                {
                    return $"the check's change to {Excerpt(before, 0)} does not show";
                }

                var restored = Text(_trip.Restored(sample), way);

                return restored == after ? "" : Difference(after, restored);
            }

            return null;
        }

        static string Difference(string expected, string actual)
        {
            var at = expected.Zip(actual).TakeWhile(pair => pair.First == pair.Second).Count();

            return $"{Excerpt(expected, at)} came back as {Excerpt(actual, at)}";
        }

        // A long text from shortly before the place that matters.
        static string Excerpt(string text, int at)
        {
            var from = text.Length <= Shown ? 0 : Math.Max(0, at - Shown / 2);

            return (from > 0 ? "..." : "")
                + (text.Length - from <= Shown ? text[from..] : text[from..(from + Shown)] + "...");
        }

        string Text(object[] sample, Step[] way) => _visible.Describe(Read(sample, way));

        static object? Read(object from, IEnumerable<Step> way) =>
            way.Aggregate<Step, object?>(from, (holder, step) => step.Of(holder));

        static Type Definition(Type type) => type.IsGenericType ? type.GetGenericTypeDefinition() : type;

        // The field in the type of an object, where a generic type declares it.
        FieldInfo In(Type type, FieldInfo field) =>
            type.IsGenericType
                ? _visible.Of(type).OfType<FieldInfo>().First(own => own.HasSameMetadataDefinitionAs(field))
                : field;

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

        // Every object of the restored sample once, by the shortest way to it. An object of another library is the end of its way: what it holds is
        // that library's own test.
        void FindPlaces(object[] sample)
        {
            var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
            var open = new Queue<(object Value, Step[] Way)>();
            open.Enqueue((_unchanged, []));
            while (open.TryDequeue(out var found))
            {
                var type = found.Value.GetType();
                if (_visible.IsForeignState(type))
                {
                    var holder = FieldsOn(found.Way).Last();
                    // An exempt holder leaves the object to another one.
                    if (_trip.Exempt.ContainsKey(MutableFields.NameOf(holder)) || seen.Add(found.Value))
                    {
                        _readOnly.TryAdd((holder.Module, holder.MetadataToken), holder);
                    }

                    continue;
                }

                if (!type.IsValueType && !seen.Add(found.Value))
                {
                    continue;
                }

                if (_visible.IsOwn(type))
                {
                    AddPlaces(type, found.Way);
                }

                var original = Read(sample, found.Way);
                foreach (var (step, value) in Inside(found.Value))
                {
                    if (step.Field is { } field && IsOfAnotherKind(step.Of(original), value))
                    {
                        _readOnly.TryAdd((field.Module, field.MetadataToken), field);
                    }

                    if (value is not null)
                    {
                        open.Enqueue((value, [.. found.Way, step]));
                    }
                }
            }
        }

        // The restored value is null or of another type. A collection can come back as one of another type with the same entries.
        static bool IsOfAnotherKind(object? original, object? restored) =>
            original is not null && restored is string or not IEnumerable && restored?.GetType() != original.GetType();

        // The fields on a way that a library under test declares, which leaves out those of a tuple.
        IEnumerable<FieldInfo> FieldsOn(Step[] way) =>
            way.Select(step => step.Field).OfType<FieldInfo>().Where(field => _visible.IsOwn(field.DeclaringType!));

        // The object is a place of the fields of its base types too.
        void AddPlaces(Type type, Step[] way)
        {
            for (var at = type; _visible.IsOwn(at); at = at.BaseType!)
            {
                AddPlace(at, way);
            }
        }

        void AddPlace(Type type, Step[] way)
        {
            var fields = FieldsOn(way).ToList();
            if (!_places.TryGetValue(Definition(type), out var places))
            {
                _places[Definition(type)] = places = [];
            }

            var key = string.Join(" ", fields.Select(field => $"{field.Module.Name}:{field.MetadataToken}"));
            if (!places.TryGetValue(key, out var place))
            {
                places[key] = place = new Place(fields.LastOrDefault());
            }

            place.Ways.Add((type, way));
        }

        IEnumerable<(Step, object?)> Inside(object value)
        {
            if (_visible.IsOwn(value.GetType()))
            {
                return _visible.Of(value.GetType()).Select(field => (new Step(field), new Step(field).Of(value)));
            }

            return value switch
            {
                IDictionary entries => entries
                    .Keys.Cast<object>()
                    .ToList()
                    .Select(key => (new Step(key), entries[key])),
                _ when VisibleMembers.IsUnsetList(value) => [],
                // A grid takes more than one index.
                IList list and not Array { Rank: > 1 } => Enumerable
                    .Range(0, list.Count)
                    .Where(index => list[index] is not null)
                    .Take(Entries)
                    .Select(index => (new Step(index), list[index])),
                // A tuple and its like.
                _ => _visible
                    .Of(value.GetType())
                    .OfType<FieldInfo>()
                    .Select(field => (new Step(field), new Step(field).Of(value))),
            };
        }

        // Another value of the field's type than the one it holds, or the same object with something inside it changed; null where the value holds
        // nothing that the check can change.
        object? Changed(Type type, object? value)
        {
            if (_trip.Values.TryGetValue(type, out var values))
            {
                return _visible.Describe(value) == _visible.Describe(values.Item1) ? values.Item2 : values.Item1;
            }

            if (Nullable.GetUnderlyingType(type) is { } underlying)
            {
                return Changed(underlying, value ?? RuntimeHelpers.GetUninitializedObject(underlying));
            }

            return value switch
            {
                bool flag => !flag,
                Enum word => Enum.GetValues(type).Cast<object>().First(other => !other.Equals(word)),
                IConvertible number when type.IsPrimitive => Convert.ChangeType(
                    number.Equals(RuntimeHelpers.GetUninitializedObject(type)) ? 1 : 0,
                    type,
                    System.Globalization.CultureInfo.InvariantCulture
                ),
                string text => text + "x",
                not null when !_tried.Add(value) => null,
                IDictionary { IsReadOnly: true } or IList { IsReadOnly: true } => null,
                IDictionary entries => ChangedEntry(entries, entries.Keys.Cast<object>().ToList()),
                IList list => ChangedEntry(list, Enumerable.Range(0, list.Count).Cast<object>()),
                null when type == typeof(string) => "x",
                null when type.IsArray => Array.CreateInstance(type.GetElementType()!, new int[type.GetArrayRank()]),
                null => type.IsAbstract ? null : RuntimeHelpers.GetUninitializedObject(type),
                _ when _trip.Changes.TryGetValue(value.GetType(), out var change) => ChangedBy(change, value),
                _ when _visible.IsForeignState(value.GetType()) => null,
                _ when MutableOf(value.GetType()).ToList() is { Count: > 0 } fields => ChangedMember(
                    value,
                    value.GetType().IsValueType ? _visible.Of(value.GetType()) : fields
                ),
                _ => ChangedCopy(value),
            };
        }

        // The collection with its first entry changed that can be.
        object? ChangedEntry(object collection, IEnumerable<object> keys)
        {
            var declared =
                collection.GetType().GetElementType() ?? collection.GetType().GetGenericArguments().LastOrDefault();
            foreach (var key in keys)
            {
                var step = new Step(key);
                var entry = step.Of(collection);
                var type = _trip.Values.ContainsKey(declared!) ? declared! : entry?.GetType() ?? declared!;
                if ((entry is null && type.IsClass) || Changed(type, entry) is not { } changed)
                {
                    continue;
                }

                step.Put(collection, changed);

                return collection;
            }

            return null;
        }

        static object ChangedBy(Action<object> change, object value)
        {
            change(value);

            return value;
        }

        // The mutable fields of an own type, those of a plain value first: they are the smallest change.
        IEnumerable<FieldInfo> MutableOf(Type of)
        {
            var fields = Enumerable.Empty<FieldInfo>();
            for (var at = of; at is not null; at = at.BaseType)
            {
                var type = at;
                fields = fields.Concat(_mutable[Definition(at)].Select(field => In(type, field)));
            }

            return fields.OrderBy(field => field.FieldType.IsValueType ? 0 : 1);
        }

        // An object that holds its values for good changes as a whole.
        object? ChangedCopy(object value)
        {
            var copy = RuntimeHelpers.GetUninitializedObject(value.GetType());
            var members = _visible.Of(value.GetType());
            foreach (var step in members.Select(member => new Step(member)))
            {
                step.Put(copy, step.Of(value));
            }

            return ChangedMember(copy, members);
        }

        object? ChangedMember(object value, IEnumerable<MemberInfo> members)
        {
            foreach (var member in members)
            {
                var step = new Step(member);
                var type = member is FieldInfo field ? field.FieldType : ((PropertyInfo)member).PropertyType;
                if (Changed(type, step.Of(value)) is { } changed)
                {
                    step.Put(value, changed);

                    return value;
                }
            }

            return null;
        }
    }
}
