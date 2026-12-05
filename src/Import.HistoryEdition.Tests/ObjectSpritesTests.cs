using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class ObjectSpritesTests
{
    // The finished building's object (the table at 0x44fd16, and the first sprite of the draw stub the jump table at 0x44e3aa reaches) and
    // the scaffold's object (the table at 0x44fcfe) of the six food types and the three military types, as the emulator's peek of both tables prints them (ADR 0008):
    // peek 44fcfe 00BABABABAB9B9B9B9BAC1BAB1B8B1BBB7B5B6B0B8B3AFB4, peek 44fd16 00A7A8AEA9A3A4A5A6AAC0AB9A9C9BBCA2A0A1999D9E989F (the mines, smelters, toolmaker, and weaponsmith read from the same bytes).
    // The geologist's signs (docs/rules/geologist.md, docs/rules/map-object-codes.md): the codes 0x70 to 0x78 are past the animated codes, so the draw
    // takes the entry of the code itself, one sprite for each: yellow, red, black, and white boards of a large and a small deposit, and the blank sign.
    [TestMethod]
    [DataRow(0x70)]
    [DataRow(0x71)]
    [DataRow(0x75)]
    [DataRow(0x77)]
    [DataRow(0x78)]
    public void AGeologistSignTakesTheEntryOfItsOwnCode(int code) =>
        ObjectSprites.Entry(new MapObject { Code = (byte)code }).Should().Be(1250 + code - 8);

    [TestMethod]
    [DataRow(1, 167, 186)]
    [DataRow(0xc, 154, 177)]
    [DataRow(0xd, 156, 184)]
    [DataRow(0xe, 155, 177)]
    [DataRow(0xf, 188, 187)]
    [DataRow(0x10, 162, 183)]
    [DataRow(0xb, 171, 186)]
    [DataRow(0x15, 158, 179)]
    [DataRow(0x16, 152, 175)]
    [DataRow(5, 163, 185)]
    [DataRow(6, 164, 185)]
    [DataRow(7, 165, 185)]
    [DataRow(8, 166, 185)]
    [DataRow(0x12, 161, 182)]
    [DataRow(0x17, 159, 180)]
    [DataRow(0x13, 153, 176)]
    [DataRow(0x14, 157, 184)]
    public void AFoodOrMilitaryBuildingTakesTheFinishedAndScaffoldObjectsOfTheOriginalsTables(
        int code,
        int finished,
        int scaffold
    )
    {
        var type = TestCatalog.BuildingOf(code);

        ObjectSprites.FinishedEntry(type).Should().Be(1250 + finished);
        ObjectSprites.StageEntry(type).Should().Be(1250 + scaffold);
    }

    // The scaffold object of every type is the byte of the table at 0x44fcfe the emulator's peek prints, one byte for each type from 0.
    const string ScaffoldPeek = "00BABABABAB9B9B9B9BAC1BAB1B8B1BBB7B5B6B0B8B3AFB4";

    [TestMethod]
    public void EveryTypeTheSpritesAreReadForTakesTheScaffoldObjectOfItsByteInTheTableAt0x44fcfe()
    {
        foreach (var code in new[] { 1, 5, 6, 7, 8, 0xb, 0xc, 0xd, 0xe, 0xf, 0x10, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17 })
        {
            var type = TestCatalog.BuildingOf(code);
            var scaffold = System.Convert.ToInt32(ScaffoldPeek.Substring(code * 2, 2), 16);

            ObjectSprites.StageEntry(type).Should().Be(1250 + scaffold, because: type.Name);
        }
    }

    [TestMethod]
    public void TheSiteOfAMineAtAProgressOf0x4000DrawsTheScaffoldObject185AsItsStageLayer()
    {
        foreach (var code in new[] { 5, 6, 7, 8 })
        {
            var type = TestCatalog.BuildingOf(code);

            ObjectSprites.SiteLayerEntry(SiteLayer.Stage, type).Should().Be(1250 + 185, because: type.Name);
        }
    }

    [TestMethod]
    public void EachFoodGoodOnAFlagTakesTheEntryOf320PlusItsNumber()
    {
        var entries = OpenSettlers.Domain.Good.Foods.Select(ObjectSprites.GoodEntry).ToArray();

        entries.Should().Equal([321, 322, 323, 324, 325, 326]);
    }

    [TestMethod]
    public void EveryBuildingEntryIsOneTheSpritesAreReadFor()
    {
        foreach (
            var entry in new[]
            {
                167,
                154,
                156,
                155,
                188,
                162,
                177,
                184,
                187,
                183,
                171,
                158,
                152,
                179,
                175,
                163,
                164,
                165,
                166,
                161,
                159,
                153,
                157,
                185,
                182,
                180,
                176,
            }
        )
        {
            ObjectSprites.BuildingEntries.ToArray().Should().Contain(1250 + entry);
        }
    }

    [TestMethod]
    public void ACodeBelowEightAndACodeAbove127HaveNoSprite()
    {
        ObjectSprites.Entry(new MapObject { Code = 0 }).Should().BeNull();
        ObjectSprites.Entry(new MapObject { Code = 7 }).Should().BeNull();
        ObjectSprites.Entry(new MapObject { Code = 128 }).Should().BeNull();
    }

    // Emulator: 0x44db26 hands 0x44da4d the object number 0x80 for a flag (docs/rules/flags.md); 0x44da4d adds 1250.
    [TestMethod]
    public void AFlagTakesTheEntryOfObjectNumber0x80AndTheOtherBuildingCodesHaveNoSprite()
    {
        ObjectSprites.Entry(new MapObject { Code = 1 }).Should().Be(1378);
        ObjectSprites.Entry(MapObject.Flag).Should().Be(ObjectSprites.FlagEntry);
        ObjectSprites.Entry(new MapObject { Code = 2 }).Should().BeNull();
        ObjectSprites.Entry(new MapObject { Code = 4 }).Should().BeNull();
    }

    // 0x44db26 adds the state's +0x206 shifted right 3, two bits, to the object number 0x80.
    [TestMethod]
    public void AFlagWavesThroughFourFramesOneEveryEightClockUnits()
    {
        ObjectSprites.Entry(MapObject.Flag, 7).Should().Be(1378);
        ObjectSprites.Entry(MapObject.Flag, 8).Should().Be(1379);
        ObjectSprites.Entry(MapObject.Flag, 31).Should().Be(1381);
        ObjectSprites.Entry(MapObject.Flag, 32).Should().Be(1378);
    }

    // 0x44db26 adds the top two bits of the flag item's byte 3 shifted right by 4 to the number, and Flag_Place (0x4422c5) stores the player
    // there shifted left by 6: four frames for each player.
    [TestMethod]
    public void AFlagOfAPlayerTakesTheFourFramesOfThatPlayer()
    {
        ObjectSprites.Entry(MapObject.Flag, 0, player: 1).Should().Be(1382);
        ObjectSprites.Entry(MapObject.Flag, 8, player: 3).Should().Be(1391);
    }

    [TestMethod]
    public void AStaticCodeTakesTheEntryOfItsCodeMinusEightPlus1250()
    {
        ObjectSprites.Entry(new MapObject { Code = 32 }).Should().Be(1274);
        ObjectSprites.Entry(new MapObject { Code = 127 }).Should().Be(1369);
    }

    [TestMethod]
    public void CodesEightToFifteenShareTheFirstFrameOfTheirEightFrameAnimation()
    {
        ObjectSprites.Entry(new MapObject { Code = 8 }).Should().Be(1250);
        ObjectSprites.Entry(new MapObject { Code = 15 }).Should().Be(1250);
    }

    [TestMethod]
    public void CodesSixteenToTwentyThreeTakeTheFirstFrameOfTheNextEightEntries()
    {
        ObjectSprites.Entry(new MapObject { Code = 16 }).Should().Be(1258);
        ObjectSprites.Entry(new MapObject { Code = 23 }).Should().Be(1258);
    }

    [TestMethod]
    public void CodesTwentyFourToThirtyOneTakeTheSecondFrameOfTheirGroupOfFour()
    {
        ObjectSprites.Entry(new MapObject { Code = 24 }).Should().Be(1267);
        ObjectSprites.Entry(new MapObject { Code = 27 }).Should().Be(1267);
        ObjectSprites.Entry(new MapObject { Code = 28 }).Should().Be(1271);
    }

    // docs/rules/map-objects.md: the phase is (counter + index) >> 4 at 0x44d5b4.
    [TestMethod]
    public void AnEightFrameCodeStepsAFrameEverySixteenCounterUnitsAndWrapsAfterEight()
    {
        ObjectSprites.Entry(new MapObject { Code = 8 }, 16).Should().Be(1251);
        ObjectSprites.Entry(new MapObject { Code = 8 }, 112).Should().Be(1257);
        ObjectSprites.Entry(new MapObject { Code = 8 }, 128).Should().Be(1250);
    }

    [TestMethod]
    public void TheLowBitsOfTheCodeOffsetThePhase()
    {
        ObjectSprites.Entry(new MapObject { Code = 9 }, 14).Should().Be(1250);
        ObjectSprites.Entry(new MapObject { Code = 9 }, 15).Should().Be(1251);
    }

    [TestMethod]
    public void AFourFrameCodeWrapsAfterFourFramesAndAStillCodeIgnoresTheCounter()
    {
        ObjectSprites.Entry(new MapObject { Code = 24 }, 32).Should().Be(1269);
        ObjectSprites.Entry(new MapObject { Code = 24 }, 48).Should().Be(1266);
        ObjectSprites.Entry(new MapObject { Code = 32 }, 200).Should().Be(1274);
    }

    // 0x44ff59: ((((tile * 4) & 0x3c) * 2 ^ 0xa8) + counter) >> 3 & 15, plus 630.
    [TestMethod]
    public void AWaterTileStepsOneOfSixteenFramesEveryEightCounterUnits()
    {
        ObjectSprites.WaterEntry(0, 0).Should().Be(630 + 5);
        ObjectSprites.WaterEntry(0, 8).Should().Be(630 + 6);
        ObjectSprites.WaterEntry(0, 128).Should().Be(630 + 5);
    }

    [TestMethod]
    public void TheTileIndexOffsetsTheWaterPhaseAndRepeatsEverySixteenTiles()
    {
        ObjectSprites.WaterEntry(1, 0).Should().Be(630 + 4);
        ObjectSprites.WaterEntry(17, 40).Should().Be(ObjectSprites.WaterEntry(1, 40));
    }
}
