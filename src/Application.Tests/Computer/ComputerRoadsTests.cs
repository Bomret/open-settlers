using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Computer;

// The judgment branches of the computer player's road search (docs/rules/computer-roads.md) on hand-made flat maps and made-up tables, so a
// run without the install exercises them. The emulator-backed cases are in ComputerRoadSearchTests in src/Adapters.Tests. On a flat map
// whose every node the player owns, a step costs 3 and the first step from the start costs 2 and 30 more for the six cells next to the
// start, so a flag two steps east is 2 + 30 + 3 = 35 away.
[TestClass]
public sealed class ComputerRoadsTests
{
    const int Start = 10;

    static Map OwnedMap()
    {
        var map = GameBench.Flat();
        for (var index = 0; index < map.Count; index++)
        {
            map.At(index).Owner = Owner.Player(0);
        }

        return map;
    }

    static void StandFlag(Map map, int x, int y)
    {
        map.At(x, y).Object = MapObject.Flag;
        map.At(x, y).FlagMark = true;
    }

    static ComputerRoads RoadsOn(
        Map map,
        BuildingTable? buildings = null,
        FlagTable? flags = null,
        RoadNetwork? network = null,
        RuleTables? tables = null
    ) => new(tables ?? MadeProgram.MadeTables(), map, buildings ?? [], network ?? new RoadNetwork(), flags ?? []);

    static int ScoreOfTheFlagTwoEastWith(Func<Map, ComputerRoads> roads, Action<Map>? prepare = null)
    {
        var map = OwnedMap();
        StandFlag(map, Start + 2, Start);
        prepare?.Invoke(map);

        return roads(map).Candidates(0, Start, Start, new RoadSearchSettings()).Single().Score;
    }

    [TestMethod]
    public void AFlagOfThePlayerTwoStepsAwayIsATargetWhoseScoreIsThePathsCost()
    {
        var map = OwnedMap();
        StandFlag(map, Start + 2, Start);

        var found = RoadsOn(map).Candidates(0, Start, Start, new RoadSearchSettings()).Single();

        found.Score.Should().Be(35);
        found.IsSite.Should().BeFalse();
        found.Directions.Should().Equal(0, 0);
    }

    [TestMethod]
    public void AFlagOfAnotherPlayerIsLeftOut()
    {
        var map = OwnedMap();
        StandFlag(map, Start + 2, Start);
        map.At(Start + 2, Start).Owner = Owner.Player(1);

        RoadsOn(map).Candidates(0, Start, Start, new RoadSearchSettings()).Should().BeEmpty();
    }

    [TestMethod]
    public void AStampedFlagIsLeftOutInTheFlagModesBelowZeroAndAFarOneStaysATargetInMinusTwo()
    {
        var map = OwnedMap();
        StandFlag(map, Start + 2, Start);
        var stamped = new HashSet<(int, int)> { (Start + 2, Start) };
        var roads = RoadsOn(map);

        roads
            .Candidates(
                0,
                Start,
                Start,
                new RoadSearchSettings
                {
                    Mode = -1,
                    Stamped = stamped,
                    Far = stamped,
                }
            )
            .Should()
            .BeEmpty(because: "mode -1 leaves out every stamped flag, a far one too");
        roads
            .Candidates(0, Start, Start, new RoadSearchSettings { Mode = -2, Stamped = stamped })
            .Should()
            .BeEmpty(because: "mode -2 leaves out a stamped flag that is near");
        roads
            .Candidates(
                0,
                Start,
                Start,
                new RoadSearchSettings
                {
                    Mode = -2,
                    Stamped = stamped,
                    Far = stamped,
                }
            )
            .Should()
            .ContainSingle(because: "mode -2 keeps a stamped flag that is far");
    }

    [TestMethod]
    public void TheSearchStopsWhereTheScoreReachesTheThreshold()
    {
        var map = OwnedMap();
        StandFlag(map, Start + 2, Start);
        var roads = RoadsOn(map);
        var sent = new List<RoadPlan>();

        roads.Run(
            0,
            Start,
            Start,
            new RoadSearchSettings { Threshold = 35 },
            plan =>
            {
                sent.Add(plan);
                return true;
            }
        );
        sent.Should().BeEmpty(because: "the score 35 reaches the threshold 35");

        roads.Run(
            0,
            Start,
            Start,
            new RoadSearchSettings { Threshold = 36 },
            plan =>
            {
                sent.Add(plan);
                return true;
            }
        );
        sent.Should().ContainSingle();
    }

