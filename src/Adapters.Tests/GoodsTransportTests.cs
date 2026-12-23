using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The goods turn of a flag (docs/rules/goods.md) on a flag table made by hand: the castle's flag 0, a flag 1 east of it with a
// road that holds a carrier, and goods laid on the flags, without a castle or a game. The destination and the direction of a good
// come from the flag's turns, and of two goods that wait for the same road the one of the higher transport priority goes first.
[TestClass]
public sealed class GoodsTransportTests
{
    static readonly Good Log = Good.Log;

    // A good of the made-up ranks (the ninth: the program gives it no class, so it goes to storage at once).
    static readonly Good Ninth = TestCatalog.GoodOf(9);
    const int West = 3;
    const int East = 0;

    static (BehaviourBench Bench, GoodsTransport Goods) Chain(byte[]? priorities = null, bool carrier = true)
    {
        var bench = new BehaviourBench(priorities);
        bench.Flags.Add(4, 4);
        bench.Flags.Add(6, 4);
        bench.Flags[0].IsStorage = true;
        bench.Join(0, East, 1, West, carrier: carrier);

        return (bench, new GoodsTransport(bench.Movement, bench.Flags, bench.Roads, bench.History));
    }

    // A chain of four flags, the castle's flag 0 and a storehouse's flag 3 marked as storages (the keeper's mark, 0x44 bit 7), every road holding a carrier.
    static (BehaviourBench Bench, GoodsTransport Goods) TwoStorages()
    {
        var bench = new BehaviourBench();
        for (var column = 0; column < 4; column++)
        {
            bench.Flags.Add(4 + 2 * column, 4);
        }

        bench.Join(0, East, 1, West);
        bench.Join(1, East, 2, West);
        bench.Join(2, East, 3, West);
        bench.Flags[0].IsStorage = true;
        bench.Flags[3].IsStorage = true;

        return (bench, new GoodsTransport(bench.Movement, bench.Flags, bench.Roads, bench.History));
    }

    [TestMethod]
    public void AGoodWithNoRequestGoesToTheNearestStoragesFlagWhicheverStorageThatIs()
    {
        var (bench, goods) = TwoStorages();
        goods.LayGood(2, 0, Log);
        goods.LayGood(1, 0, Log);

        goods.Turn(2);
        goods.Turn(1);

        bench
            .Flags[2]
            .Places[0]
            .Destination.Should()
            .Be(3, because: "the storehouse's flag is one flag away, the castle's two");
        bench
            .Flags[1]
            .Places[0]
            .Destination.Should()
            .Be(0, because: "the castle's flag is one flag away, the storehouse's two");
    }

    [TestMethod]
    public void AGoodOnAStoragesOwnFlagFindsNoStorageAndTakesTheRoadThatHoldsACarrierAtOnce()
    {
        var (bench, goods) = TwoStorages();
        goods.LayGood(3, 0, Log);

        goods.Turn(3);

        bench
            .Flags[3]
            .Places[0]
            .Destination.Should()
            .BeNull(because: "the search answers none at once from a marked flag");
        bench
            .Flags[3]
            .Places[0]
            .Way.Should()
            .Be((Direction?)West, because: "the only road of the flag that holds a carrier");
    }

    [TestMethod]
    public void AStorehouseFlagWithNoKeeperIsNoStorageToTheSearch()
    {
        var (bench, goods) = TwoStorages();
        bench.Flags[3].IsStorage = false;
        goods.LayGood(2, 0, Log);

        goods.Turn(2);

        bench
            .Flags[2]
            .Places[0]
            .Destination.Should()
            .Be(0, because: "only the castle's flag carries the mark, two flags away");
    }

    [TestMethod]
    public void AGoodLaidOnAFlagIsGivenTheCastlesFlagAndThenTheDirectionOfTheRoadToIt()
    {
        var (bench, goods) = Chain();
        goods.LayGood(1, 3, Log);

        goods.Turn(1);

        bench.Flags[1].Places[3].Destination.Should().Be(0, because: "the castle's flag is its destination");
        bench.Flags[1].Places[3].Way.Should().BeNull();

        goods.Turn(1);

        bench.Flags[1].Places[3].Way.Should().Be(((Direction?)West), because: "the road toward the castle");
        bench.Flags[1].Side(West).WaitingPlace.Should().Be(3, because: "the good waits for that road");
    }

    [TestMethod]
    public void AGoodWithNoRequestPassesAStorageThatRefusesGoodsAndGoesToTheNextOne()
    {
        var (bench, goods) = TwoStorages();
        bench.Flags[3].AcceptsGoods = false;
        goods.LayGood(2, 0, Log);

        goods.Turn(2);

        bench
            .Flags[2]
            .Places[0]
            .Destination.Should()
            .Be(0, because: "the nearer storage refuses goods, so the castle's flag two flags away is the one");
    }

