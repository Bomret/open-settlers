using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The state of the domain's tables, map, and settings holds their mutable fields (ADR 0030): one that a state leaves out fails here by its name, and so
// do a static one and one added to a type no sample holds yet. docs/agents/CODING_PATTERNS.md, "Fields of the game state", lists the shapes of fields
// that the check does not see.
[TestClass]
public sealed class StateFieldTests
{
    static readonly Dictionary<MilitarySetting, int> MilitaryDefaults = MilitarySetting.All.ToDictionary(
        setting => setting,
        setting => setting.Minimum
    );

    static readonly Dictionary<DistributionSetting, ushort> DistributionDefaults = DistributionSetting.All.ToDictionary(
        entry => entry.Setting,
        _ => (ushort)7
    );

    static readonly FieldRoundTrip Check = new()
    {
        Sample = Sample,
        Restored = Restored,
        Exempt = new Dictionary<string, string>
        {
            ["ContentCatalog._byName"] = "the content set's own, no game writes it",
            ["ContentCatalog._buildingsByName"] = "the content set's own, no game writes it",
            ["ContentCatalog._jobsByName"] = "the content set's own, no game writes it",
            ["RoadNetwork._bySide"] = "an index of _roads, which Add and Remove keep and a restore builds again",
            ["RuleTables.Catalog"] = "the content set's own, no game writes it",
            ["RuleTables.MilitaryDefaults"] = "the content set's own, no game writes it",
            ["RuleTables._jobData"] = "the content set's own, no game writes it",
        },
        Values = new Dictionary<Type, (object, object)>
        {
            [typeof(Job)] = (new Woodcutter(), new Knight(3)),
            [typeof(Activity)] = (new WaitsInCastle { Storage = 2 }, new WaitsInCastle { Storage = 5 }),
        },
    };