    [TestMethod]
    public void ATargetWhoseScoreIsNotAboveTheLimitTimesItsStepsIsDropped()
    {
        var map = OwnedMap();
        StandFlag(map, Start + 2, Start);
        var roads = RoadsOn(map);
        var sent = new List<RoadPlan>();

        roads.Run(
            0,
            Start,
            Start,
            new RoadSearchSettings { Limit = 17 },
            plan =>
            {
                sent.Add(plan);
                return true;
            }
        );
        sent.Should().BeEmpty(because: "17 * 2 = 34 does not exceed the score 35");

        roads.Run(
            0,
            Start,
            Start,
            new RoadSearchSettings { Limit = 18 },
            plan =>
            {
                sent.Add(plan);
                return true;
            }
        );
        sent.Should().ContainSingle(because: "18 * 2 = 36 exceeds the score 35");
    }

    [TestMethod]
    public void TheFirstRoadAtModeZeroOrBelowInstallsTheThresholdAndTheLimitThatWereNotSet()
    {
        var map = OwnedMap();
        StandFlag(map, Start + 2, Start);
        var settings = new RoadSearchSettings { Refill = 9 };

        var result = RoadsOn(map).Run(0, Start, Start, settings, _ => true);

        settings.Threshold.Should().Be(70, because: "twice the score 35 is 70, which the cap of 70 does not lower");
        settings.Limit.Should().Be(9, because: "the limit that the word +0x1a8 holds");
        result.Should().Be(0);
    }

    [TestMethod]
    public void ATwiceBuiltFlagModeAboveZeroCountsDownAndAtZeroSetsTheThresholdTo70AndTheLimitTo10()
    {
        var map = OwnedMap();
        StandFlag(map, Start + 2, Start);
        StandFlag(map, Start - 2, Start);
        var settings = new RoadSearchSettings { Mode = 2 };

        RoadsOn(map).Run(0, Start, Start, settings, _ => true);

        settings.Mode.Should().Be(0);
        settings.Threshold.Should().Be(70);
        settings.Limit.Should().Be(10);
    }

    [TestMethod]
    public void TheCheapestTargetGoesFirstAndARefusedRoadLetsTheNextBeTried()
    {
        var map = OwnedMap();
        StandFlag(map, Start + 3, Start);
        StandFlag(map, Start - 2, Start);
        var sent = new List<RoadPlan>();

        var result = RoadsOn(map)
            .Run(
                0,
                Start,
                Start,
                new RoadSearchSettings(),
                plan =>
                {
                    sent.Add(plan);
                    return sent.Count == 2;
                }
            );

        sent.Select(plan => plan.Directions.Count).Should().Equal(2, 3);
        result.Should().Be(0, because: "the second road was built");
    }

    [TestMethod]
    public void ARoadWithNodesOfRoadsBeforeItsLastIsRefusedByTheCommit()
    {
        var map = OwnedMap();
        StandFlag(map, Start + 2, Start);
        map.At(Start + 1, Start).Roads = RoadSet.Of(1).With(4);
        var sent = new List<RoadPlan>();

        RoadsOn(map)
            .Run(
                0,
                Start,
                Start,
                new RoadSearchSettings(),
                plan =>
                {
                    sent.Add(plan);
                    return true;
                }
            );

        sent.Should().BeEmpty();
    }

    [TestMethod]
    public void ASiteEndAcrossTheSeamIsHandedOverWithTheCoordinatesOfTheNodeItIsOn()
    {
        var map = OwnedMap();
        var width = map.Size.Width;
        var near = width - 3;
        map.At(0, Start).Roads = RoadSet.Of(2).With(5);
        var sent = new List<RoadPlan>();

        RoadsOn(map)
            .Run(
                0,
                near,
                Start,
                new RoadSearchSettings(),
                plan =>
                {
                    sent.Add(plan);
                    return true;
                }
            );

        var plan = sent.Should().ContainSingle().Subject;
        plan.EndsAtNewFlag.Should().BeTrue();
        (plan.EndX, plan.EndY).Should().Be((0, Start), because: "the node east of the last column is the first column");
    }

