using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using OpenSettlers.Application.Storage;

namespace OpenSettlers.Saves;

/// <summary>
/// Finds the value of a state that no game can have. A rule of the running game would meet it at some later tick and stop the game with an error, so a state
/// with one is neither loaded nor saved. The check finds the values by reflection, and <see cref="StateRanges"/> holds their ranges.
/// </summary>
static class StateCheck
{
    // The one list of records in which null stands for something: a free slot of the storage table.
    const string FreeSlots = nameof(StorageTableState) + "." + nameof(StorageTableState.Items);

    static readonly ConcurrentDictionary<Type, PropertyInfo[]> Members = [];

    /// <summary>The types a save holds as one name or one packed value. Their converters check the names, and <see cref="Problem"/> checks the nodes.</summary>
    public static IReadOnlySet<Type> WrittenAsOne { get; } =
        new HashSet<Type>
        {
            typeof(Good),
            typeof(BuildingType),
            typeof(Job),
            typeof(DistributionSetting),
            typeof(MilitarySetting),
            typeof(Recipe),
            typeof(MapSize),
            typeof(Direction),
            typeof(Vector),
            typeof(Node),
        };

    /// <summary>The first value no game can have, by the record and the member that hold it; null where there is none.</summary>
    /// <param name="state">The state.</param>
    /// <param name="tables">The rules the state is read with.</param>
    public static string? Problem(GameState state, RuleTables tables) =>
        OfRecord(state, new StateRanges(state)) ?? OfNodes(state, tables);

    static string? OfRecord(object record, StateRanges ranges) =>
        Members
            .GetOrAdd(
                record.GetType(),
                type =>
                    [
                        .. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                            // A member without a setter is computed from the others.
                            .Where(property => property.SetMethod is not null && !IsFree(property.PropertyType)),
                    ]
            )
            .Select(member =>
                OfValue($"{member.DeclaringType!.Name}.{member.Name}", record, member.GetValue(record), ranges)
            )
            .FirstOrDefault(problem => problem is not null);

    static string? OfValue(string member, object holder, object? value, StateRanges ranges) =>
        value switch
        {
            null => null,
            int or long or ushort => OfNumber(member, holder, Convert.ToInt64(value, null), ranges),
            Enum => Enum.IsDefined(value.GetType(), value) ? null : $"{member} is {value}",
            _ when IsFree(value.GetType()) => null,
            ITuple tuple => Enumerable
                .Range(0, tuple.Length)
                .Select(at => OfValue($"{member}.{at + 1}", holder, tuple[at], ranges))
                .FirstOrDefault(problem => problem is not null),
            IDictionary entries => OfEntries(member, holder, entries.Values, ranges),
            IEnumerable entries => OfEntries(member, holder, entries, ranges),
            _ => OfRecord(value, ranges),
        };

    static string? OfNumber(string member, object holder, long number, StateRanges ranges) =>
        ranges.Holds(member, holder, number) ? null : $"{member} is {number}";

    static string? OfEntries(string member, object holder, IEnumerable entries, StateRanges ranges)
    {
        var type = entries.GetType();
        var holdsNull =
            member == FreeSlots
            || (type.IsGenericType && Nullable.GetUnderlyingType(type.GetGenericArguments()[^1]) is not null);

        return entries
            .Cast<object?>()
            .Select(entry =>
                entry is null && !holdsNull ? $"{member} holds an empty entry" : OfValue(member, holder, entry, ranges)
            )
            .FirstOrDefault(problem => problem is not null);
    }

    // Whether any value of the type is one a game can have: the types a converter checks, and those whose own bounds are the range.
    static bool IsFree(Type type) =>
        type == typeof(string)
        || (type.IsPrimitive && type != typeof(int) && type != typeof(long) && type != typeof(ushort))
        || WrittenAsOne.Contains(type)
        // The long lists of bytes and nodes hold nothing to check one by one.
        || (
            type.IsGenericType
            && type.GetGenericTypeDefinition() == typeof(ImmutableArray<>)
            && IsFree(type.GetGenericArguments()[0])
        );

    static string? OfNodes(GameState state, RuleTables tables)
    {
        var nodes = state.Map.Nodes;
        if (nodes.Length != state.Map.Size.Width * state.Map.Size.Height)
        {
            return $"{nameof(MapState)}.{nameof(MapState.Nodes)} holds {nodes.Length} nodes";
        }

        foreach (var node in nodes)
        {
            var problem =
                node.Height > Node.MaxHeight ? $"{nameof(Node.Height)} is {node.Height}"
                : node.Owner.Code is not (0 or (>= 4 and <= 7)) ? $"{nameof(Node.Owner)} is {node.Owner.Code}"
                : node.Upper.Code > 15 ? $"{nameof(Node.Upper)} is {node.Upper.Code}"
                : node.Lower.Code > 15 ? $"{nameof(Node.Lower)} is {node.Lower.Code}"
                : node.Object.Code >= RuleTables.ClassCount ? $"{nameof(Node.Object)} is {node.Object.Code}"
                : node.Roads.Bits > 63 ? $"{nameof(Node.Roads)} is {node.Roads.Bits}"
                : node.DepositType > 7 ? $"{nameof(Node.DepositType)} is {node.DepositType}"
                : node.DepositAmount > 31 ? $"{nameof(Node.DepositAmount)} is {node.DepositAmount}"
                : LinksToNothing(node, state, tables) ? $"{nameof(Node.Link)} is {node.LinkedSlot}"
                : null;
            if (problem is not null)
            {
                return $"{nameof(Node)}.{problem}";
            }
        }

        return null;
    }

    // A flag's node and a building's link to their slots, and no other node has a link.
    static bool LinksToNothing(Node node, GameState state, RuleTables tables)
    {
        var on = tables.ClassOf(node.Object);

        return (node.Link is not null || on.IsFlagOrBuilding)
            && (uint)node.LinkedSlot >= (uint)(on.IsFlag ? state.Flags.Length : state.Buildings.Length);
    }
}