    [TestMethod]
    public void AGoodLyingOnTheFlagOfARefusingStorageFindsAnotherStorage()
    {
        var (bench, goods) = TwoStorages();
        bench.Flags[3].AcceptsGoods = false;
        goods.LayGood(3, 0, Log);

        goods.Turn(3);

        bench.Flags[3].Places[0].Destination.Should().Be(0);
    }

    [TestMethod]
    public void AGoodOnAFlagWhoseRoadHoldsNoCarrierWaitsWithoutADestination()
    {
        var (bench, goods) = Chain(carrier: false);
        goods.LayGood(1, 0, Log);

        goods.Turn(1);

        bench.Flags[1].Places[0].Destination.Should().BeNull();
        bench.Flags[1].NeedsGoodsTurn.Should().BeTrue(because: "the flag is asked again at its next turn");
    }

    // A flag 2 east of flag 1 whose only road holds a carrier, while the road from flag 1 to the castle's flag holds none: the storage
    // search reaches no storage from flag 2, and the road with a carrier is the one a good takes at once (0x464539).
    static (BehaviourBench Bench, GoodsTransport Goods) CutOff()
    {
        var bench = new BehaviourBench();
        bench.Flags.Add(4, 4);
        bench.Flags.Add(6, 4);
        bench.Flags.Add(8, 4);
        bench.Flags[0].IsStorage = true;
        bench.Join(0, East, 1, West, carrier: false);
        bench.Join(1, East, 2, West);

        return (bench, new GoodsTransport(bench.Movement, bench.Flags, bench.Roads, bench.History));
    }

    [TestMethod]
    public void AGoodOnAFlagCutOffFromTheCastleTakesTheRoadThatHoldsACarrierAtOnceAndKeepsNoDestination()
    {
        var (bench, goods) = CutOff();
        goods.LayGood(2, 4, Ninth);

        goods.Turn(2);

        bench.Flags[2].Places[4].Destination.Should().BeNull(because: "no storage is reached");
        bench.Flags[2].Places[4].Way.Should().Be(((Direction?)West), because: "the road with a carrier");
        bench.Flags[2].Side(West).WaitingPlace.Should().Be(4, because: "the good waits for the free road");
        bench.Flags[2].NeedsGoodsTurn.Should().BeFalse(because: "the flag is not asked again");
    }

    [TestMethod]
    public void ASecondGoodOnAFlagCutOffFromTheCastleTakesTheDirectionAndLeavesTheTakenRoadToTheFirst()
    {
        var (bench, goods) = CutOff();
        goods.LayGood(2, 4, Ninth);
        goods.LayGood(2, 1, Ninth);

        goods.Turn(2);

        // The places are visited from the last to the first: the good at place 4 takes the road first.
        bench.Flags[2].Side(West).WaitingPlace.Should().Be(4);
        bench.Flags[2].Places[1].Way.Should().Be(((Direction?)West), because: "the second good takes the direction");
        bench.Flags[2].Places[1].Destination.Should().BeNull();
    }

    // Flag 2 of a chain cut off from the castle's flag, with a road that holds a carrier to the west (flag 1) and to the east (flag 3).
    static (BehaviourBench Bench, GoodsTransport Goods) CutOffBetweenTwoRoads(
        GoodClass?[]? goodClasses = null,
        ContentCatalog? catalog = null
    )
    {
        var bench = new BehaviourBench(MadeProgram.MadeTables(goodClasses: goodClasses, catalog: catalog));
        bench.Flags.Add(4, 4);
        bench.Flags.Add(6, 4);
        bench.Flags.Add(8, 4);
        bench.Flags.Add(10, 4);
        bench.Join(0, East, 1, West, carrier: false);
        bench.Join(1, East, 2, West);
        bench.Join(2, East, 3, West);

        return (bench, new GoodsTransport(bench.Movement, bench.Flags, bench.Roads, bench.History));
    }

    [TestMethod]
    public void AGoodOfNoClassOnACutOffFlagWithAnEmptyFirstPlaceTriesTheWestRoadFirst()
    {
        var (bench, goods) = CutOffBetweenTwoRoads();
        goods.LayGood(2, 4, Ninth);

        goods.Turn(2);

        bench
            .Flags[2]
            .Places[4]
            .Way.Should()
            .Be(
                ((Direction?)West),
                because: "place 0 holds no direction: the register's low bits are 7, which the choice reads as 3 (0x464561)"
            );
    }

