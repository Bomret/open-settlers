using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The flag's typed state is written as the original's bytes at the edge (ADR 0013): the status byte, the road byte and the
// direction byte of a side, in the values the original's flag item holds.
[TestClass]
public sealed class FlagEncoderTests
{
    [TestMethod]
    public void AFlagWithNothingSetEncodesAsZeros()
    {
        var flag = new Flag(4, 5);

        ((int)FlagEncoder.Status(flag)).Should().Be(0);
        Enumerable.Range(0, 6).All(d => FlagEncoder.RoadByte(flag.Side(d)) == 0).Should().BeTrue();
        Enumerable.Range(0, 6).All(d => FlagEncoder.DirectionByte(flag.Side(d)) == 0).Should().BeTrue();
    }

    [TestMethod]
    public void TheStatusHoldsTheFailedRequestInBit7AndTheRoadsWithACarrierInTheBitOfTheirDirection()
    {
        var flag = new Flag(4, 5);
        flag.RecordCarrierRequest(failed: true);
        flag.Side(0).HoldCarrier();
        flag.Side(5).HoldCarrier();

        ((int)FlagEncoder.Status(flag)).Should().Be(0x80 | 0x01 | 0x20);
    }

    [TestMethod]
    public void TheRoadByteHoldsTheLengthClassInBits4To6TheWayMarkInBit7AndTheCarriersInTheLowNibble()
    {
        var side = new Flag(4, 5).Side(2);
        side.SetLength(new LengthClass { Value = 2 }, carrierOnTheWay: true);
        side.KeepCarriers(3);

        ((int)FlagEncoder.RoadByte(side)).Should().Be(0x20 | 0x80 | 3);
    }

    [TestMethod]
    public void TheDirectionByteHoldsThePlaceOfTheWaitingGoodInBit7AndBits0To2AndTheFarDirectionInBits3To5()
    {
        var waiting = new Flag(4, 5).Side(1);
        waiting.TakeRoad(2);
        waiting.Wait(5);
        var none = new Flag(4, 5).Side(1);
        none.TakeRoad(3);

        ((int)FlagEncoder.DirectionByte(waiting)).Should().Be(0x80 | 5 | 2 << 3);
        ((int)FlagEncoder.DirectionByte(none)).Should().Be(3 << 3);
    }

    [TestMethod]
    public void AFlagsItemsAreItsNodeItsStatusAndItsSixRoadBytesAndAFreeSlotKeepsItsBytes()
    {
        var table = new FlagTable
        {
            { 4, 5 },
            { 6, 7 },
            { 2, 2 },
        };
        table[1].Side(3).KeepCarriers(1);
        table[1].RecordCarrierRequest(failed: true);
        table.Free(1);

        var items = FlagEncoder.Items(table).ToArray();

        items
            .Should()
            .Equal([
                4 * 65536 + 5,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                -65537,
                0x80,
                0,
                0,
                0,
                1,
                0,
                0,
                2 * 65536 + 2,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
            ]);
    }

    [TestMethod]
    public void AGoodWithADirectionEncodesAsTheGoodInBits0To4AndTheDirectionPlusOneInBits5To7()
    {
        var place = new Flag(4, 5).Places[2];
        place.Lay(Good.Log, null, 3);

        FlagEncoder.GoodWord(place, Catalog).Should().Be(7 | 4 << 5);
    }

    [TestMethod]
    public void AGoodWithNoOriginalCodeEncodesAsAWordThatNoOriginalGoodHasAndKeepsTheDirectionBits()
    {
        var place = new Flag(4, 5).Places[2];
        place.Lay(TestCatalog.AiToken, null, 3);

        var word = FlagEncoder.GoodWord(place, Catalog);

        (word >> 5 & 7).Should().Be(4, because: "the direction plus one stays in bits 5 to 7");
        word.Should().BeGreaterThan(0xff, because: "no original good's byte is that large");
        word.Should().Be((long)GoodWords.Of(Catalog, TestCatalog.AiToken) | 4 << 5);
        ((ulong)word & 0x7fffff00)
            .Should()
            .Be(Fnv1a.Of("ai-token") & 0x7fffff00, because: "the word holds the hash of the stable name");
    }

    [TestMethod]
    public void AGoodWithNoOriginalCodeWithNoDirectionEncodesAsItsWordAlone()
    {
        var place = new Flag(4, 5).Places[0];
        place.Lay(TestCatalog.AiToken, null, null);

        FlagEncoder.GoodWord(place, Catalog).Should().Be((long)GoodWords.Of(Catalog, TestCatalog.AiToken));
        (FlagEncoder.GoodWord(place, Catalog) & 0xff).Should().Be(0);
    }

    [TestMethod]
    public void AGoodTheCatalogLacksStopsTheEncodingNamingIt()
    {
        var place = new Flag(4, 5).Places[0];
        place.Lay(new Good { Name = "unobtainium" }, null, null);

        var error = FluentActions
            .Invoking(() => FlagEncoder.GoodWord(place, Catalog))
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which;
        error.Message.Should().Contain("unobtainium");
    }

