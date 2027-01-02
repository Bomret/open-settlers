using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain.Transport;

namespace OpenSettlers.Tests;

// A file can be whole and hold a state no game can have. It is refused when it is read, and no later tick finds it.
[TestClass]
public sealed class StateCheckTests : IDisposable
{
    static readonly RuleTables Tables = ConverterTables.Tables();

    // A state with one value out of its range, by the member the refusal names.
    static readonly Dictionary<string, Func<GameState, GameState>> Broken = new()
    {
        // The next tick of this game would be past the last one a game counts.
        ["GameState.TickCount"] = state => state with { TickCount = GameTime.MaxTicks },
        ["GameState.PassScanCursor"] = state => state with { PassScanCursor = -1 },
        ["GameState.CarrierFlagCursor"] = state => state with { CarrierFlagCursor = -1 },
        ["GameState.ObjectPass.3"] = state => state with { ObjectPass = (0, 0, state.Map.Size.Width, 0, 0) },
        ["GameState.OwnedNodes"] = state => state with { OwnedNodes = [0, 0, 0, -1] },
        ["StatisticsState.Winner"] = state => state with { Statistics = state.Statistics with { Winner = 4 } },
        ["StatisticsState.SharePositions"] = state =>
            state with
            {
                Statistics = state.Statistics with { SharePositions = [0, 0, 0, Statistics.ShareEntries] },
            },
        ["Road.FromSlot"] = state =>
            state with
            {
                Roads =
                [
                    new Road
                    {
                        FromSlot = 0,
                        FromDirection = 0,
                        ToSlot = 0,
                        ToDirection = 3,
                        Directions = [],
                        Water = false,
                    },
                ],
            },
        ["PlayerState.Military"] = state =>
            WithPlayer(
                state,
                player =>
                    player with
                    {
                        Military = player.Military.SetItem(MilitarySetting.Kept(0), MilitarySetting.MaxDefenders + 1),
                    }
            ),
        ["EmergencyProgramState.FirstSawmill"] = state =>
            WithPlayer(
                state,
                player => player with { Emergency = player.Emergency with { Over = false, FirstSawmill = 3 } }
            ),
        ["GameState.Flags"] = state => state with { Flags = [null!] },
        ["Node.Height"] = state => WithNode(state, new Node { Height = Node.MaxHeight + 1 }),
        ["Node.Owner"] = state => WithNode(state, new Node { Owner = new Owner { Code = 3 } }),
        ["Node.Upper"] = state => WithNode(state, new Node { Upper = new Terrain { Code = 16 } }),
        ["Node.Object"] = state =>
            WithNode(state, new Node { Object = new MapObject { Code = RuleTables.ClassCount } }),
        ["Node.Link"] = state => WithNode(state, Linked(5)),
        ["MapState.Nodes"] = state => state with { Map = state.Map with { Nodes = [default] } },
    };

    readonly string _folder = Directory.CreateTempSubdirectory("state-check").FullName;

    static IEnumerable<object[]> Members => Broken.Keys.Select(member => new object[] { member });

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    [DynamicData(nameof(Members))]
    public void AStateWithAValueNoGameCanHaveIsRefusedWithItsMember(string member)
    {
        var save = PlainSaves.Save(Tables);

        Problem(save).Should().BeNull();
        Problem(save with { State = Broken[member](save.State) })
            .Should()
            .StartWith("The save in slot 1 is damaged")
            .And.Contain(member);
    }

    // A number that is added to the state is in no range, so a damaged save could stop a running game by it.
    [TestMethod]
    public void EveryWholeNumberOfAStateHasARange()
    {
        Numbers(typeof(GameState), [typeof(int), typeof(long)], [])
            .Except(StateRanges.Members)
            .Should()
            .BeEmpty(because: "these numbers have no range");
        // Every word is a value a game can have, apart from the ones with a range.
        StateRanges
            .Members.Except(Numbers(typeof(GameState), [typeof(int), typeof(long), typeof(ushort)], []))
            .Should()
            .BeEmpty(because: "these ranges name no number");
    }

    static GameState WithPlayer(GameState state, Func<PlayerState, PlayerState> changed) =>
        state with
        {
            Players = state.Players with { Blocks = state.Players.Blocks.SetItem(2, changed(state.Players.Blocks[2])) },
        };

    static GameState WithNode(GameState state, Node node) =>
        state with
        {
            Map = state.Map with { Nodes = state.Map.Nodes.SetItem(7, node) },
        };

    static Node Linked(int slot)
    {
        var node = new Node();
        node.LinkTo(slot);

        return node;
    }

    string? Problem(Save save)
    {
        var slots = new SaveSlots(_folder);
        // SaveSlots.Write refuses a broken state, so the file is written past it.
        File.WriteAllBytes(Path.Combine(_folder, "slot-01.save"), SaveFile.Written(save, Tables));
        slots.TryRead(1, Tables, out _, out var problem);

        return problem;
    }

    // The members of the type's records that hold one of the numbers, each as its record and its name, an entry of a tuple with its place.
    static IEnumerable<string> Numbers(Type type, Type[] numbers, HashSet<Type> seen)
    {
        if (
            type.IsEnum
            || !type.Assembly.GetName().Name!.StartsWith("OpenSettlers", StringComparison.Ordinal)
            || StateCheck.WrittenAsOne.Contains(type)
            || !seen.Add(type)
        )
        {
            return [];
        }

        var kinds = type.Assembly.GetTypes().Where(kind => kind != type && kind.IsAssignableTo(type));

        return
        [
            .. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.GetIndexParameters().Length == 0 && property.SetMethod is not null)
                .SelectMany(property =>
                    NumbersOf($"{property.DeclaringType!.Name}.{property.Name}", property.PropertyType, numbers, seen)
                ),
            .. kinds.SelectMany(kind => Numbers(kind, numbers, seen)),
        ];
    }

    static IEnumerable<string> NumbersOf(string member, Type type, Type[] numbers, HashSet<Type> seen)
    {
        var held = Nullable.GetUnderlyingType(type) ?? type;

        return numbers.Contains(held) ? [member]
            : held.IsAssignableTo(typeof(ITuple)) && held.IsGenericType
                ? held.GetGenericArguments()
                    .SelectMany((entry, at) => NumbersOf($"{member}.{at + 1}", entry, numbers, seen))
            : held.IsAssignableTo(typeof(IEnumerable)) && held.IsGenericType
                ? held.GetGenericArguments().SelectMany(entry => NumbersOf(member, entry, numbers, seen))
            : Numbers(held, numbers, seen);
    }
}
