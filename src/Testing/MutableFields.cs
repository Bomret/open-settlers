using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace OpenSettlers.Testing;

/// <summary>
/// The fields of a library that can change after their object was made. The tests that hold every one of them against the state of a game
/// read this list, so a new field shows up in it by itself.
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
    /// Every mutable field of the classes and structs of <paramref name="library"/>: one the compiler does not hold read-only, and a read-only one that
    /// holds an array or a collection a method can write into. A primary constructor's parameter that is kept as a field counts where a method writes it.
    /// A read-only field that holds one object is not in the list: <see cref="FieldRoundTrip"/> finds it in the sample and checks the object there.
    /// </summary>
    public static IReadOnlyList<FieldInfo> Of(Assembly library) =>
        [
            .. library
                .GetTypes()
                .Where(type => !type.IsEnum && !type.IsInterface && !IsGenerated(type))
                .SelectMany(type => type.GetFields(Declared))
                .Where(field => !field.IsLiteral && CanChange(field)),
        ];

    /// <summary>The field as a failure names it: its type, and the property where the field is a property's own.</summary>
    public static string NameOf(FieldInfo field) => $"{field.DeclaringType!.Name}.{MemberOf(field)}";

    // A closure and the state machine of an iterator live only as long as a call, and the compiler names them with a bracket.
    static bool IsGenerated(Type type) =>
        type.FullName!.Contains('<', StringComparison.Ordinal) || type.IsDefined(typeof(CompilerGeneratedAttribute));

    static string MemberOf(FieldInfo field) =>
        field.Name.StartsWith('<') ? field.Name[1..field.Name.IndexOf('>', StringComparison.Ordinal)] : field.Name;

    static bool CanChange(FieldInfo field) =>
        field.IsInitOnly ? !field.IsStatic && IsOpenCollection(field.FieldType)
        : field.Name.EndsWith(">P", StringComparison.Ordinal) ? IsWrittenByAMethod(field)
        : true;

    // An array, a list, a dictionary, or a set by its own type. An interface that only reads shows none of its holder's writes.
    static bool IsOpenCollection(Type type) =>
        type.IsArray
        || type.GetInterfaces()
            .Append(type)
            .Any(face => face.IsGenericType && face.GetGenericTypeDefinition() == typeof(ICollection<>))
            && !type.Namespace!.EndsWith("Immutable", StringComparison.Ordinal)
        || type.Name.StartsWith("Queue`", StringComparison.Ordinal)
        || type.Name.StartsWith("Stack`", StringComparison.Ordinal);

    // The compiler leaves every kept parameter open to writes, so the methods' code tells: a store into the field, or its address taken.
    static bool IsWrittenByAMethod(FieldInfo field) =>
        field
            .DeclaringType!.GetMethods(Declared)
            .Select(method => method.GetMethodBody()?.GetILAsByteArray() ?? [])
            .Any(code => Writes(code, field.MetadataToken));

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
