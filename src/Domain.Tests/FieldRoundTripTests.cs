using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// What the check of the mutable fields sees: small types, each with fields of one shape that the restored object lost. The shapes it does not see stand in
// docs/agents/CODING_PATTERNS.md, "Fields of the game state".
[TestClass]
public sealed class FieldRoundTripTests
{
    [TestMethod]
    public void AFieldOfABaseTypeIsCheckedInTheObjectsOfTheDerivedOnes() =>
        Problems(() => new StepCounter(), counter => new StepCounter { Kept = counter.Kept }, typeof(Counter<>))
            .Should()
            .BeEquivalentTo(
                "Counter`1._count: the state does not hold it",
                "Counter`1._last: the state does not hold it"
            );

    [TestMethod]
    public void AParameterIsMutableWhereACallOfAnyKindWritesIt() =>
        MutableFields
            .Of(typeof(Numbers).Assembly)
            .Where(field => field.DeclaringType == typeof(Numbers))
            .Select(MutableFields.NameOf)
            .Should()
            .BeEquivalentTo("Numbers.next", "Numbers.last", "Numbers.given");

    [TestMethod]
    public void TheStaticFieldOfAnInterfaceAndATypeOfOneFileAreInTheList() =>
        MutableFields
            .Of(typeof(IMade).Assembly)
            .Select(MutableFields.NameOf)
            .Should()
            .Contain(["IMade.Count", "OfOneFile.Count"]);

    [TestMethod]
    public void AReadOnlyCollectionOfEveryKindIsNamed() =>
        Problems(() => new Collections(), _ => new Collections())
            .Select(NameIn)
            .Should()
            .BeEquivalentTo(
                "Collections.Made",
                "Collections._waiting",
                "Collections._flags",
                "Collections._order",
                "Collections._pair",
                "Collections._rows"
            );

    [TestMethod]
    public void AnObjectInATupleIsCheckedThere() =>
        Problems(() => new Pair(), pair => new Pair { Kept = new Item { Stock = pair.Kept.Stock } }, typeof(Item))
            .Should()
            .BeEquivalentTo("Item.Stock: the state does not hold it in Pair._both");

    [TestMethod]
    public void AReadOnlyFieldThatTheRestoredObjectHoldsNothingOrAnotherTypeInIsNamed() =>
        Problems(
                () => new Holder(new Item(), new Item()),
                holder => new Holder(null, "text") { Kept = new Item { Stock = holder.Kept.Stock } },
                typeof(Item)
            )
            .Select(NameIn)
            .Should()
            .BeEquivalentTo("Holder._extra", "Holder._other");

    [TestMethod]
    public void AReadOnlyFieldThatTheCheckTriesCanBeExempt() =>
        Problems(
                () => new Holder(new Item(), new MilitarySettings(new Dictionary<MilitarySetting, int>())),
                holder => new Holder(null, new MilitarySettings(new Dictionary<MilitarySetting, int>()))
                {
                    Kept = new Item { Stock = holder.Kept.Stock },
                },
                ["Holder._extra", "Holder._other"],
                typeof(Item)
            )
            .Should()
            .BeEmpty();

    [TestMethod]
    public void NoFieldHidesTheProblemOfAnother() =>
        Problems(() => new Odd(2), odd => new Odd(odd.Size))
            .Should()
            .BeEquivalentTo(
                "Odd.Size: the check cannot try it",
                "Odd._unset: the sample holds nothing in it that the check can change, so nothing shows that the state holds the field",
                "Odd._grid: the check cannot try it",
                "Odd._after: the state does not hold it"
            );

    [TestMethod]
    public void ObjectsThatHoldEachOtherAndALargeNumberEndTheCheck() =>
        Problems(() => new Parent(), _ => new Parent(), typeof(Child))
            .Should()
            .BeEquivalentTo(
                "Parent._children: the state does not hold it",
                "Parent._large: the state does not hold it",
                "Child.Owner: the state does not hold it in Parent._children"
            );