    [TestMethod]
    public void TheStateHoldsEveryMutableFieldOfTheDomain()
    {
        var problems = Check.Problems(MutableFields.Of(typeof(Map).Assembly));

        problems.Should().BeEmpty(because: string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void AFieldTheStateLeavesOutIsNamed()
    {
        var problems = PlantedProblems(
            new Dictionary<Type, Action<object>>
            {
                [typeof(MilitarySettings)] = settings =>
                    ((MilitarySettings)settings).TrySet(MilitarySetting.CastleDefenders, 7).Should().BeTrue(),
            }
        );

        problems
            .Should()
            .BeEquivalentTo(
                "Planted._gone: exempt, and no mutable field",
                "Planted._everywhere: static, so no state of a game can hold it",
                "Planted._forgotten: the state does not hold it",
                "Planted._never: the state does not hold it",
                "Planted._unknown: the sample holds nothing in it that the check can change, so nothing shows that the state holds the field",
                "Planted._raised: the state does not hold it",
                "Planted._items: the state does not hold it",
                "Planted._notes: the state does not hold it",
                "Planted._planned: the state does not hold it",
                "Planted._reserve: the state does not hold it",
                "PlantedItem.Stock: the state does not hold it in Planted._items, Planted._spare"
            );
    }

    [TestMethod]
    public void AFieldThatHoldsAnObjectOfAnotherLibraryIsNamedWhereTheCheckHasNoChangeForIt()
    {
        var problems = PlantedProblems([]);

        problems
            .Where(problem => problem.Contains("that the check can change", StringComparison.Ordinal))
            .Select(problem => problem.Split(':')[0])
            .Should()
            .BeEquivalentTo("Planted._planned", "Planted._reserve", "Planted._unknown", "Planted.KeptSettings");
    }

    [TestMethod]
    public void AFreeSlotBetweenUsedOnesIsTheNextOneTakenAfterARestore()
    {
        FlagTable flags = new()
        {
            { 1, 2 },
            { 3, 4 },
            { 5, 6 },
        };
        flags[1].Places[2].Lay(Good.Log, destination: 2, way: 4);
        flags.Free(1);

        var restored = new FlagTable(flags.State());

        restored.Count.Should().Be(3);
        restored[1].IsFree.Should().BeTrue();
        restored[1].Places[2].Destination.Should().Be(2, because: "a free slot keeps its item");
        restored.NextSlot.Should().Be(1);
    }

    [TestMethod]
    public void AStateOfAnotherShapeIsRefused()
    {
        var map = new Map(MapSize.Offered[0]).State();
        var flag = new Flag(1, 2).State();
        var settings = new MilitarySettings(MilitaryDefaults).State();

        var shortMap = () => new Map(map with { Nodes = map.Nodes[..^1] });
        var flagWithoutPlaces = () => new Flag(flag with { Places = [] });
        var fewerSettings = () => new MilitarySettings(MilitaryDefaults, settings.Remove(MilitarySetting.All[0]));

        shortMap.Should().Throw<ArgumentException>().WithMessage("*1023*");
        flagWithoutPlaces.Should().Throw<ArgumentException>().WithMessage("*places*");
        fewerSettings.Should().Throw<ArgumentException>().WithMessage($"*{MilitarySetting.All[0].Name}*");
    }

    // What the check says of the planted types, without the values it shows.
    static IEnumerable<string> PlantedProblems(Dictionary<Type, Action<object>> changes)
    {
        var check = new FieldRoundTrip
        {
            Sample = () => [new Planted().Raised()],
            Restored = sample => [((Planted)sample[0]).Restored()],
            Exempt = new Dictionary<string, string> { ["Planted._gone"] = "a field that was removed" },
            Changes = changes,
        };
        var fields = MutableFields
            .Of(typeof(Planted).Assembly)
            .Where(field => field.DeclaringType == typeof(Planted) || field.DeclaringType == typeof(PlantedItem));

        return check.Problems([.. fields]).Select(problem => problem.Split(" (")[0]);
    }

    // A type with fields its state forgot, as a later change to the engine can leave them: a static number, a number, one that the sample raised from its
    // start, an array and a list that are null in the sample, items of a type that its state holds in another place, notes that never change, and objects
    // of another library.
    sealed class Planted
    {
        static int _everywhere = 3;

        int _forgotten = 3;
        int _raised;
        int[]? _never;
        IReadOnlyList<int>? _unknown;
        readonly PlantedItem[] _items = [new(), new()];
        readonly PlantedItem _spare = new();
        readonly PlantedNote[] _notes = [new() { Text = "a" }];
        readonly MilitarySettings[] _planned = [new(MilitaryDefaults)];
        readonly MilitarySettings _reserve = new(MilitaryDefaults);

        public int Kept { get; set; } = 4;

        public PlantedItem KeptItem { get; private init; } = new();

        public MilitarySettings KeptSettings { get; private init; } = new(MilitaryDefaults);

        public Planted Raised()
        {
            _raised = 5;

            return this;
        }

        public Planted Restored() =>
            new()
            {
                Kept = Kept,
                KeptItem = new PlantedItem { Stock = KeptItem.Stock },
                KeptSettings = new MilitarySettings(MilitaryDefaults, KeptSettings.State()),
            };

        public void Fill() => _unknown = _never = [1];

        public int Forgotten() =>
            _forgotten++
            + _everywhere++
            + _raised
            + (_never?.Length ?? 0)
            + (_unknown?.Count ?? 0)
            + _items.Length
            + _planned.Length
            + _spare.Stock
            + _notes.Length
            + _reserve.WantedDefenders;
    }

    sealed class PlantedItem
    {
        public int Stock { get; set; }
    }

    sealed record PlantedNote
    {
        public required string Text { get; init; }
    }

    static object[] Sample()
    {
        var map = new Map(MapSize.Offered[0]);
        map.At(0).LinkTo(3);
        var mine = new Building(BuildingType.Sawmill, 1, 2, 0);
        mine.Knights.Add(4);
        mine.RecordMineCycle(dug: true);
        BuildingTable buildings = [mine];
        var flags = new FlagTable { { 1, 2 } };
        RoadNetwork roads = new();
        roads.Add(
            new Road
            {
                FromSlot = 0,
                FromDirection = 0,
                ToSlot = 1,
                ToDirection = 3,
                Directions = [0],
                Water = true,
            }
        );
        SettlerTable settlers = [new Settler(new Woodcutter(), 1, 2, 3, 4, new WaitsInCastle { Storage = 2 })];

        return
        [
            map,
            buildings,
            flags,
            roads,
            settlers,
            new MilitarySettings(MilitaryDefaults),
            new DistributionSettings(DistributionDefaults),
        ];
    }

    static object[] Restored(object[] sample) =>
        [
            new Map(((Map)sample[0]).State()),
            new BuildingTable(((BuildingTable)sample[1]).State()),
            new FlagTable(((FlagTable)sample[2]).State()),
            new RoadNetwork(((RoadNetwork)sample[3]).State()),
            new SettlerTable(((SettlerTable)sample[4]).State()),
            new MilitarySettings(MilitaryDefaults, ((MilitarySettings)sample[5]).State()),
            new DistributionSettings(DistributionDefaults, ((DistributionSettings)sample[6]).State()),
        ];
}
