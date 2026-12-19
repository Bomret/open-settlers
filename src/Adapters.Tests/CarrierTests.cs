using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// Tests of the game's own carrier logic, on made-up tables (no install): every object class is 0 except that of the flag,
// code 1, which is 3, every step takes 100 clock units, and the doors have one speed. The values the original gives are in
// CarrierWalkTests. The map of the seed 1234,5678,9ABC has its castle at 15,5 with its flag at 16,6; the flags at 18,6
// (slot 1), 19,4 (slot 2), and 17,3 (slot 3) stand on it.
[TestClass]
public sealed class CarrierTests
{
    static RuleTables Made()
    {
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[1] = 3;

        return new RuleTables(
            classes,
            MadeProgram.MadeStartStock(),
            [.. Enumerable.Repeat((ushort)100, RuleTables.StepTimeCount)],
            [.. Enumerable.Repeat((ushort)16, RuleTables.ScanWindowCount)],
            catalog: TestCatalog.WithDoors(),
            noBuildingDoor: 8
        );
    }

    // The castle and the three flags. With castleSettlers the castle holds those settlers after its first.
    static Game World(System.Collections.Generic.IReadOnlyList<Job>? castleSettlers = null)
    {
        var game = GameFactory.Create(
            Made(),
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
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 15,
                Y = 5,
                Settlers = castleSettlers,
            }
        );
        game.Tick();
        foreach (var (x, y) in new[] { (18, 6), (19, 4), (17, 3) })
        {
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.PlaceFlag,
                    X = x,
                    Y = y,
                }
            );
            game.Tick();
        }

        return game;
    }

    static void Build(Game game, int x, int y, params int[] directions)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = x,
                Y = y,
                Directions = directions,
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

    static Settler[] Carriers(Game game) => [.. game.Settlers.Where(settler => settler.Job == new Carrier())];

    [TestMethod]
    public void ARoadAsksTheCastleForACarrierAtItsFlagsTurnAndTheCastleSendsASettlerWithoutAJob()
    {
        var game = World();
        Build(game, 16, 6, 0, 0);
        Run(game, 27);
        Carriers(game).Length.Should().Be(0, because: "the flag's turn has not come");

        game.Tick();

        var carrier = Carriers(game).Single();
        carrier.Activity.Should().BeAssignableTo<Leaving>(because: "the carrier leaves the castle");
        ((Leaving)carrier.Activity)
            .Errand.Should()
            .Be(
                new ToRoad { At = 0, Direction = 0 },
                because: "it takes the road that leaves the castle's flag east, walking to the castle's flag"
            );
        game.Flags[0].Side(0).CarrierOnTheWay.Should().BeTrue(because: "a carrier is on the way: the near end");
        game.Flags[1].Side(3).CarrierOnTheWay.Should().BeTrue(because: "a carrier is on the way: the far end");
    }

    [TestMethod]
    public void ARoadHoldsOneCarrierAndAsksForNoSecond()
    {
        var game = World();
        Build(game, 16, 6, 0, 0);

        Run(game, 600);

        Carriers(game).Length.Should().Be(1);
        game.Flags[0].Side(0).Carriers.Should().Be(1);
        game.Flags[1].Side(3).Carriers.Should().Be(1);
        game.Flags[0]
            .Side(0)
            .CarrierOnTheWay.Should()
            .BeFalse(because: "the carrier is on the road: no carrier is on the way");
    }

    [TestMethod]
    public void TheCarrierWaitsOnTheRoadNextToTheFlagAtItsFarEnd()
    {
        var game = World();
        Build(game, 16, 6, 0, 0);

        Run(game, 600);

        var carrier = Carriers(game).Single();
        var waiting = (WaitsAtFlag)carrier.Activity;
        (((int, int))((carrier.X, carrier.Y)))
            .Should()
            .Be((17, 6), because: "the node of the road next to the flag at 18,6");
        waiting.Flag.Should().Be(1, because: "the flag it waits next to");
        waiting
            .Direction.Should()
            .Be(new Direction { Value = 3 }, because: "the direction in which the road leaves that flag");
        carrier.Frame.Should().Be(0x71, because: "the frame of the idle carrier: 0x6e plus the direction it came by");
    }

    // The carrier next to the flag at 18,6, marked to go by hand in place of a release (the flags keep their counts; BusyRoadTests
    // runs the release itself against the emulator), steps onto the castle's flag, walks to the storage (state 2, mode 0xfe), and
    // goes in: the castle's list names it under job 0.
    [TestMethod]
    public void AReleasedCarrierWalksIntoTheCastleAndTheCastlesListNamesItUnderJob0()
    {
        var game = World();
        Build(game, 16, 6, 0, 0);
        Run(game, 600);
        var slot = Enumerable.Range(0, game.Settlers.Count).Single(s => game.Settlers[s].Job == new Carrier());
        var carrier = game.Settlers[slot];
        carrier.Activity = new WalksRoad
        {
            Load = null,
            Heading = Heading.Facing(new Direction { Value = 0 }),
            Marked = true,
        };
        carrier.Timer = 0;
        var toStorage = false;

        for (var tick = 0; tick < 2000 && game.CastleWaitingSlot(new Carrier()) == 0; tick++)
        {
            game.Tick();
            toStorage |= carrier.Activity is Walks { Errand: ToStorage };
        }

        toStorage.Should().BeTrue(because: "it walks to the storage from the castle's flag");
        carrier.Activity.Should().BeAssignableTo<WaitsInCastle>(because: "it waits in the castle");
        game.CastleWaitingSlot(new Carrier()).Should().Be(slot);
    }

    [TestMethod]
    public void EachOfTwoRoadsBuiltAtTheSameTickGetsItsOwnCarrierInTheOrderOfTheirFlags()
    {
        var game = World();
        Build(game, 16, 6, 0, 0);
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = 18,
                Y = 6,
                Directions = [5, 5, 0],
            }
        );
        game.Tick();

        Run(game, 27);
        var first = Carriers(game).Single();
        ((Leaving)first.Activity)
            .Errand.Flag.Should()
            .Be(0, because: "the first turn is the castle's flag, for the road that leaves it");

        Run(game, 600);

        Carriers(game).Length.Should().Be(2);
        game.Flags[1].Side(5).Carriers.Should().Be(1, because: "the second road holds its carrier as well");
    }

    [TestMethod]
    public void ARoadThatLeadsNowhereNearTheCastleGetsNoCarrierAndTheFlagAsksAgainAfterTheRetryScan()
    {
        var game = World();
        Build(game, 18, 6, 5, 5, 0);

        Run(game, 33);

        Carriers(game).Length.Should().Be(0);
        game.Flags[1]
            .CarrierRequestFailed.Should()
            .BeFalse(because: "the retry scan cleared the mark of the failed request");
    }

    [TestMethod]
    public void ARoadGetsNoCarrierWhereTheCastleHoldsNoSettlerOfJob0Or21()
    {
        // The castle holds no settler without a job and no carrier: its castle command names its settlers without them (a road to
        // ask for a sixth would need flags the map's territory does not offer here).
        var game = World(ConstructionWorld.CastleJobsWithout(new Carrier(), new Jobless()));
        Build(game, 16, 6, 0, 0);

        Run(game, 40);

        Carriers(game).Length.Should().Be(0);
        game.Flags[0].Side(0).Carriers.Should().Be(0, because: "no carrier is on the road");
        game.Flags[0].Side(0).CarrierOnTheWay.Should().BeFalse(because: "no carrier is on the way");
    }

    [TestMethod]
    public void TheCarriersStateGoesIntoTheDigest()
    {
        var a = World();
        var b = World();
        Build(a, 16, 6, 0, 0);
        Build(b, 16, 6, 0, 0);
        Run(a, 40);
        Run(b, 40);
        b.Digest().Should().Be(a.Digest());

        Run(a, 1);
        Run(b, 1);
        a.Enqueue(
            new Command
            {
                Tick = a.TickCount,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = 18,
                Y = 6,
                Directions = [5, 5, 0],
            }
        );
        a.Tick();
        b.Tick();

        b.Digest().Should().NotBe(a.Digest());
    }

    // A storehouse past the castle: its stock and its jobless count are part of the digest (the digest mixes every item of the
    // storage table, not each player's first).
    static ulong DigestWithSecondStorage(int logs, ushort jobless = 0)
    {
        var game = World();
        var item = game.Storages.Allocate(0);
        item.Place(new System.Collections.Generic.Dictionary<Good, int> { [Good.Log] = logs });
        item.JoblessCount = jobless;
        return game.Digest();
    }

    [TestMethod]
    public void AStorehousesStockAndJoblessCountGoIntoTheDigest()
    {
        var baseline = DigestWithSecondStorage(5);

        DigestWithSecondStorage(5).Should().Be(baseline);
        DigestWithSecondStorage(6).Should().NotBe(baseline, because: "the stock differs");
        DigestWithSecondStorage(5, jobless: 2).Should().NotBe(baseline, because: "its jobless count differs");
    }
}