    [TestMethod]
    public void InTheFreeSiteModeASiteIsListedButNoRoadToItIsHandedOver()
    {
        // The original's commit leaves the road's +4 bits alone in this mode and calls 0x4655d4 for a site in node state 7, which the road
        // command does not do, so no plan reaches the caller (docs/rules/computer-roads.md, "The commit").
        var map = OwnedMap();
        for (var dy = -6; dy <= 6; dy++)
        {
            for (var dx = -6; dx <= 6; dx++)
            {
                map.At(Start + dx, Start + dy).Upper = new Terrain { Code = 0 };
                map.At(Start + dx, Start + dy).Lower = new Terrain { Code = 0 };
            }
        }

        map.At(Start + 3, Start).Upper = Terrain.Lowland;
        map.At(Start + 3, Start).Lower = Terrain.Lowland;
        var roads = RoadsOn(map);
        var settings = new RoadSearchSettings { FreeSites = true, Mode = -1 };
        var sent = new List<RoadPlan>();

        roads.Candidates(0, Start, Start, settings).Should().Contain(candidate => candidate.IsSite);
        roads.Run(
            0,
            Start,
            Start,
            settings,
            plan =>
            {
                sent.Add(plan);
                return true;
            }
        );

        sent.Should().BeEmpty();
    }

    [TestMethod]
    public void AFarmAddsTheCostsOfTheTablesShapeAroundItAndAForestersHutAddsItsOwn()
    {
        var plain = ScoreOfTheFlagTwoEastWith(map => RoadsOn(map));

        var withFarm = ScoreOfTheFlagTwoEastWith(
            map => RoadsOn(map, BuildingsOf(map, BuildingType.Farm, MapObject.LargeHut, Start + 1, Start + 2)),
            null
        );
        var withForester = ScoreOfTheFlagTwoEastWith(
            map => RoadsOn(map, BuildingsOf(map, BuildingType.Forester, MapObject.Hut, Start + 1, Start + 3)),
            null
        );

        withFarm
            .Should()
            .Be(plain + 5, because: "the made-up farm shape holds 5 on the node between the start and the flag");
        withForester.Should().Be(plain + 2, because: "the made-up forester shape holds 2 there");
    }

    [TestMethod]
    public void AFarmOfAnotherPlayerAndAHutThatIsNoForesterAddNothing()
    {
        var plain = ScoreOfTheFlagTwoEastWith(map => RoadsOn(map));
        var other = ScoreOfTheFlagTwoEastWith(map =>
            RoadsOn(map, BuildingsOf(map, BuildingType.Farm, MapObject.LargeHut, Start + 1, Start + 2, 1))
        );
        var hut = ScoreOfTheFlagTwoEastWith(map =>
            RoadsOn(map, BuildingsOf(map, BuildingType.Farm, MapObject.Hut, Start + 1, Start + 2))
        );

        other.Should().Be(plain);
        hut.Should().Be(plain, because: "a farm stands as a large hut, so a hut of the farm's type is not read");
    }

    [TestMethod]
    public void TheSearchIsRefusedWhereTheTablesHoldNoAvoidanceShapes()
    {
        var map = OwnedMap();
        var bare = new RuleTables(
            [.. MadeProgram.MadeTables().Classes],
            [.. Enumerable.Range(0, RuleTables.StartStockRows).Select(_ => new Dictionary<Good, byte>())]
        );

        Action build = () => _ = RoadsOn(map, tables: bare);

        build.Should().Throw<InvalidOperationException>();
    }

    static BuildingTable BuildingsOf(Map map, BuildingType type, MapObject standing, int x, int y, int player = 0)
    {
        var table = new BuildingTable();
        var slot = table.Add(new Building(type, x, y, -1) { Player = player });
        map.At(x, y).Object = standing;
        map.At(x, y).LinkTo(slot);

        return table;
    }

    // A chain of flags 0 to 5, each joined to the next by a road that leaves in the direction 0 and arrives in the direction 3.
    static (FlagTable Flags, RoadNetwork Network) Chain(int length)
    {
        var flags = new FlagTable();
        var network = new RoadNetwork();
        for (var i = 0; i < length; i++)
        {
            flags.Add(Start + i, Start);
        }

        for (var i = 0; i + 1 < length; i++)
        {
            network.Add(
                new Road
                {
                    FromSlot = i,
                    FromDirection = 0,
                    ToSlot = i + 1,
                    ToDirection = 3,
                    Directions = [0],
                    Water = false,
                }
            );
        }

        return (flags, network);
    }

