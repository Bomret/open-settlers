using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;
using static OpenSettlers.Adapters.Testing.RoadWorld;

namespace OpenSettlers.Tests;

// Tests of the game's own road logic, on a made-up rule table (no install): every object class is 0 except that of the
// flag, code 1, which is 3 as a road's end needs. The values the original gives are in RoadBuildingTests.
[TestClass]
public sealed class RoadsTests
{
    static void Build(Game game, params int[] directions)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = 16,
                Y = 6,
                Directions = directions,
            }
        );
        game.Tick();
    }

    [TestMethod]
    public void ARoadThatEndsOnAFlagIsBuiltBetweenTheTwoFlags()
    {
        var game = TwoFlags();

        Build(game, 0, 0);

        var road = game.Network.Roads.Single();
        road.FromSlot.Should().Be(0);
        road.FromDirection.Should().Be(new Direction { Value = 0 });
        road.ToSlot.Should().Be(1);
        road.ToDirection.Should().Be(new Direction { Value = 3 });
        road.Directions.ToArray().Should().Equal([0, 0]);
        game.Map.At(16, 6).Roads.Has(0).Should().BeTrue();
        game.Map.At(17, 6).Roads.Should().Be(RoadSet.Of(0).With(3));
        game.Map.At(18, 6).Roads.IsOnly(3).Should().BeTrue();
    }

    [TestMethod]
    public void ARoadThatDoesNotEndOnAFlagLeavesNoStateBehind()
    {
        var game = TwoFlags();
        var same = TwoFlags();

        Build(game, 0);
        same.Tick();

        game.RoadPlanner.Check(16, 6, [0]).Should().Be(RoadStatus.Open);
        game.Network.Roads.Count.Should().Be(0);
        game.Digest().Should().Be(same.Digest());
    }

    [TestMethod]
    public void ACancelledRoadLeavesNoStateBehind()
    {
        // The stand-in interface draws a step at a time through RoadPlanner.Check and cancels by sending nothing.
        var game = TwoFlags();
        var same = TwoFlags();

        game.RoadPlanner.Check(16, 6, [0]).Should().Be(RoadStatus.Open);
        game.RoadPlanner.Check(16, 6, [0, 0]).Should().Be(RoadStatus.Complete);
        game.Tick();
        same.Tick();

        game.Digest().Should().Be(same.Digest());
    }

    [TestMethod]
    public void AStepBackTakesTheLastStepBackAndTheRoadStillEndsOnTheFlag()
    {
        var direct = TwoFlags();
        var detour = TwoFlags();

        Build(direct, 0, 0);
        Build(detour, 0, 3, 0, 0);

        detour.Network.Roads.Count.Should().Be(1);
        detour.Network.Roads[0].Directions.ToArray().Should().Equal([.. direct.Network.Roads[0].Directions]);
        TestMaps.Roads(detour.Map).Should().Equal(TestMaps.Roads(direct.Map));
    }

    [TestMethod]
    public void AStepAfterTheRoadReachedAFlagAndAnUnknownDirectionAreRefused()
    {
        var game = TwoFlags();

        game.RoadPlanner.Check(16, 6, [0, 0, 0]).Should().Be(RoadStatus.Refused);
        game.RoadPlanner.Check(16, 6, [6]).Should().Be(RoadStatus.Refused);
        game.RoadPlanner.Check(16, 6, [-1]).Should().Be(RoadStatus.Refused);
    }

    [TestMethod]
    public void ARoadMayNotStartOnANodeWithoutAFlag()
    {
        var game = TwoFlags();

        game.RoadPlanner.Check(17, 6, [0]).Should().Be(RoadStatus.Refused);
        game.RoadPlanner.Check(CastleX, CastleY, [1]).Should().Be(RoadStatus.Refused);
    }

    [TestMethod]
    public void ARoadCannotCrossAnotherRoadOrItself()
    {
        var game = TwoFlags();
        Build(game, 0, 0);

        // The node 17,6 holds the road now: a second road may not step onto it, from the flag or from the side.
        game.RoadPlanner.Check(16, 6, [0]).Should().Be(RoadStatus.Refused);
        game.RoadPlanner.Check(16, 6, [1, 5]).Should().Be(RoadStatus.Refused);
        // Round a loop back onto a node of the road being drawn: south, south, east, north, west is 16,7 again.
        game.RoadPlanner.Check(16, 6, [2, 2, 0, 5, 3]).Should().Be(RoadStatus.Refused);
        game.RoadPlanner.Check(16, 6, [2, 2, 0, 5]).Should().Be(RoadStatus.Open);
    }

    [TestMethod]
    public void ARoadIsRefusedBeforeTheCastleStandsAndForAnotherPlayerAndOutsideTheMap()
    {
        var game = TwoFlags();
        var same = TwoFlags();
        var fresh = GameFactory.Create(
            MadeProgram.FlagClassTables(),
            MapGenerator.Generate(
                MadeProgram.Made(),
                new MapSeed
                {
                    W0 = 0x1234,
                    W1 = 0x5678,
                    W2 = 0x9ABC,
                },
                MapSize.Offered[0]
            )
        );

        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 1,
                Kind = CommandKind.BuildRoad,
                X = 16,
                Y = 6,
                Directions = [0, 0],
            }
        );
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = -1,
                Y = 6,
                Directions = [0, 0],
            }
        );
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = 16,
                Y = 6,
            }
        );
        game.Tick();
        same.Tick();
        fresh.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = 16,
                Y = 6,
                Directions = [0, 0],
            }
        );
        fresh.Tick();
        var freshSame = GameFactory.Create(
            MadeProgram.FlagClassTables(),
            MapGenerator.Generate(
                MadeProgram.Made(),
                new MapSeed
                {
                    W0 = 0x1234,
                    W1 = 0x5678,
                    W2 = 0x9ABC,
                },
                MapSize.Offered[0]
            )
        );
        freshSame.Tick();

        game.Digest().Should().Be(same.Digest());
        fresh.Digest().Should().Be(freshSame.Digest());
    }

    [TestMethod]
    public void TheRoadsAreInTheDigest()
    {
        var built = TwoFlags();
        var none = TwoFlags();

        Build(built, 0, 0);
        none.Tick();

        built.Digest().Should().NotBe(none.Digest());
    }

    [TestMethod]
    public void CommandsOfTheSameRoadAreEqualAndTheOrderOfTheirEnqueueingDoesNotMatter()
    {
        var a = new Command
        {
            Tick = 5,
            Player = 0,
            Kind = CommandKind.BuildRoad,
            X = 16,
            Y = 6,
            Directions = new[] { 0, 0 },
        };
        var b = new Command
        {
            Tick = 5,
            Player = 0,
            Kind = CommandKind.BuildRoad,
            X = 16,
            Y = 6,
            Directions = new[] { 0, 0 },
        };
        var c = new Command
        {
            Tick = 5,
            Player = 0,
            Kind = CommandKind.BuildRoad,
            X = 16,
            Y = 6,
            Directions = new[] { 0, 1 },
        };

        b.Should().Be(a);
        b.GetHashCode().Should().Be(a.GetHashCode());
        c.Should().NotBe(a);
        (a with { Directions = null }).Should().NotBe(a);

        var one = TwoFlags();
        var two = TwoFlags();
        one.Enqueue(a with { Tick = 2 });
        one.Enqueue(c with { Tick = 2 });
        two.Enqueue(c with { Tick = 2 });
        two.Enqueue(b with { Tick = 2 });
        two.Enqueue(a with { Tick = 2 });
        one.Tick();
        one.Tick();
        one.Tick();
        two.Tick();
        two.Tick();
        two.Tick();

        two.Digest().Should().Be(one.Digest());
    }
}
