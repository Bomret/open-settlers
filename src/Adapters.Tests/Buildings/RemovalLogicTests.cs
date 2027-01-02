using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;

namespace OpenSettlers.Tests.Buildings;

// Tests of the game's own removal logic, on made-up tables (no install): every object class is 0 except that of the flag, code
// 1, which is 3, and that of the hut, code 2, which is 4; every step takes 100 clock units, the doors have one speed, a road of
// any length class holds up to `capacity` carriers, and the log counts against byte 9 of a building's fill. The values the
// original gives are in RemovalTests. The map of the seed 1234,5678,9ABC has its castle at 15,5 with its flag at 16,6 (slot 0);
// the flags at 18,6 (slot 1), 19,4 (slot 2), and 17,3 (slot 3) stand on it, with the roads 16,6 to 18,6, 18,6 to 19,4, and 17,3 to
// 19,4, and a hut stands north-west of the flag at 17,3 (16,2).
[TestClass]
public sealed class RemovalLogicTests
{
    static Game World(byte capacity = 8, bool hut = true, byte[]? transportPriorities = null)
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
        for (var index = 0; index < map.Count; index++)
        {
            // No tree stands anywhere, so the worker waits in its hut.
            if (map.At(index).Object.Kind == MapObjectKind.Tree)
            {
                map.At(index).Object = MapObject.None;
            }
        }

        var game = GameFactory.Create(MadeProgram.RemovalTables(capacity, transportPriorities), map);
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 15,
                Y = 5,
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