    [TestMethod]
    public void AGoodOfNoClassOnACutOffFlagStartsFromTheDirectionOfTheGoodOnTheFirstPlace()
    {
        var (bench, goods) = CutOffBetweenTwoRoads();
        goods.LayGood(2, 0, Log, way: East);
        goods.LayGood(2, 4, Ninth);

        goods.Turn(2);

        bench
            .Flags[2]
            .Places[4]
            .Way.Should()
            .Be(((Direction?)East), because: "the count of the load leaves the first place's direction, east");
    }

    [TestMethod]
    public void AGoodOfNoClassAfterAnotherTookARoadTriesTheEastRoadFirst()
    {
        var (bench, goods) = CutOffBetweenTwoRoads();
        goods.LayGood(2, 4, Ninth);
        goods.LayGood(2, 1, Ninth);

        goods.Turn(2);

        bench
            .Flags[2]
            .Places[4]
            .Way.Should()
            .Be(((Direction?)West), because: "the empty first place starts the first choice at west");
        bench.Flags[2].Places[1].Way.Should().Be(((Direction?)East), because: "a chosen road leaves 0, east");
    }

    [TestMethod]
    public void AGoodWithAClassOnACutOffFlagTriesTheEastRoadFirst()
    {
        var classes = new GoodClass?[TestCatalog.Names.Length + 1];
        classes[TestCatalog.CodeOf(Log)] = new GoodClass { Class = 5, Word = RequestWord.Second };
        var (bench, goods) = CutOffBetweenTwoRoads(classes);
        goods.LayGood(2, 4, Log);

        goods.Turn(2);

        bench
            .Flags[2]
            .Places[4]
            .Way.Should()
            .Be(((Direction?)East), because: "the request search that found nothing leaves the low bits at 0");
    }

    // The log's class, whose request a flag down the eastern chain asks for.
    static readonly GoodClass LogClass = new() { Class = 5, Word = RequestWord.Second };

    // The flags of CutOffBetweenTwoRoads, with flag 3 continued east by a chain of flags 4 to 7 over roads that hold a carrier: the
    // request search from flag 2 reaches each of them. The log has a class, the ninth good none.
    static (BehaviourBench Bench, GoodsTransport Goods) CutOffBeforeAChain()
    {
        var classes = new GoodClass?[TestCatalog.Names.Length + 1];
        classes[TestCatalog.CodeOf(Log)] = LogClass;
        var (bench, goods) = CutOffBetweenTwoRoads(classes);
        for (var slot = 4; slot <= 7; slot++)
        {
            bench.Flags.Add(4 + 2 * slot, 4);
            bench.Join(slot - 1, East, slot, West);
        }

        return (bench, goods);
    }

    // The flag at the slot asks for the log's class, ranked above the floor of the search.
    static void AskForTheLog(BehaviourBench bench, int slot)
    {
        bench.Flags[slot].AskFor(LogClass.Word, LogClass);
        bench.Flags[slot].RankRequest(LogClass.Word, 9);
    }

    [TestMethod]
    [DataRow(5, East, DisplayName = "slot 5: number 6 reads as east, the slot alone (5) would give west")]
    [DataRow(6, West, DisplayName = "slot 6: number 7 reads as west, the slot alone (6) and 0 would give east")]
    [DataRow(7, East, DisplayName = "slot 7: number 8 masks to 0, east; the slot alone (7) would give west")]
    public void AGoodOfNoClassAfterAFoundRequestStartsFromTheFoundFlagsNumber(int asking, int expected)
    {
        var (bench, goods) = CutOffBeforeAChain();
        AskForTheLog(bench, asking);
        goods.LayGood(2, 5, Log);
        goods.LayGood(2, 1, Ninth);

        goods.Turn(2);

        bench
            .Flags[2]
            .Places[5]
            .Destination.Should()
            .Be(asking, because: "the log is sent to the flag that asks for it");
        bench
            .Flags[2]
            .Places[1]
            .Way.Should()
            .Be(
                ((Direction?)expected),
                because: "the found request leaves the flag's number, the slot plus one (0x4649e0)"
            );
    }

    [TestMethod]
    public void TheGoodOfTheHigherTransportPriorityTakesTheRoadFromOneThatWaitsForIt()
    {
        var ranks = new byte[TestCatalog.Names.Length];
        ranks[TestCatalog.CodeOf(Log) - 1] = 5;
        ranks[TestCatalog.CodeOf(Ninth) - 1] = 9;
        var (bench, goods) = Chain(ranks);
        goods.LayGood(1, 6, Log, destination: 0);
        goods.Turn(1);
        bench.Flags[1].Side(West).WaitingPlace.Should().Be(6, because: "the log waits for the road");
        goods.LayGood(1, 2, Ninth, destination: 0);

        goods.Turn(1);

        bench
            .Flags[1]
            .Side(West)
            .WaitingPlace.Should()
            .Be(2, because: "the ninth good has the higher rank and takes the place");
        bench.Flags[1].Places[6].Way.Should().Be(((Direction?)West), because: "the log keeps its direction and waits");
    }