    [TestMethod]
    public void AnExemptNameOfTwoFieldsIsNamed() =>
        Problems(
                () => new Item(),
                item => new Item { Stock = item.Stock },
                ["Entry.Count"],
                typeof(One.Entry),
                typeof(Other.Entry)
            )
            .Should()
            .BeEquivalentTo("Entry.Count: exempt, and the name of 2 fields");

    // One field for each shape of the document's list, all of them lost in the restored object. A shape that fails here leaves the list.
    [TestMethod]
    public void TheShapesTheDocumentListsPassUnseen()
    {
        Problems(
                Full,
                Restored,
                ["Unseen.Excused"],
                typeof(Item),
                typeof(Box),
                typeof(Fault),
                typeof(Row),
                typeof(Cells)
            )
            .Should()
            .BeEmpty();

        static Unseen Full() =>
            new()
            {
                Seed = 5,
                Second = new Item(),
                Draws = new Random(1),
                View = new List<int> { 1 },
                Set = new HashSet<Item> { new() { Stock = 1 } },
                Next = Counting(),
                Fault = new Fault { HelpLink = "lost" },
                Notes = new Box { Entries = [1] },
                Chain = Row.Nested(depth: 14, last: 5),
                Order = new Dictionary<int, int> { [1] = 0, [2] = 0 },
            };

        static Unseen Restored(Unseen from)
        {
            var one = new Item { Stock = from.First.Stock };

            return new()
            {
                First = one,
                Second = one,
                Items = [new Item { Stock = from.Items[0].Stock }, new Item()],
                Numbers = [from.Numbers[0], 0],
                Row = new Row { Kept = from.Row.Kept },
                Size = (byte)from.Size,
                Notes = new Box { Entries = [.. from.Notes.Entries] },
                Chain = Row.Nested(depth: 14, last: 0) with { Kept = from.Chain.Kept },
                Order = from.Order.Reverse().ToDictionary(),
                Live = from.Live,
                Cells = First(from.Cells[0]),
            };
        }

        static Cells First(int value)
        {
            Cells cells = default;
            cells[0] = value;

            return cells;
        }
    }

    static Func<int> Counting()
    {
        var count = 0;

        return () => count++;
    }

    static IEnumerable<string> Problems<T>(Func<T> sample, Func<T, T> restored, params Type[] others)
        where T : class => Problems(sample, restored, [], others);

    // What the check says of the fields of the type and of the other types, without the values it shows.
    static IEnumerable<string> Problems<T>(
        Func<T> sample,
        Func<T, T> restored,
        IEnumerable<string> exempt,
        params Type[] others
    )
        where T : class
    {
        var check = new FieldRoundTrip
        {
            Sample = () => [sample()],
            Restored = made => [restored((T)made[0])],
            Exempt = exempt.ToDictionary(name => name, _ => "a reason"),
        };
        var fields = MutableFields
            .Of(typeof(T).Assembly)
            .Where(field => field.DeclaringType == typeof(T) || others.Contains(field.DeclaringType));

        return check.Problems([.. fields]).Select(problem => problem.Split(" (")[0]);
    }

    static string NameIn(string problem) => problem.Split(':')[0];

    sealed class Item
    {
        public int Stock { get; set; }
    }

    abstract class Counter<T>
    {
        int _count;
        T? _last;

        public int Kept { get; set; }

        public (int, T?) Take(T next)
        {
            var before = (_count++, _last);
            _last = next;

            return before;
        }
    }

    sealed class StepCounter : Counter<string>;

    // An iterator writes the first parameter, a lambda with a value of its own the second, and a method writes into the third.
    sealed class Numbers(int next, int last, List<int> given, int start)
    {
        public IEnumerable<int> Some(int count)
        {
            for (; count > 0; count--)
            {
                yield return start + next++;
            }
        }

        public Func<int> Later(int by) => () => last += by;