        Build(game, 16, 6, 0, 0);
        Build(game, 18, 6, 5, 5, 0);
        Build(game, 17, 3, 0, 1);
        if (hut)
        {
            Huts.PlaceAndTick(game, 16, 2);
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

    static bool Applied(Game game, int kind, int x, int y)
    {
        var digest = game.Digest();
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
        game.ApplyCommands();

        return digest != game.Digest();
    }

    // The weight counter +0x116 (docs/rules/computer-executor.md, "The weight counter"): the castle's placement adds 20 (0x442704) and the
    // take-down of a finished building takes the weight of its type off (0x4617fd; the woodcutter's hut weighs 2).
    [TestMethod]
    public void TheCastlesPlacementAdds20ToTheWeightCounterAndAFinishedBuildingsTakeDownTakesItsWeightOff()
    {
        var game = World();
        game.Players.Weight[0].Should().Be(20u);

        Applied(game, CommandKind.RemoveBuilding, 16, 2).Should().BeTrue();

        game.Players.Weight[0].Should().Be(18u);
    }

    [TestMethod]
    public void AWeightCounterThatHasReachedFFFF0000IsSentBackToZeroByTheSettlerSupply()
    {
        var map = new Map(MapSize.Offered[0]);
        var game = GameFactory.Create(MadeProgram.MadeTables(), map, settlerSupply: true);
        game.Players.Weight[2] = 0xfffeffff;
        game.Players.Weight[3] = 0xffff0000;

        Run(game, 1);

        game.Players.Weight[2].Should().Be(0xfffeffffu, because: "below the limit");
        game.Players.Weight[3].Should().Be(0u);
    }

    [TestMethod]
    public void AFlagTakenDownLeavesItsSlotToTheNextFlagPlaced()
    {
        var game = World(hut: false);
        Applied(game, CommandKind.PlaceFlag, 13, 4).Should().BeTrue(because: "a flag with no road");
        game.Flags.Count.Should().Be(5);
        Applied(game, CommandKind.PlaceFlag, 13, 7).Should().BeTrue();
        Applied(game, CommandKind.RemoveFlag, 13, 4).Should().BeTrue();
        game.Flags[4].IsFree.Should().BeTrue(because: "the slot is free");
        game.Flags.Count.Should().Be(6, because: "a slot that is not the last leaves the count");
        game.Map.At(13, 4).Link.Should().BeNull(because: "the node holds no link");
        game.Map.At(13, 4).Object.Exists.Should().BeFalse(because: "or object");
        game.Map.At(13, 4).FlagMark.Should().BeFalse(because: "or flag mark");

        Applied(game, CommandKind.PlaceFlag, 13, 4).Should().BeTrue();
        (((int, int))((game.Flags[4].X, game.Flags[4].Y)))
            .Should()
            .Be((13, 4), because: "the next flag takes the free slot");
        Applied(game, CommandKind.RemoveFlag, 13, 4).Should().BeTrue();
        Applied(game, CommandKind.RemoveFlag, 13, 7).Should().BeTrue();
        game.Flags.Count.Should().Be(4, because: "the count falls past the free slots at its end");
    }

    [TestMethod]
    public void TheClickOnAFlagWithABuildingOrOneRoadOrOnTheCastleIsRefused()
    {
        var game = World();
        Applied(game, CommandKind.RemoveFlag, 17, 3).Should().BeFalse(because: "a flag with a hut and a road");
        Applied(game, CommandKind.RemoveFlag, 16, 6).Should().BeFalse(because: "the castle's flag");
        Applied(game, CommandKind.RemoveBuilding, 15, 5).Should().BeFalse(because: "the castle");
        Applied(game, CommandKind.RemoveRoad, 16, 6).Should().BeFalse(because: "a flag is no node of a road");
        Applied(game, CommandKind.RemoveFlag, 1, 1).Should().BeFalse(because: "a node the player does not own");
        game.RemovalCommandAt(16, 6).Should().BeNull();
        game.RemovalCommandAt(18, 6).Should().Be(CommandKind.RemoveFlag);
        game.RemovalCommandAt(16, 2).Should().Be(CommandKind.RemoveBuilding);
        game.RemovalCommandAt(17, 6).Should().Be(CommandKind.RemoveRoad);
    }

    [TestMethod]
    public void ARoadTakenDownLosesItsBitsAndItsFlagsLoseTheRoad()
    {
        var game = World();
        Applied(game, CommandKind.RemoveRoad, 17, 6).Should().BeTrue();

        game.Network.Roads.Count.Should().Be(2);
        game.Map.At(17, 6).Roads.IsEmpty.Should().BeTrue(because: "the node of the road is bare");
        game.Map.At(16, 6).Roads.Has(0).Should().BeFalse(because: "the castle's flag holds no east road");
        game.Map.At(18, 6).Roads.Has(3).Should().BeFalse(because: "nor the flag at the other end a west road");
        game.RemovalCommandAt(16, 6).Should().BeNull(because: "the castle's flag is still refused");
    }

    // The node 17,6 is a node of the road between the castle's flag and the flag at 18,6.
    [TestMethod]
    [DataRow((byte)0)]
    [DataRow((byte)0b0000_0001)]
    [DataRow((byte)0b0100_0001)]
    [DataRow((byte)0b1000_0001)]
    [DataRow((byte)0b1100_0000)]
    public void ASplitAtANodeWithoutTwoRoadDirectionsFailsNamingTheNode(byte bits)
    {
        var rig = new Rig();
        var node = rig.Bench.Map.Index(6, 4);
        rig.Bench.Map.At(node).Roads = new RoadSet { Bits = bits };

        var failure = FluentActions
            .Invoking(() => rig.Removal.SplitRoad(node, 0, Cause.Removal))
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which;

        failure.Message.Should().Contain(node.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [TestMethod]
    [DataRow((byte)0)]
    [DataRow((byte)0b0000_0001)]
    [DataRow((byte)0b0100_0001)]
    [DataRow((byte)0b1100_0000)]
    public void ARoadTakenDownAtANodeWithoutTwoRoadDirectionsIsRefusedAndNothingChanges(byte bits)
    {
        var game = World();
        game.Map.At(17, 6).Roads = new RoadSet { Bits = bits };
        var digest = game.Digest();

        Applied(game, CommandKind.RemoveRoad, 17, 6).Should().BeFalse();
        game.Digest().Should().Be(digest);
    }

    [TestMethod]
    public void AFlagWithTwoRoadsJoinsThemIntoOneRoadOfTheSummedLength()
    {
        var game = World();
        Applied(game, CommandKind.RemoveFlag, 18, 6).Should().BeTrue();

        game.Network.Roads.Count.Should().Be(2);
        var joined = game.Network.Roads.Single(road => road.FromSlot == 0);
        joined.Directions.Count.Should().Be(5, because: "2 steps and 3 steps");
        joined.ToSlot.Should().Be(2, because: "from the castle's flag to the flag at 19,4");
        game.Flags[1].IsFree.Should().BeTrue();
        game.Map.At(18, 6).FlagMark.Should().BeFalse(because: "the flag mark is gone");
        (game.Map.At(18, 6).Roads.Has(3) || game.Map.At(18, 6).Roads.Has(5))
            .Should()
            .BeTrue(because: "the road passes the node");
    }

    // The castle's flag at 16,6 with a road of one step to the flag at 17,7, which has a road of two steps to the flag at 19,7, and a carrier on each.
    static Game WorldWithARoadOfOneStep()
    {
        var game = World(hut: false);
        Applied(game, CommandKind.PlaceFlag, 17, 7).Should().BeTrue(because: "a flag next to the castle's");
        Applied(game, CommandKind.PlaceFlag, 19, 7).Should().BeTrue();
        Build(game, 16, 6, 1);
        Build(game, 17, 7, 0, 0);
        for (var tick = 0; tick < 4000 && game.Flags[4].Side(0).Carriers * game.Flags[4].Side(4).Carriers == 0; tick++)
        {
            game.Tick();
        }

        game.Flags[4].Side(4).Carriers.Should().Be(1, because: "a carrier works the road of one step");
        game.Flags[4].Side(0).Carriers.Should().Be(1, because: "and one the road of two");

        return game;
    }

    // A step out of a flag goes past the check for the flag at the end of the road (0x43b410), so the carrier of a road of one step never waits.
    [TestMethod]
    public void TheCarrierOfARoadOfOneStepWalksToAndFroBetweenItsFlagsWithoutAWait()
    {
        var game = WorldWithARoadOfOneStep();
        var ends = new HashSet<(int X, int Y)>();

        for (var tick = 0; tick < 2000; tick++)
        {
            game.Tick();
            foreach (var carrier in game.Settlers.Where(settler => game.Map.At(settler.X, settler.Y).FlagMark))
            {
                carrier.Activity.Should().NotBeOfType<WaitsAtFlag>();
                if (carrier.Activity is WalksRoad)
                {
                    ends.Add((carrier.X, carrier.Y));
                }
            }
        }

        ends.Should().Contain([(16, 6), (17, 7)]);
    }

    [TestMethod]
    public void AFlagTakenDownAtTheEndOfARoadOfOneStepLeavesACarrierThatFetchesAlongTheJoinedRoad()
    {
        var game = WorldWithARoadOfOneStep();
        Run(game, 2000);

        Applied(game, CommandKind.RemoveFlag, 17, 7).Should().BeTrue();
        // A log for the castle waits at the far end of the joined road.
        game.LayGood(5, 0, Good.Log, destination: 0);
        Run(game, 4000);

        game.Flags[0].Side(1).Carriers.Should().Be(1, because: "the class of a road of three steps holds one carrier");
        game.Flags[5].Places[0].IsEmpty.Should().BeTrue(because: "a carrier took the log along the joined road");
    }

    // **Inferred:** the test runs on this file's made-up tables (Made), and no emulator or debugger run reaches more settlers on
    // a joined road than its length class holds. Open lead in docs/milestones/m3-first-loop.md.
    [TestMethod]
    public void AJoinedRoadHoldsAsManyCarriersAsItsLengthClassAllowsAndTheOthersAreSentAway()
    {
        var game = World(capacity: 1, hut: false);
        for (var tick = 0; tick < 4000 && game.Settlers.Count(settler => settler.Activity is WaitsAtFlag) < 3; tick++)
        {
            game.Tick();
        }

        game.Settlers.Count(settler => settler.Activity is WaitsAtFlag)
            .Should()
            .Be(3, because: "a carrier waits on each of the roads");
        Applied(game, CommandKind.RemoveFlag, 18, 6).Should().BeTrue();

        var states = game
            .Settlers.Where(settler => settler.Job == new Carrier())
            .Select(settler => settler.Activity.Code)
            .Order()
            .ToArray();
        states
            .Should()
            .Equal(
                new[] { 0x42, 0x44, 0x45 },
                because: "the third road's carrier waits on; the joined road keeps one carrier and the other goes home"
            );
        game.Flags[0]
            .Side(0)
            .Carriers.Should()
            .Be(1, because: "the joined road counts one carrier at its end at the castle's flag");
    }

    // The join marks every settler past the length class's number, a carrier that hands a good over included (0x462153), and the
    // handover's second half takes that mark for its own and goes on in state 3 (0x43c4ea): the carrier keeps working the joined
    // road, which counts one carrier fewer than it holds. **Inferred:** made-up tables (Made); no emulator run reaches a join
    // with more settlers than the length class holds.
    [TestMethod]
    public void ACarrierThatHandsAGoodOverWhenItsRoadIsJoinedPastItsLengthClassKeepsWorkingTheRoadUncounted()
    {
        var game = World(capacity: 1, hut: false);
        for (var tick = 0; tick < 4000 && game.Settlers.Count(settler => settler.Activity is WaitsAtFlag) < 3; tick++)
        {
            game.Tick();
        }

        // A log on the flag at 18,6 for the castle: the carrier of the road to the castle's flag takes it there and hands it over.
        game.LayGood(1, 0, Good.Log, destination: 0);
        var deliverer = -1;
        for (var tick = 0; tick < 4000 && deliverer < 0; tick++)
        {
            game.Tick();
            deliverer = Enumerable
                .Range(0, game.Settlers.Count)
                .FirstOrDefault(slot => game.Settlers[slot].Activity is HandsOver { Marked: false }, -1);
        }

        (deliverer > 0).Should().BeTrue(because: "the carrier hands the log over at the castle's flag");
        Applied(game, CommandKind.RemoveFlag, 18, 6).Should().BeTrue();

        var carrier = game.Settlers[deliverer];
        (carrier.Activity is HandsOver { Marked: true, Load: null })
            .Should()
            .BeTrue(because: "the join marks the carrier past the class's number and its log is lost");
        game.Flags[0].Side(0).Carriers.Should().Be(1, because: "the joined road counts the other carrier alone");

        for (var tick = 0; tick < 400 && carrier.Activity is HandsOver; tick++)
        {
            game.Tick();
        }

        (carrier.Activity is WalksRoad { Marked: false } or WaitsAtFlag)
            .Should()
            .BeTrue(
                because: $"the handover takes the mark and the carrier works on along the road, not home ({carrier.Activity.GetType().Name})"
            );
        game.Flags[0].Side(0).Carriers.Should().Be(1, because: "the road still counts one carrier");
        game.History.Events.All.Any(e => e.Type == EventType.CarrierGoesHome)
            .Should()
            .BeFalse(because: "no carrier leaves the road for a storage");
    }

    [TestMethod]
    public void AGoodLostWithAFlagIsCountedAgainstTheBuildingItWasToGoTo()
    {
        var game = World();
        Applied(game, CommandKind.PlaceFlag, 13, 4).Should().BeTrue();
        var lost = game.Flags.Count - 1;
        game.LayGood(lost, 0, Good.Log, destination: 3);
        var hut = game.Buildings[1];
        hut.FillHigh.Should().Be(0);

        Applied(game, CommandKind.RemoveFlag, 13, 4).Should().BeTrue();

        hut.FillHigh.Should().Be(0xff, because: "the byte of the log's kind counts one less (the byte wraps)");
        hut.FillLow.Should().Be(0);
    }

    [TestMethod]
    public void WhenARemovalFreesARoadsWaitingPlaceTheGoodOfTheHighestTransportPriorityForThatRoadWaitsNext()
    {
        var stone = TestCatalog.GoodOf(9);
        var board = TestCatalog.GoodOf(1);
        const int Way = 0;
        // The start stock places every good, so each good holds an entry: the others rank low and lay nowhere.
        var ranks = Enumerable.Range(0, TestCatalog.Names.Length).Select(index => (byte)(20 + index)).ToArray();
        ranks[TestCatalog.CodeOf(Good.Log) - 1] = 5;
        ranks[TestCatalog.CodeOf(stone) - 1] = 9;
        ranks[TestCatalog.CodeOf(board) - 1] = 2;
        var game = World(transportPriorities: ranks);
        game.LayGood(1, 0, board, way: Way);
        game.LayGood(1, 1, Good.Log, way: Way);
        game.LayGood(1, 2, stone, way: Way);
        game.LayGood(1, 5, board, destination: 3, way: Way);
        game.Flags[1].Side(Way).Wait(5);

        Applied(game, CommandKind.RemoveBuilding, 16, 2).Should().BeTrue();

        game.Flags[1].Places[5].Way.Should().BeNull(because: "the good for the hut loses its direction");
        game.Flags[1].Places[5].Good.Should().Be(board);
        game.Flags[1].Side(Way).WaitingPlace.Should().Be(2, because: "the stone waits for the road next");
    }

    [TestMethod]
    public void ABuildingTakenDownBurnsAndThenLeavesItsNodeAndItsSlotFree()
    {
        var game = World();
        var hut = game.Buildings[1];
        var node = game.Map.Index(16, 2);
        Applied(game, CommandKind.RemoveBuilding, 16, 2).Should().BeTrue();

        hut.IsDemolishing.Should().BeTrue();
        ((int)hut.BurnLeft).Should().Be(0x7ff, because: "it burns for 0x7ff clock units");
        game.Map.At(node).Object.Kind.Should().Be(MapObjectKind.Hut, because: "its object stays while it burns");
        game.Map.At(node).Roads.Has(1).Should().BeFalse(because: "its node lost the road to its flag");
        game.Map.At(17, 3).Roads.Has(4).Should().BeFalse(because: "and its flag the road to it");

        Run(game, 400);

        game.Buildings.Count.Should().Be(1, because: "the castle only");
        game.Map.At(node).Object.Exists.Should().BeFalse();
        game.Map.At(node).LakeMark.Should().BeFalse();
        Huts.Place(game, 16, 2).Should().BeTrue(because: "a hut may stand there again");
    }

    // The click class of a building being demolished is 0 (Removal.ClickClass: IsDemolishing refuses class 3), so a second removal
    // of the same building is refused and its burn keeps its start.
    [TestMethod]
    public void ARepeatRemovalOfABuildingAlreadyBeingDemolishedIsRefusedAndChangesNothing()
    {
        var game = World();
        var hut = game.Buildings[1];
        Applied(game, CommandKind.RemoveBuilding, 16, 2).Should().BeTrue();
        Run(game, 5);
        hut.IsDemolishing.Should().BeTrue(because: "the precondition: the hut is still being demolished");
        (hut.BurnLeft > 0).Should().BeTrue();
        game.Buildings[1].Should().BeSameAs(hut);
        var (burnLeft, stamp, digest) = (hut.BurnLeft, hut.Stamp, game.Digest());

        var again = Applied(game, CommandKind.RemoveBuilding, 16, 2);

        (((bool, ushort, ushort, ulong))((again, hut.BurnLeft, hut.Stamp, game.Digest())))
            .Should()
            .Be((false, burnLeft, stamp, digest));
    }

    // Acceptance: a removal changes nothing else. The terrain and the heights, the stock, and the second road with its flags, the
    // same before and after the road next to it is taken down. (The hut is no part of it: its worker may walk the road that goes,
    // and then the hut's status changes, as the original's dismissal of the worker does.)
    [TestMethod]
    public void ARemovalLeavesAnUnrelatedPartOfTheGameAsItWas()
    {
        var game = World(hut: false);
        Run(game, 100);
        string Part() =>
            string.Join(
                ' ',
                Layers.Digest(game.Map, MapLayer.Terrain),
                Layers.Digest(game.Map, MapLayer.Height),
                game.Network.Roads.Single(road => road.FromSlot == 3 && road.ToSlot == 2)
                    .Directions.Sum(step => step.Value),
                string.Concat(
                    Enumerable
                        .Range(2, 2)
                        .Select(flag =>
                            $"{FlagEncoder.Status(game.Flags[flag])}{FlagEncoder.RoadByte(game.Flags[flag].Side(0))}{FlagEncoder.RoadByte(game.Flags[flag].Side(5))}"
                        )
                ),
                string.Concat(game.CastleStock.Stock)
            );
        var before = Part();
        var whole = game.Digest();

        Applied(game, CommandKind.RemoveRoad, 17, 6).Should().BeTrue();

        Part().Should().Be(before);
        game.Digest().Should().NotBe(whole, because: "the digest of the whole game notes the removal");
    }

    [TestMethod]
    public void TheDigestHoldsWhatARemovalChanges()
    {
        var first = World();
        var second = World();
        second.Digest().Should().Be(first.Digest());

        Applied(first, CommandKind.RemoveBuilding, 16, 2).Should().BeTrue();
        second.Digest().Should().NotBe(first.Digest(), because: "a building taken down");
        Run(first, 10);
        Run(second, 10);
        Applied(second, CommandKind.RemoveBuilding, 16, 2).Should().BeTrue();
        Run(first, 2);
        Run(second, 2);
        second
            .Digest()
            .Should()
            .NotBe(first.Digest(), because: "the countdown of the burning building is in the digest");
    }

    // The removal on a bench: a map, flag table, and road network made by hand, with substitute carrier and goods seams, so a
    // test sees what the removal asks of the carriers without a castle or a game.
    const int East = 0;
    const int West = 3;

    sealed class Rig
    {
        public Rig()
        {
            Bench = new BehaviourBench();
            Bench.RaiseAndOwn();
            // Flag 0 and flag 1 at the ends of a road of four steps east, flag 2 on a node of its own.
            PutFlag(4, 4);
            PutFlag(8, 4);
            PutFlag(4, 8);
            Road = Bench.Join(0, East, 1, West, steps: 4, carrier: false);
            for (var x = 4; x <= 8; x++)
            {
                Bench.Map.At(x, 4).Roads = x switch
                {
                    4 => RoadSet.Of(East),
                    8 => RoadSet.Of(West),
                    _ => RoadSet.Of(East).With(West),
                };
            }

            var priorities = Substitute.For<ITransportPriorities>();
            priorities.TransportPriority(Arg.Any<Good>()).Returns(call => TestCatalog.CodeOf(call.Arg<Good>()));
            Removal = new Removal(
                Bench.Movement,
                Bench.Settlers,
                Bench.Buildings,
                Bench.Flags,
                Bench.Roads,
                Bench.History,
                Carriers,
                priorities,
                _ => { },
                _ => true,
                _ => { }
            );
        }

        public BehaviourBench Bench { get; }

        // The carrier behaviour as the removal sees it: the substitute notes what the removal asks of it.
        public IRoadCarriers Carriers { get; } = Substitute.For<IRoadCarriers>();

        public Removal Removal { get; }

        public Road Road { get; }

        void PutFlag(int x, int y)
        {
            var slot = Bench.Flags.Add(x, y);
            ref var node = ref Bench.Map.At(x, y);
            node.Object = MapObject.Flag;
            node.FlagMark = true;
            node.LinkTo(slot);
        }
    }

    [TestMethod]
    public void ARoadTakenDownIsForgottenByTheCarriersAndFreesTheCarrierMarkOfItsFlags()
    {
        var rig = new Rig();
        rig.Bench.Flags[1].Side(West).HoldCarrier();

        rig.Removal.RemoveRoadAt(6, 4).Should().BeTrue();

        rig.Bench.Flags[1].Side(West).HoldsCarrier.Should().BeFalse();
        rig.Carriers.Received(1).ForgetCause(rig.Road);
        rig.Carriers.Received(1).ForgetCause(Arg.Any<Road>());
    }

    [TestMethod]
    public void ARoadSplitByAFlagIsForgottenByTheCarriersAndEachHalfIsAskedForWithTheCommandsCause()
    {
        var rig = new Rig();
        var slot = rig.Bench.Flags.Add(6, 4);
        rig.Bench.Map.At(6, 4).FlagMark = true;
        rig.Bench.Map.At(6, 4).LinkTo(slot);
        var cause = Cause.Razed(rig.Bench.History.FlagId(slot));

        rig.Removal.SplitRoad(rig.Bench.Map.Index(6, 4), slot, cause);

        rig.Carriers.Received(1).ForgetCause(rig.Road);
        rig.Carriers.Received(1).ForgetCause(Arg.Any<Road>());
        // Each half without a carrier is asked for with the command's cause.
        rig.Carriers.Received(2).CarryCause(Arg.Any<Road>(), Arg.Any<Cause>());
    }
}