    [TestMethod]
    public void AGoodOfALowerTransportPriorityLeavesTheRoadToTheOneThatWaitsForIt()
    {
        var ranks = new byte[TestCatalog.Names.Length];
        ranks[TestCatalog.CodeOf(Log) - 1] = 5;
        ranks[TestCatalog.CodeOf(Ninth) - 1] = 9;
        var (bench, goods) = Chain(ranks);
        goods.LayGood(1, 6, Ninth, destination: 0);
        goods.Turn(1);
        goods.LayGood(1, 2, Log, destination: 0);

        goods.Turn(1);

        bench.Flags[1].Side(West).WaitingPlace.Should().Be(6);
    }

    // The bread waits for the road east, the grain arrives for it, and the ninth good, of no class, takes a road after them.
    static readonly Good Bread = TestCatalog.GoodOf(6);
    static readonly Good Grain = TestCatalog.GoodOf(4);

    // CutOffBetweenTwoRoads with goods that carry the push-out residue of their code's low three bits, as the History Edition
    // gives them: the bread 6 (read as east), the grain 4 (west). The grain outranks the bread where grainFirst holds.
    static (BehaviourBench Bench, GoodsTransport Goods) CutOffWithResidues(bool grainFirst)
    {
        var ranks = Enumerable.Range(1, TestCatalog.Names.Length).Select(code => (byte)code).ToArray();
        if (grainFirst)
        {
            (ranks[TestCatalog.CodeOf(Grain) - 1], ranks[TestCatalog.CodeOf(Bread) - 1]) = (
                ranks[TestCatalog.CodeOf(Bread) - 1],
                ranks[TestCatalog.CodeOf(Grain) - 1]
            );
        }

        var goodsOfCatalog = TestCatalog
            .Of(ranks)
            .Goods.Select(entry =>
                entry.Name == Bread.Name || entry.Name == Grain.Name
                    ? entry with
                    {
                        PushOutResidue = entry.OriginalCode!.Value & 7,
                    }
                    : entry
            );
        return CutOffBetweenTwoRoads(
            catalog: new ContentCatalog(goodsOfCatalog, TestCatalog.Buildings(), TestCatalog.Jobs())
        );
    }

    [TestMethod]
    [DataRow(true, 5, DisplayName = "the arriving grain keeps the road")]
    [DataRow(false, 6, DisplayName = "the waiting bread keeps the road")]
    public void AGoodOfNoClassAfterAPushOutStartsFromTheArrivingGoodsResidue(bool grainFirst, int waitsForEast)
    {
        var (bench, goods) = CutOffWithResidues(grainFirst);
        goods.LayGood(2, 6, Bread, destination: 3);
        goods.Turn(2);
        bench.Flags[2].Side(East).WaitingPlace.Should().Be(6, because: "the bread waits for the road east");
        goods.LayGood(2, 5, Grain, destination: 3);
        goods.LayGood(2, 1, Ninth);

        goods.Turn(2);

        bench
            .Flags[2]
            .Side(East)
            .WaitingPlace.Should()
            .Be(waitsForEast, because: "the good of the higher priority waits for the road");
        bench
            .Flags[2]
            .Places[1]
            .Way.Should()
            .Be(
                ((Direction?)West),
                because: "the grain's residue 4 reaches west; 0 and the bread's 6 would reach east (0x46505a)"
            );
    }

    [TestMethod]
    public void AGoodForAFlagNoRoadReachesGivesUpItsDestination()
    {
        var (bench, goods) = Chain();
        bench.Flags.Add(10, 10);
        goods.LayGood(1, 0, Log, destination: 2);

        goods.Turn(1);

        bench.Flags[1].Places[0].Destination.Should().BeNull();
    }

    [TestMethod]
    public void ALayoutPutOfAGoodRefusesANodeWithoutAFlagAndAPlaceThatHoldsAGood()
    {
        var (bench, goods) = Chain();

        goods.PlaceGood(9, 9, 0, Log).Should().NotBeNull(because: "no flag stands on the node");
        goods.PlaceGood(6, 4, 0, Log).Should().BeNull();
        bench.Flags[1].Places[0].Good.Should().Be(Log);
        goods.PlaceGood(6, 4, 0, Ninth).Should().NotBeNull(because: "the place holds a good already");
    }
}
