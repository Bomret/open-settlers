using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace OpenSettlers.Application.Testing;

/// <summary>
/// Compares two states of a game (<see cref="GameState"/>) value by value, the values the digest leaves out included. The records of a state hold
/// lists, which their own equality compares as references.
/// </summary>
public static class GameStates
{
    /// <summary>The first value in which the two states differ, by its path, with both values; null where they are the same.</summary>
    public static string? Difference(GameState one, GameState other) => Difference(one, other, "state");

    static string? Difference(object? one, object? other, string path)
    {
        if (Equals(one, other))
        {
            return null;
        }

        // Two collections are the same by their entries: a state read from a save holds other types of collection.
        if (one is IDictionary entries && other is IDictionary otherEntries)
        {
            return DifferenceOfEntries(entries, otherEntries, path);
        }

        if (one is IEnumerable list and not string && other is IEnumerable otherList and not string)
        {
            return DifferenceOfLists([.. list.Cast<object?>()], [.. otherList.Cast<object?>()], path);
        }

        if (one is null || other is null || one.GetType() != other.GetType() || one is string)
        {
            return Both(one, other, path);
        }

        var properties = one.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetIndexParameters().Length == 0)
            .ToArray();
        var inside = properties
            .Select(property => Difference(property.GetValue(one), property.GetValue(other), $"{path}.{property.Name}"))
            .FirstOrDefault(difference => difference is not null);

        // Values that are not equal and show no difference differ in something they do not publish, unless they hold a list.
        return inside ?? (properties.Any(property => HoldsList(property.PropertyType)) ? null : Both(one, other, path));
    }

    static bool HoldsList(Type type) =>
        type != typeof(string)
        && (
            type.IsAssignableTo(typeof(IEnumerable))
            || (
                type.Assembly.GetName().Name!.StartsWith("OpenSettlers", StringComparison.Ordinal)
                && type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Any(property => property.PropertyType != type && HoldsList(property.PropertyType))
            )
        );

    static string? DifferenceOfLists(object?[] one, object?[] other, string path) =>
        one.Length == other.Length
            ? Enumerable
                .Range(0, one.Length)
                .Select(at => Difference(one[at], other[at], $"{path}[{at}]"))
                .FirstOrDefault(difference => difference is not null)
            : Both(one.Length, other.Length, $"{path}.Length");

    static string? DifferenceOfEntries(IDictionary one, IDictionary other, string path) =>
        one.Count == other.Count
            ? one
                .Keys.Cast<object>()
                .Select(key => Difference(one[key], other[key], $"{path}[{key}]"))
                .FirstOrDefault(difference => difference is not null)
            : Both(one.Count, other.Count, $"{path}.Count");

    static string Both(object? one, object? other, string path) =>
        string.Create(CultureInfo.InvariantCulture, $"{path}: {one ?? "nothing"} and {other ?? "nothing"}");
}
