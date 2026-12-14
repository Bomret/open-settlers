using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// Tests of the game's own split of a road by a flag (docs/rules/roads.md#a-flag-on-a-road) on made-up tables (no install). The
// values the original gives are in RoadSplitTests. The map of the seed 1234,5678,9ABC has its castle at 15,5 with its flag at
// 16,6 (slot 0); a flag at 20,6 (slot 1) ends the road east of it, and the flag that splits the road goes to 18,6 (slot 2).
[TestClass]
public sealed class RoadSplitGameTests
{
    static Game Started(int castleX, int castleY, int endX, int endY, params int[] road) =>
        Started(null, castleX, castleY, endX, endY, road);

    // The road from the castle's flag to the flag at the end; beforeRoad changes the map after the flags stand and before the road.
    static Game Started(Action<Map>? beforeRoad, int castleX, int castleY, int endX, int endY, params int[] road)
    {
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x9ABC,
            },
            MapSize.Offered[0]
        );
        var game = GameFactory.Create(MadeProgram.RemovalTables(), map);
        Apply(game, CommandKind.PlaceCastle, castleX, castleY);
        Apply(game, CommandKind.PlaceFlag, endX, endY);
        beforeRoad?.Invoke(map);
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = (castleX + 1) & (map.Size.Width - 1),
                Y = (castleY + 1) & (map.Size.Height - 1),
                Directions = road,
            }
        );
        game.Tick();
        game.Network.Roads.Count.Should().Be(1, because: "the road is built");

        return game;
    }

    static Game EastRoad() => Started(15, 5, 20, 6, 0, 0, 0, 0);

    static void Apply(Game game, int kind, int x, int y)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = kind,
                X = x,
                Y = y,
            }
        );
        game.Tick();
    }

    static void Run(Game game, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            game.Tick();
        }
    }

    static int[] Path(Game game) =>
        [.. game.Network.Roads.OrderBy(road => road.FromSlot).SelectMany(road => road.Directions)];

    [TestMethod]
    public void AFlagOnARoadGivesTwoRoadsThatMeetAtItAndFollowTheOldPath()
    {
        var game = EastRoad();

        Apply(game, CommandKind.PlaceFlag, 18, 6);

        game.Network.Roads.Count.Should().Be(2);
        Show(game.Network.Roads.Single(road => road.FromSlot == 0))
            .Should()
            .Be("0.0>2.3 00 False", because: "castle half");
        Show(game.Network.Roads.Single(road => road.FromSlot == 2))
            .Should()
            .Be("2.0>1.3 00 False", because: "far half");
        Path(game).Should().Equal([0, 0, 0, 0]);
    }

    [TestMethod]
    public void TheTablesAtTheThreeFlagsNameEachOtherAndHoldTheLengthOfTheirHalf()
    {
        var game = EastRoad();

        Apply(game, CommandKind.PlaceFlag, 18, 6);

        // The direction byte holds the direction the road leaves the far end by in bits 3 to 5; the road byte the length class.
        game.Flags[0]
            .Side(0)
            .FarDirection.Should()
            .Be(new Direction { Value = 3 }, because: "castle flag to the new flag");
        game.Flags[2]
            .Side(3)
            .FarDirection.Should()
            .Be(new Direction { Value = 0 }, because: "new flag to the castle flag");
        game.Flags[2]
            .Side(0)
            .FarDirection.Should()
            .Be(new Direction { Value = 3 }, because: "new flag to the far flag");
        game.Flags[1]
            .Side(3)
            .FarDirection.Should()
            .Be(new Direction { Value = 0 }, because: "far flag to the new flag");
        game.Flags[2]
            .Side(0)
            .Length.Should()
            .Be(new LengthClass { Value = 0 }, because: "a half of 2 steps is class 0");
    }

    [TestMethod]
    public void ARoadAcrossTheMapEdgeSplitsAtANodeOnTheOtherSide()
    {
        // The castle at 1,8 has its flag at 2,9; the road runs west over the edge to 30,9, and the flag goes on 0,9.
        var game = Started(1, 8, 30, 9, 3, 3, 3, 3);

        Apply(game, CommandKind.PlaceFlag, 0, 9);

        game.Network.Roads.Count.Should().Be(2);
        Show(game.Network.Roads.Single(road => road.FromSlot == 0)).Should().Be("0.3>2.0 33 False");
        Show(game.Network.Roads.Single(road => road.FromSlot == 2)).Should().Be("2.3>1.0 33 False");
    }

    // The triangles beside the steps from 16,6 to 20,6 are water (the lower triangle of a node and the upper of its north node,
    // nibbles below 4); the other triangles around the nodes stay land, so a flag is allowed on the road.
    static Game WaterRoad() =>
        Started(
            map =>
            {
                for (var x = 16; x < 20; x++)
                {
                    map.At(x, 6).Lower = new Terrain { Code = map.At(x, 6).Lower.Code & 3 };
                    map.At(x, 5).Upper = new Terrain { Code = map.At(x, 5).Upper.Code & 3 };
                }
            },
            15,
            5,
            20,
            6,
            0,
            0,
            0,
            0
        );

    static string Show(Road road) =>
        $"{road.FromSlot}.{road.FromDirection}>{road.ToSlot}.{road.ToDirection} {string.Concat(road.Directions)} {road.Water}";

    // A road as its two ends and its path, read from the lower slot: the joined road may start at either end.
    static string Describe(Road road) =>
        road.FromSlot <= road.ToSlot
            ? $"{road.FromSlot}.{road.FromDirection}>{road.ToSlot}.{road.ToDirection} {string.Concat(road.Directions)} {road.Water}"
            : $"{road.ToSlot}.{road.ToDirection}>{road.FromSlot}.{road.FromDirection} {string.Concat(road.Directions.Reverse().Select(step => (step + 3) % 6))} {road.Water}";

    [TestMethod]
    public void AWaterRoadSplitsIntoTwoWaterRoads()
    {
        var game = WaterRoad();
        game.Network.Roads.Single().Water.Should().BeTrue(because: "the road is a water road");

        Apply(game, CommandKind.PlaceFlag, 18, 6);

        game.Network.Roads.Count.Should().Be(2);
        game.Network.Roads.All(road => road.Water).Should().BeTrue();
    }

    [TestMethod]
    public void RemovingTheFlagThatSplitARoadJoinsTheHalvesIntoOneRoadWithTheOldPath()
    {
        var game = EastRoad();
        var before = game.Network.Roads.Single();
        var bytes = (FlagEncoder.RoadByte(game.Flags[0].Side(0)), FlagEncoder.RoadByte(game.Flags[1].Side(3)));
        Apply(game, CommandKind.PlaceFlag, 18, 6);

        Apply(game, CommandKind.RemoveFlag, 18, 6);

        Describe(game.Network.Roads.Single()).Should().Be(Describe(before));
        ((FlagEncoder.RoadByte(game.Flags[0].Side(0)), FlagEncoder.RoadByte(game.Flags[1].Side(3)))).Should().Be(bytes);
    }

    // Two water roads joining into a water road is in the class of the same name in src/Application.Tests: the original's click
    // refuses a flag between water roads, so the join is reached through the take-down itself, which is internal to the application.

    [TestMethod]
    public void AFlagBesideAFlagOnTheRoadIsRefusedAndTheRoadStaysAsItWas()
    {
        var game = EastRoad();
        var digest = game.Digest();

        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 17,
                Y = 6,
            }
        );
        game.ApplyCommands();

        game.Digest().Should().Be(digest);
        game.Network.Roads.Count.Should().Be(1);
    }

    // The road node 18,6 holds one road direction only: the split it asks for fails naming the node before the flag is put down.
    [TestMethod]
    public void AFlagOnARoadNodeWithoutTwoRoadDirectionsFailsNamingTheNodeAndPutsNoFlagDown()
    {
        var game = EastRoad();
        var node = game.Map.Index(18, 6);
        game.Map.At(node).Roads = new RoadSet { Bits = 0b0000_0001 };
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 18,
                Y = 6,
            }
        );
        var digest = game.Digest();

        var failure = FluentActions
            .Invoking(game.ApplyCommands)
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which;

        failure.Message.Should().Contain(node.ToString(System.Globalization.CultureInfo.InvariantCulture));
        game.Digest().Should().Be(digest, because: "no flag and no event is left behind");
    }

    [TestMethod]
    public void TheHalfWithoutACarrierAsksForOneAndTheOldCarrierKeepsItsHalf()
    {
        var game = EastRoad();
        Run(game, 600);
        game.Flags[0].Side(0).Carriers.Should().Be(1, because: "the road holds its carrier");
        Apply(game, CommandKind.PlaceFlag, 18, 6);
        (game.Flags[2].Side(3).Carriers + game.Flags[2].Side(0).Carriers)
            .Should()
            .Be(1, because: "one half holds the carrier");

        Run(game, 600);

        game.Flags[2].Side(0).Carriers.Should().Be(1, because: "the far half has a carrier");
        game.Flags[2].Side(3).Carriers.Should().Be(1, because: "the castle half has a carrier");
        game.Settlers.Count(settler => settler is { Job: Carrier, Activity: WalksRoad or WaitsAtFlag })
            .Should()
            .Be(2, because: "two carriers work the two roads");
    }

    [TestMethod]
    public void ACarrierThatCarriesAGoodWhenTheRoadSplitsStillCarriesIt()
    {
        var game = EastRoad();
        game.LayGood(0, 0, Good.Log, destination: 1);
        for (
            var tick = 0;
            tick < 3000 && !game.Settlers.Any(settler => settler is { Activity: WalksRoad { Load.Good.Name: "log" } });
            tick++
        )
        {
            game.Tick();
        }

        game.Settlers.Any(settler => settler is { Activity: WalksRoad { Load.Good.Name: "log" } })
            .Should()
            .BeTrue(because: "the carrier carries the good");
        var total = game.Map.Resource1Total;
        Apply(game, CommandKind.PlaceFlag, 18, 6);

        game.Settlers.Count(settler => settler is { Activity: WalksRoad { Load.Good.Name: "log" } })
            .Should()
            .Be(1, because: "still carried once");
        game.Map.Resource1Total.Should().Be(total);
    }

    [TestMethod]
    public void TheSplitRecordsItsEventsWithTheCauseOfTheFlagAndNamesTheNewCarrier()
    {
        var game = EastRoad();
        Run(game, 600);
        Apply(game, CommandKind.PlaceFlag, 18, 6);
        var cause = Cause.Placed(game.History.FlagId(2));

        Run(game, 600);

        var split = game.History.EventsOf(game.History.FlagId(2)).Single(e => e.Type == EventType.SplitRoads);
        split.Cause.Should().Be(cause);
        split
            .Other.Should()
            .Be(
                $"{game.History.FlagId(1)} {game.History.FlagId(0)}",
                because: "the far flags, the lower direction first"
            );
        game.History.EventsOf(game.History.FlagId(1))
            .Any(e => e.Type == EventType.SplitRoads && e.Other == game.History.FlagId(2).ToString())
            .Should()
            .BeTrue();
        var requested = game
            .History.Events.All.Where(e =>
                e.Type == EventType.CarrierRequested && e.Thing.Kind == ThingId.SettlerKind && e.Tick > split.Tick
            )
            .ToList();
        requested.Count.Should().Be(1, because: "one carrier is asked for the half without one");
        requested[0].Cause.Should().Be(cause);
    }

    // The hut at 17,5 has its flag on the road node 18,6 (node state 6).
    [TestMethod]
    public void AHutWhoseFlagLandsOnARoadIsPlacedAndItsFlagSplitsTheRoad()
    {
        var game = EastRoad();

        Huts.PlaceAndTick(game, 17, 5);

        game.Buildings.Count(building => !building.IsFree).Should().Be(2, because: "the castle and the hut");
        game.Flags.Count.Should().Be(3);
        Show(game.Network.Roads.Single(road => road.FromSlot == 0)).Should().Be("0.0>2.3 00 False");
        Show(game.Network.Roads.Single(road => road.FromSlot == 2)).Should().Be("2.0>1.3 00 False");
        game.Buildings[1].Flag.Should().Be(2, because: "the hut is tied to the flag that split the road");
        var split = game.History.EventsOf(game.History.FlagId(2)).Single(e => e.Type == EventType.SplitRoads);
        split.Cause.Should().Be(Cause.Placed(game.History.FlagId(2)));
    }

    [TestMethod]
    public void AHutOnARoadSplitsItAsTheFlagButtonDoesAndSetsItsMarkAfterTheSplit()
    {
        var byButton = EastRoad();
        Apply(byButton, CommandKind.PlaceFlag, 18, 6);
        var byHut = EastRoad();

        Huts.PlaceAndTick(byHut, 17, 5);

        Describe(byHut.Network.Roads[0]).Should().Be(Describe(byButton.Network.Roads[0]));
        Describe(byHut.Network.Roads[1]).Should().Be(Describe(byButton.Network.Roads[1]));
        var roads = byHut.Map.At(18, 6).Roads;
        roads.Has(4).Should().BeTrue(because: "the hut's mark at its flag");
        roads.Without(4).Should().Be(RoadSet.Of(0).With(3), because: "the road bits of the two halves");
    }

    [TestMethod]
    public void AHutWhereTheFlagMayNotStandIsRefusedAndNothingChanges()
    {
        var game = EastRoad();
        var digest = game.Digest();

        // The flag node 17,6 is beside the castle's flag at 16,6.
        Huts.Place(game, 16, 5).Should().BeFalse();

        game.Digest().Should().Be(digest);
        game.Network.Roads.Count.Should().Be(1);
    }

    // The hut's flag node 18,6 holds a road (node state 6), but the hut's own node 17,5 is a site for a flag only (site 1).
    [TestMethod]
    public void AHutOnARoadNodeWhoseSiteIsTooSmallIsRefusedAndNothingChanges()
    {
        var game = EastRoad();
        game.Map.At(17, 5).Upper = new Terrain { Code = 0 };
        game.Map.At(17, 5).Lower = new Terrain { Code = 0 };
        var site = BuildSite.Evaluate(MadeProgram.Made(), game.Map, 17, 5, 0, hasCastle: true);
        (site.Node, site.Site)
            .Should()
            .Be(
                (NodeStanding.RoadSouthEast, SiteClass.Flag),
                because: "a road on the flag node, a site for a flag only"
            );
        var digest = game.Digest();

        Huts.Place(game, 17, 5).Should().BeFalse();

        game.Digest().Should().Be(digest);
        game.Network.Roads.Count.Should().Be(1);
        game.Flags.Count.Should().Be(2);
    }

    // The hut at 17,5 has its flag on the road node 18,6, which holds one road direction only.
    [TestMethod]
    public void AHutWhoseFlagLandsOnARoadNodeWithoutTwoRoadDirectionsFailsNamingTheNodeAndChangesNothing()
    {
        var game = EastRoad();
        var node = game.Map.Index(18, 6);
        game.Map.At(node).Roads = new RoadSet { Bits = 0b0000_0001 };
        var digest = game.Digest();

        var failure = FluentActions
            .Invoking(() => Huts.Place(game, 17, 5))
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which;

        failure.Message.Should().Contain(node.ToString(System.Globalization.CultureInfo.InvariantCulture));
        game.Digest().Should().Be(digest, because: "no flag, no building, and no event is left behind");
    }

    [TestMethod]
    public void TheMarkOfAHutAtItsFlagIsNoRoadForALaterRoadAtThatFlag()
    {
        var game = EastRoad();
        Huts.PlaceAndTick(game, 17, 5);
        Apply(game, CommandKind.PlaceFlag, 18, 8);

        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = 18,
                Y = 6,
                Directions = [2, 2],
            }
        );
        game.Tick();

        game.Network.Roads.Count.Should()
            .Be(3, because: "a road leaves the hut's flag along a direction the mark does not take");
        game.Map.At(18, 6).Roads.Has(4).Should().BeTrue(because: "the mark stays");
    }

    [TestMethod]
    public void RemovingTheHutAndThenItsFlagJoinsTheRoadBackIntoOne()
    {
        var game = EastRoad();
        var before = game.Network.Roads.Single();
        Huts.PlaceAndTick(game, 17, 5);
        Apply(game, CommandKind.RemoveBuilding, 17, 5);

        Apply(game, CommandKind.RemoveFlag, 18, 6);

        Describe(game.Network.Roads.Single()).Should().Be(Describe(before));
    }

    // The mark of a standing hut at its flag is in the class of the same name in src/Application.Tests: the click refuses the flag
    // while the hut stands (ClickClass), so the join is reached through the take-down itself, which is internal to the application.

    [TestMethod]
    public void BothHalvesOfARoadSplitByAHutHoldACarrier()
    {
        var game = EastRoad();
        Run(game, 600);
        Huts.PlaceAndTick(game, 17, 5);

        Run(game, 900);

        game.Flags[2].Side(0).Carriers.Should().Be(1, because: "the far half has a carrier");
        game.Flags[2].Side(3).Carriers.Should().Be(1, because: "the castle half has a carrier");
    }

    [TestMethod]
    public void ReplayingTheSameCommandsGivesTheSameState()
    {
        Game Play()
        {
            var game = EastRoad();
            Run(game, 300);
            Apply(game, CommandKind.PlaceFlag, 18, 6);
            Run(game, 300);

            return game;
        }

        Play().Digest().Should().Be(Play().Digest());
    }
}
