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
        bench.Join(0, East, 1, West, carrier: carrier);

        return (bench, new GoodsTransport(bench.Movement, bench.Flags, bench.Roads, bench.History));
    }

    [TestMethod]
    public void AGoodLaidOnAFlagIsGivenTheCastlesFlagAndThenTheDirectionOfTheRoadToIt()
    {
        var (bench, goods) = Chain();
        goods.LayGood(1, 3, Log);

        goods.Turn(1);

        Assert.AreEqual(0, bench.Flags[1].Places[3].Destination, "the castle's flag is its destination");
        Assert.IsNull(bench.Flags[1].Places[3].Way);

        goods.Turn(1);

        Assert.AreEqual(West, bench.Flags[1].Places[3].Way, "the road toward the castle");
        Assert.AreEqual(3, bench.Flags[1].Side(West).WaitingPlace, "the good waits for that road");
    }

    [TestMethod]
    public void AGoodOnAFlagWhoseRoadHoldsNoCarrierWaitsWithoutADestination()
    {
        var (bench, goods) = Chain(carrier: false);
        goods.LayGood(1, 0, Log);

        goods.Turn(1);

        Assert.IsNull(bench.Flags[1].Places[0].Destination);
        Assert.IsTrue(bench.Flags[1].NeedsGoodsTurn, "the flag is asked again at its next turn");
    }

    // A flag 2 east of flag 1 whose only road holds a carrier, while the road from flag 1 to the castle's flag holds none: the storage
    // search reaches no storage from flag 2, and the road with a carrier is the one a good takes at once (0x464539).
    static (BehaviourBench Bench, GoodsTransport Goods) CutOff()
    {
        var bench = new BehaviourBench();
        bench.Flags.Add(4, 4);
        bench.Flags.Add(6, 4);
        bench.Flags.Add(8, 4);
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

        Assert.IsNull(bench.Flags[2].Places[4].Destination, "no storage is reached");
        Assert.AreEqual(West, bench.Flags[2].Places[4].Way, "the road with a carrier");
        Assert.AreEqual(4, bench.Flags[2].Side(West).WaitingPlace, "the good waits for the free road");
        Assert.IsFalse(bench.Flags[2].NeedsGoodsTurn, "the flag is not asked again");
    }

    [TestMethod]
    public void ASecondGoodOnAFlagCutOffFromTheCastleTakesTheDirectionAndLeavesTheTakenRoadToTheFirst()
    {
        var (bench, goods) = CutOff();
        goods.LayGood(2, 4, Ninth);
        goods.LayGood(2, 1, Ninth);

        goods.Turn(2);

        // The places are visited from the last to the first: the good at place 4 takes the road first.
        Assert.AreEqual(4, bench.Flags[2].Side(West).WaitingPlace);
        Assert.AreEqual(West, bench.Flags[2].Places[1].Way, "the second good takes the direction");
        Assert.IsNull(bench.Flags[2].Places[1].Destination);
    }

    // Flag 2 of a chain cut off from the castle's flag, with a road that holds a carrier to the west (flag 1) and to the east (flag 3).
    static (BehaviourBench Bench, GoodsTransport Goods) CutOffBetweenTwoRoads(GoodClass?[]? goodClasses = null)
    {
        var bench = new BehaviourBench(MadeProgram.MadeTables(goodClasses: goodClasses));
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

        Assert.AreEqual(
            West,
            bench.Flags[2].Places[4].Way,
            "place 0 holds no direction: the register's low bits are 7, which the choice reads as 3 (0x464561)"
        );
    }

    [TestMethod]
    public void AGoodOfNoClassOnACutOffFlagStartsFromTheDirectionOfTheGoodOnTheFirstPlace()
    {
        var (bench, goods) = CutOffBetweenTwoRoads();
        goods.LayGood(2, 0, Log, way: East);
        goods.LayGood(2, 4, Ninth);

        goods.Turn(2);

        Assert.AreEqual(
            East,
            bench.Flags[2].Places[4].Way,
            "the count of the load leaves the first place's direction, east"
        );
    }

    [TestMethod]
    public void AGoodOfNoClassAfterAnotherTookARoadTriesTheEastRoadFirst()
    {
        var (bench, goods) = CutOffBetweenTwoRoads();
        goods.LayGood(2, 4, Ninth);
        goods.LayGood(2, 1, Ninth);

        goods.Turn(2);

        Assert.AreEqual(West, bench.Flags[2].Places[4].Way, "the empty first place starts the first choice at west");
        Assert.AreEqual(East, bench.Flags[2].Places[1].Way, "a chosen road leaves 0, east");
    }

    [TestMethod]
    public void AGoodWithAClassOnACutOffFlagTriesTheEastRoadFirst()
    {
        var classes = new GoodClass?[TestCatalog.Names.Length + 1];
        classes[TestCatalog.CodeOf(Log)] = new GoodClass { Class = 5, Word = RequestWord.Second };
        var (bench, goods) = CutOffBetweenTwoRoads(classes);
        goods.LayGood(2, 4, Log);

        goods.Turn(2);

        Assert.AreEqual(
            East,
            bench.Flags[2].Places[4].Way,
            "the request search that found nothing leaves the low bits at 0"
        );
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

        Assert.AreEqual(asking, bench.Flags[2].Places[5].Destination, "the log is sent to the flag that asks for it");
        Assert.AreEqual(
            expected,
            bench.Flags[2].Places[1].Way,
            "the found request leaves the flag's number, the slot plus one (0x4649e0)"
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
        Assert.AreEqual(6, bench.Flags[1].Side(West).WaitingPlace, "the log waits for the road");
        goods.LayGood(1, 2, Ninth, destination: 0);

        goods.Turn(1);

        Assert.AreEqual(
            2,
            bench.Flags[1].Side(West).WaitingPlace,
            "the ninth good has the higher rank and takes the place"
        );
        Assert.AreEqual(West, bench.Flags[1].Places[6].Way, "the log keeps its direction and waits");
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

        Assert.AreEqual(6, bench.Flags[1].Side(West).WaitingPlace);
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
        var catalog = new ContentCatalog(goodsOfCatalog, TestCatalog.Buildings(), TestCatalog.Jobs());
        var bench = new BehaviourBench(MadeProgram.MadeTables(catalog: catalog));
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
    [DataRow(true, 5, DisplayName = "the arriving grain keeps the road")]
    [DataRow(false, 6, DisplayName = "the waiting bread keeps the road")]
    public void AGoodOfNoClassAfterAPushOutStartsFromTheArrivingGoodsResidue(bool grainFirst, int waitsForEast)
    {
        var (bench, goods) = CutOffWithResidues(grainFirst);
        goods.LayGood(2, 6, Bread, destination: 3);
        goods.Turn(2);
        Assert.AreEqual(6, bench.Flags[2].Side(East).WaitingPlace, "the bread waits for the road east");
        goods.LayGood(2, 5, Grain, destination: 3);
        goods.LayGood(2, 1, Ninth);

        goods.Turn(2);

        Assert.AreEqual(
            waitsForEast,
            bench.Flags[2].Side(East).WaitingPlace,
            "the good of the higher priority waits for the road"
        );
        Assert.AreEqual(
            West,
            bench.Flags[2].Places[1].Way,
            "the grain's residue 4 reaches west; 0 and the bread's 6 would reach east (0x46505a)"
        );
    }

    [TestMethod]
    public void AGoodForAFlagNoRoadReachesGivesUpItsDestination()
    {
        var (bench, goods) = Chain();
        bench.Flags.Add(10, 10);
        goods.LayGood(1, 0, Log, destination: 2);

        goods.Turn(1);

        Assert.IsNull(bench.Flags[1].Places[0].Destination);
    }

    [TestMethod]
    public void ALayoutPutOfAGoodRefusesANodeWithoutAFlagAndAPlaceThatHoldsAGood()
    {
        var (bench, goods) = Chain();

        Assert.IsNotNull(goods.PlaceGood(9, 9, 0, Log), "no flag stands on the node");
        Assert.IsNull(goods.PlaceGood(6, 4, 0, Log));
        Assert.AreEqual(Log, bench.Flags[1].Places[0].Good);
        Assert.IsNotNull(goods.PlaceGood(6, 4, 0, Ninth), "the place holds a good already");
    }
}
