using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace OpenSettlers.Testing;

/// <summary>
/// The fields of a library that can change after their object was made. The tests that hold them against the state of a game read this list, so a new
/// field shows up in it by itself. <c>docs/agents/CODING_PATTERNS.md</c>, "Fields of the game state", names the shapes it leaves out.
/// </summary>
public static class MutableFields
{
    const BindingFlags Declared =
        BindingFlags.Instance
        | BindingFlags.Static
        | BindingFlags.Public
        | BindingFlags.NonPublic
        | BindingFlags.DeclaredOnly;

    /// <summary>
    /// Every mutable field of the types of <paramref name="library"/>, the static ones included: one the compiler does not hold read-only, and a read-only
    /// one that holds an array or a collection a method can write into. A static read-only array is left out. A primary constructor's parameter that is
    /// kept as a field counts where code after the construction writes it, or where it holds such a collection. A read-only field that holds one object is
    /// not in the list: <see cref="FieldRoundTrip"/> finds it in the sample and checks the object there.
    /// </summary>
    public static IReadOnlyList<FieldInfo> Of(Assembly library) =>
        [
            .. library
                .GetTypes()
                .Where(type => !type.IsEnum && !IsGenerated(type))
                .SelectMany(type => type.GetFields(Declared))
                .Where(field => !field.IsLiteral && CanChange(field)),
        ];

    /// <summary>The field as a failure names it: its type, and the property where the field is a property's own.</summary>
    public static string NameOf(FieldInfo field) => $"{WithoutFile(field.DeclaringType!.Name)}.{MemberOf(field)}";

    // A closure and the state machine of an iterator live only as long as a call, and the compiler names them with a bracket.
    static bool IsGenerated(Type type) =>
        WithoutFile(type.FullName!).Contains('<', StringComparison.Ordinal)
        || type.IsDefined(typeof(CompilerGeneratedAttribute));

    // The compiler puts the file before the name of a type that only one file sees, in brackets and with a hash of its path.
    static string WithoutFile(string name) => Regex.Replace(name, "<[^>]*>F[0-9A-F]+__", "");

    static string MemberOf(FieldInfo field) =>
        field.Name.StartsWith('<') ? field.Name[1..field.Name.IndexOf('>', StringComparison.Ordinal)] : field.Name;

    static bool CanChange(FieldInfo field) =>
        field.Name.EndsWith(">P", StringComparison.Ordinal)
            ? IsOpenCollection(field.FieldType) || IsWrittenByACall(field)
        // A static read-only array is a table of constants in these libraries.
        : field.IsInitOnly ? IsOpenCollection(field.FieldType) && !(field.IsStatic && field.FieldType.IsArray)
        : true;

    /// <summary>
    /// An array, or a list, a dictionary, a set, or a queue by its own type, and a type such as a tuple that has one among its type arguments. An
    /// interface that only reads shows none of its holder's writes.
    /// </summary>
    internal static bool IsOpenCollection(Type type) =>
        !typeof(Delegate).IsAssignableFrom(type)
        && (
            type.IsArray
            || type.Namespace is not ("System.Collections.Immutable" or "System.Collections.Frozen")
                && (
                    typeof(ICollection).IsAssignableFrom(type)
                    || type.Name.StartsWith("PriorityQueue`", StringComparison.Ordinal)
                    || type.GetInterfaces()
                        .Append(type)
                        .Any(face => face.IsGenericType && face.GetGenericTypeDefinition() == typeof(ICollection<>))
                )
            || type.GetGenericArguments().Any(IsOpenCollection)
        );

    // The compiler leaves every kept parameter open to writes, so the code of the calls tells: a store into the field, or its address taken. The code of
    // a generic type names its fields in another way, so each of its parameters counts as written.
    static bool IsWrittenByACall(FieldInfo field) =>
        field.DeclaringType!.IsGenericType
        || CodeOf(field.DeclaringType).Any(code => Writes(code, field.MetadataToken));

    // The methods of the type, and those of the types the compiler writes into it for an iterator, an async method, or a lambda.
    static IEnumerable<byte[]> CodeOf(Type type) =>
        type.GetMethods(Declared)
            .Select(method => method.GetMethodBody()?.GetILAsByteArray() ?? [])
            .Concat(type.GetNestedTypes(Declared).Where(IsGenerated).SelectMany(CodeOf));

    static bool Writes(byte[] code, int token)
    {
        for (var at = 0; at + 4 < code.Length; at++)
        {
            if (
                (code[at] == OpCodes.Stfld.Value || code[at] == OpCodes.Ldflda.Value)
                && BitConverter.ToInt32(code, at + 1) == token
            )
            {
                return true;
            }
        }

        return false;
    }
}
