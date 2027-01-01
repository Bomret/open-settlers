using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace OpenSettlers.Testing;

/// <summary>
/// What a test reads of an object by reflection: every field where a library under test declares the type, and the public members alone where
/// another library does (INV-0013). An object of another library that offers a public <c>State()</c> reads as that state.
/// </summary>
sealed class VisibleMembers(IReadOnlySet<Assembly> libraries)
{
    const BindingFlags Fields =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    const BindingFlags Public = BindingFlags.Instance | BindingFlags.Public;

    // A value of a class is described down to this depth; no state nests deeper.
    const int Deepest = 12;

    readonly Dictionary<Type, MemberInfo[]> _members = [];

    /// <summary>Whether a library under test declares the type. An array's assembly is its elements', and it is a collection here.</summary>
    public bool IsOwn(Type type) => !type.IsArray && libraries.Contains(type.Assembly);

    /// <summary>
    /// The values of an object of the type: the fields of an own type with those of its base types, and of any other type the public fields and the public
    /// properties that can be set or initialized. A property that is computed from those is left out.
    /// </summary>
    public MemberInfo[] Of(Type type)
    {
        if (!_members.TryGetValue(type, out var members))
        {
            _members[type] = members = IsOwn(type)
                ? [.. type.GetFields(Fields), .. Of(type.BaseType!)]
                :
                [
                    .. type.GetProperties(Public)
                        .Where(property =>
                            property.GetGetMethod() is not null
                            && property.GetSetMethod() is not null
                            && property.GetIndexParameters().Length == 0
                        ),
                    .. type.GetFields(Public),
                ];
        }

        return members;
    }

    /// <summary>
    /// Whether an object of another library can change, as far as its public members tell: it offers its state, or a public member takes a value
    /// after the object was made.
    /// </summary>
    public bool IsForeignState(Type type) =>
        type.IsClass
        && !IsOwn(type)
        && !typeof(Delegate).IsAssignableFrom(type)
        && (
            StateOf(type) is not null
            || !typeof(IEnumerable).IsAssignableFrom(type)
                && Of(type)
                    .Any(member =>
                        member is PropertyInfo property
                            ? IsSetLater(property)
                            : member is FieldInfo { IsInitOnly: false }
                    )
        );

    /// <summary>A value as text: the same text for two objects that hold the same values.</summary>
    public string Describe(object? value, int depth = 0) =>
        value switch
        {
            null => "null",
            string or Enum or bool => $"{value}",
            IConvertible number => number.ToString(CultureInfo.InvariantCulture),
            Delegate or Type => "code",
            _ when depth == Deepest => "...",
            _ when !IsOwn(value.GetType()) && StateOf(value.GetType()) is { } state => Describe(
                state.Invoke(value, null),
                depth + 1
            ),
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
                    Of(value.GetType())
                        .Select(member =>
                            Describe(
                                member is FieldInfo field
                                    ? field.GetValue(value)
                                    : ((PropertyInfo)member).GetValue(value),
                                depth + 1
                            )
                        )
                )
                + ")",
        };

    static MethodInfo? StateOf(Type type) =>
        type.GetMethod("State", Public, []) is { } state && state.ReturnType != typeof(void) ? state : null;

    // An init accessor is a setter the compiler marks.
    static bool IsSetLater(PropertyInfo property) =>
        property.GetSetMethod() is { } setter && setter.ReturnParameter.GetRequiredCustomModifiers().Length == 0;
}