        public void Give() => given.Add(1);
    }

    interface IMade
    {
        static int Count { get; set; }
    }

    sealed class Collections
    {
        static readonly List<int> Made = [];

        readonly ConcurrentQueue<int> _waiting = new();
        readonly BitArray _flags = new(3);
        readonly PriorityQueue<int, int> _order = new();
        readonly (int[] Cells, int Size) _pair = ([1], 1);
        readonly IReadOnlyList<int[]> _rows =
        [
            [1],
        ];

        public int Count => Made.Count + _waiting.Count + _flags.Count + _order.Count + _pair.Size + _rows.Count;
    }

    sealed class Pair
    {
        readonly (Item First, int Size) _both = (new(), 1);

        public Item Kept { get; init; } = new();

        public int Count => _both.First.Stock + _both.Size;
    }

    sealed class Holder(Item? extra, object other)
    {
        readonly Item? _extra = extra;
        readonly object _other = other;

        public Item Kept { get; init; } = new();

        public string Shown => $"{_extra?.Stock} {_other}";
    }

    sealed class Unseen
    {
        static readonly int[] Made = [0];
        static readonly Item Shared = new();

        public int Seed { get; init; }

        public Item? Absent { get; init; }

        public Item First { get; init; } = new();

        public Item Second { get; init; } = new();

        public Random Draws { get; init; } = new(2);

        public IReadOnlyList<int> View { get; init; } = new List<int>();

        public IReadOnlySet<Item> Set { get; init; } = new HashSet<Item>();

        public Func<int> Next { get; init; } = Counting();

        public Fault Fault { get; init; } = new();

        public Box Notes { get; init; } = new();

        public Box OtherNotes { get; init; } = new();

        public Item[] Items { get; init; } = [new(), new()];

        public int[] Numbers { get; init; } = [0, 0];

        public int[] Live { get; init; } = [0];

        public Dictionary<int, int> Order { get; init; } = [];

        public Row Row { get; set; } = new();

        public Row Chain { get; set; } = new();

        public Cells Cells { get; set; }

        public int Size { get; set; } = 3;

        public int Excused { get; set; }

        public int Count() => Made[0]++ + Shared.Stock++;
    }

    sealed class Box
    {
        public List<int> Entries { get; init; } = [];
    }

    // An object whose base type, of another library, keeps the value.
    sealed class Fault : Exception;

    sealed record Row
    {
        public int Kept { get; init; }

        public int Lost { get; init; }

        public Row? Inner { get; init; }

        public static Row Nested(int depth, int last) =>
            depth == 0 ? new Row { Lost = last } : new Row { Inner = Nested(depth - 1, last) };
    }

    [InlineArray(2)]
    struct Cells
    {
        int _first;
    }

    sealed class Odd
    {
        int _after = 3;
        ImmutableArray<int> _unset;
        int[,] _grid = new int[2, 2];

        public Odd(int size)
        {
            ArgumentOutOfRangeException.ThrowIfZero(size);
            Size = size;
        }

        public int Size { get; private set; }

        public int Grow()
        {
            Size++;
            _unset = [_after++];
            _grid = new int[Size, _unset.Length];

            return _grid.Length;
        }
    }

    // Each child holds the parent again, so a walk without an end never comes back.
    sealed class Parent
    {
        readonly List<Child> _children;
        ulong _large = ulong.MaxValue;

        public Parent() => _children = [.. Enumerable.Range(0, 20).Select(_ => new Child { Owner = this })];

        public ulong Shrink() => _large -= (ulong)_children.Count;
    }

    sealed class Child
    {
        public Parent? Owner { get; set; }
    }

    static class One
    {
        public sealed class Entry
        {
            public int Count { get; set; }
        }
    }

    static class Other
    {
        public sealed class Entry
        {
            public int Count { get; set; }
        }
    }
}

file sealed class OfOneFile
{
    public int Count { get; set; }
}