    [TestMethod]
    public void AStorageFlagWhereverTheWalkReachesItGivesFlagModeMinusTwo()
    {
        var (flags, network) = Chain(6);
        var roads = RoadsOn(OwnedMap(), flags: flags, network: network);

        var settings = roads.ConnectFlag(0, Start, Start, slot => slot == 5, _ => false)!;

        (settings.Mode, settings.Threshold, settings.Limit).Should().Be((-2, 100, 20));
        settings
            .Far.Should()
            .BeEquivalentTo(
                new[] { (Start + 3, Start), (Start + 4, Start) },
                because: "the flags the walk visits after its third layer"
            );
    }

    [TestMethod]
    public void AWalkThatFindsNoStorageFlagGivesFlagModeMinusOneWithNoThresholdAndNoLimit()
    {
        var (flags, network) = Chain(6);
        var roads = RoadsOn(OwnedMap(), flags: flags, network: network);

        var settings = roads.ConnectFlag(0, Start, Start, _ => false, _ => false)!;

        (settings.Mode, settings.Threshold, settings.Limit, settings.Result).Should().Be((-1, 0, 0, 0xffff));
        settings.Stamped.Should().HaveCount(6, because: "every flag the roads reach is stamped");
    }

    [TestMethod]
    public void AStorageFlagThatOnlyAWaterRoadLeadsToIsNoneTheWalkReaches()
    {
        var (flags, network) = Chain(2);
        var water = network.Roads[0] with { Water = true };
        network.Remove(network.Roads[0]);
        network.Add(water);
        var roads = RoadsOn(OwnedMap(), flags: flags, network: network);

        var settings = roads.ConnectFlag(0, Start, Start, slot => slot == 1, _ => false)!;

        (settings.Mode, settings.Threshold, settings.Limit, settings.Result).Should().Be((-1, 0, 0, 0xffff));
        settings.Stamped.Should().NotContain((Start + 1, Start));
    }

    [TestMethod]
    public void AFlagWithAllSixRoadsStartsNoSearch()
    {
        var flags = new FlagTable();
        var network = new RoadNetwork();
        flags.Add(Start, Start);
        for (var direction = 0; direction < Direction.Count; direction++)
        {
            var other = flags.Add(Start + 1 + direction, Start + 3);
            network.Add(
                new Road
                {
                    FromSlot = 0,
                    FromDirection = direction,
                    ToSlot = other,
                    ToDirection = 0,
                    Directions = [direction],
                    Water = false,
                }
            );
        }

        RoadsOn(OwnedMap(), flags: flags, network: network)
            .ConnectFlag(0, Start, Start, _ => true, _ => true)
            .Should()
            .BeNull();
    }

    [TestMethod]
    public void ALayerOfTheFlagSearchStampsNoMoreThan994Flags()
    {
        // A tree of flags from slot 0 whose layers hold 1, 5, 25, 125, 625, and 1000 flags (the first flag has five roads, a flag of
        // the search six at most, so never all six). The fifth layer is the first to pass 994.
        var size = MapSize.Offered[2];
        var map = GameBench.Flat(size);
        for (var index = 0; index < map.Count; index++)
        {
            map.At(index).Owner = Owner.Player(0);
        }

        var flags = new FlagTable();
        var network = new RoadNetwork();
        flags.Add(0, 0);
        var layer = new List<(int Slot, int Up)> { (0, -1) };
        foreach (var width in new[] { 5, 25, 125, 625, 1000 })
        {
            var next = new List<(int Slot, int Up)>();
            foreach (var (parent, up) in layer)
            {
                foreach (var direction in Enumerable.Range(0, Direction.Count).Where(d => d != up))
                {
                    if (next.Count == width)
                    {
                        break;
                    }

                    var slot = flags.Add(flags.Count % size.Width, flags.Count / size.Width);
                    network.Add(
                        new Road
                        {
                            FromSlot = parent,
                            FromDirection = direction,
                            ToSlot = slot,
                            ToDirection = (direction + 3) % Direction.Count,
                            Directions = [direction],
                            Water = false,
                        }
                    );
                    next.Add((slot, (direction + 3) % Direction.Count));
                }
            }

            layer = next;
        }

        var settings = RoadsOn(map, flags: flags, network: network).ConnectFlag(0, 0, 0, _ => false, _ => false)!;

        settings.Stamped.Should().HaveCount(1 + 5 + 25 + 125 + 625 + 994);
    }
}
