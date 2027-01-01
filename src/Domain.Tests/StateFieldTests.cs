using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The state of the domain's tables, map, and settings holds every value of theirs that can change (ADR 0030): a mutable field that a state leaves out
// fails here by its name, and so does one added to a type no sample holds yet.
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
        var check = new FieldRoundTrip
        {
            Sample = () => [new Planted()],
            Restored = sample => [new Planted { Kept = ((Planted)sample[0]).Kept }],
            Exempt = new Dictionary<string, string> { ["Planted._gone"] = "a field that was removed" },
        };

        var problems = check.Problems([
            .. MutableFields.Of(typeof(Planted).Assembly).Where(field => field.DeclaringType == typeof(Planted)),
        ]);

        problems
            .Should()
            .SatisfyRespectively(
                problem => problem.Should().StartWith("Planted._gone: exempt"),
                problem => problem.Should().StartWith("Planted._forgotten: the state does not hold it")
            );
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

    // A type with a field its state forgot, as a later change to the engine can leave one.
    sealed class Planted
    {
        int _forgotten = 3;

        public int Kept { get; set; } = 4;

        public void Forget() => _forgotten++;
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