    static readonly ContentCatalog Catalog = TestCatalog.WithAiToken();

    [TestMethod]
    public void AGoodWithNoDirectionAndAnEmptyPlaceEncodeAsTheCodeAndZero()
    {
        var flag = new Flag(4, 5);
        flag.Places[0].Lay(TestCatalog.GoodOf(9), null, null);

        FlagEncoder.GoodWord(flag.Places[0], Catalog).Should().Be(9);
        FlagEncoder.GoodWord(flag.Places[1], Catalog).Should().Be(0);
    }

    [TestMethod]
    public void ADestinationEncodesAsTheSlotPlusOneAndNoDestinationAsZero()
    {
        var places = new Flag(4, 5).Places;
        places[0].SendTo(0);
        places[1].SendTo(3);

        ((int)FlagEncoder.DestinationWord(places[0])).Should().Be(1);
        ((int)FlagEncoder.DestinationWord(places[1])).Should().Be(4);
        ((int)FlagEncoder.DestinationWord(places[2])).Should().Be(0);
    }

    [TestMethod]
    public void AnEmptyPlaceKeepsTheDestinationOfItsLastGoodInTheEncoding()
    {
        var place = new Flag(4, 5).Places[4];
        place.Lay(Good.Log, 0, null);

        place.Clear();

        FlagEncoder.GoodWord(place, Catalog).Should().Be(0);
        ((int)FlagEncoder.DestinationWord(place)).Should().Be(1);
    }

    [TestMethod]
    public void TheGoodsByteHasBit7WhileGoodsWaitForTheirTurn()
    {
        var flag = new Flag(4, 5);

        ((int)FlagEncoder.GoodsByte(flag)).Should().Be(0);

        flag.MarkGoodsTurnDue();

        ((int)FlagEncoder.GoodsByte(flag)).Should().Be(0x80);
    }

    [TestMethod]
    public void ThePlaceOfAFlagIsTheFirstEmptyOneAndNoneWhenAllHoldAGood()
    {
        var flag = new Flag(4, 5);
        flag.Places[0].Lay(Good.Log, null, null);
        flag.Places[1].Lay(Good.Log, null, null);

        flag.FirstEmptyPlace().Should().Be(2);

        foreach (var place in flag.Places)
        {
            place.Lay(Good.Log, null, null);
        }

        flag.FirstEmptyPlace().Should().Be(-1);
    }

    [TestMethod]
    public void TheDigestWordsOfAFlagAreItsTurnBitItsEightDestinationWordsAndItsSixDirectionBytes()
    {
        var table = new FlagTable { { 4, 5 } };
        table[0].MarkGoodsTurnDue();
        table[0].Places[1].SendTo(0);
        table[0].Side(2).TakeRoad(5);
        table[0].Side(2).Wait(1);

        FlagEncoder
            .Words(table)
            .ToArray()
            .Should()
            .Equal([1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0x80 | 1 | 5 << 3, 0, 0, 0]);
    }

    [TestMethod]
    public void TheDigestRequestsOfAFlagAreTheClassAndRankOfEachOfItsTwoRequestWords()
    {
        var table = new FlagTable { { 4, 5 } };
        table[0].AskFor(RequestWord.First, new GoodClass { Class = 3, Word = RequestWord.First });
        table[0].RankRequest(RequestWord.First, 0x3e);
        table[0].AskFor(RequestWord.Second, new GoodClass { Class = 0, Word = RequestWord.Second });
        table[0].RankRequest(RequestWord.Second, 7);
        table.Add(6, 5);

        FlagEncoder
            .Requests(table)
            .ToArray()
            .Should()
            .Equal(new long[] { 3, 0x3e, 0, 7, -1, 0, -1, 0 }, because: "a class of 0 differs from no class");
    }

    [TestMethod]
    public void TheDigestPlacesOfAFlagAreTheEightGoodBytes()
    {
        var table = new FlagTable { { 4, 5 } };
        table[0].Places[0].Lay(TestCatalog.GoodOf(9), null, null);
        table[0].Places[7].Lay(Good.Log, null, 0);

        FlagEncoder.Places(table, Catalog).ToArray().Should().Equal([9, 0, 0, 0, 0, 0, 0, 7 | 1 << 5]);
    }

    [TestMethod]
    [DataRow(1, 0)]
    [DataRow(3, 0)]
    [DataRow(4, 1)]
    [DataRow(5, 1)]
    [DataRow(6, 2)]
    [DataRow(7, 3)]
    [DataRow(9, 3)]
    [DataRow(10, 4)]
    [DataRow(12, 4)]
    [DataRow(13, 5)]
    [DataRow(17, 5)]
    [DataRow(18, 6)]
    [DataRow(23, 6)]
    [DataRow(24, 7)]
    [DataRow(60, 7)]
    public void ARoadOfSomeStepsIsOfALengthClass(int steps, int expected)
    {
        LengthClass.OfSteps(steps).Should().Be(new LengthClass { Value = expected });
    }
}
