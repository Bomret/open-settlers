using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests;

// The drawing of a building site by its progress word (docs/rules/construction.md, the draw routine from 0x44fa79): the layers a progress
// word draws and how much of the growing one shows. The images are made up here; the entries of the History Edition are in
// ObjectSpritesTests and the play runs.
[TestClass]
public sealed class SiteStagesTests
{
    [TestMethod]
    public void TheScaffoldIsLargeForTheSawmillSmallForTheHutsAndNoneForOtherTypes()
    {
        SiteStages.ScaffoldIsLarge(BuildingType.Sawmill).Should().Be(true);
        SiteStages.ScaffoldIsLarge(BuildingType.Woodcutter).Should().Be(false);
        SiteStages.ScaffoldIsLarge(BuildingType.Stonecutter).Should().Be(false);
        SiteStages.ScaffoldIsLarge(BuildingType.Forester).Should().Be(false);
        SiteStages.ScaffoldIsLarge(BuildingType.Castle).Should().BeNull();
    }

    [TestMethod]
    public void TheScaffoldOfAFoodTypeIsLargeWhereItsSizeIsLarge()
    {
        SiteStages.ScaffoldIsLarge(BuildingType.Fisher).Should().Be(false);
        SiteStages.ScaffoldIsLarge(BuildingType.Farm).Should().Be(true);
        SiteStages.ScaffoldIsLarge(BuildingType.Baker).Should().Be(true);
        SiteStages.ScaffoldIsLarge(BuildingType.Mill).Should().Be(false);
        SiteStages.ScaffoldIsLarge(BuildingType.PigFarm).Should().Be(true);
        SiteStages.ScaffoldIsLarge(BuildingType.Butcher).Should().Be(true);
    }

    [TestMethod]
    public void TheScaffoldOfAMilitaryTypeIsLargeWhereItsSizeIsLarge()
    {
        SiteStages.ScaffoldIsLarge(BuildingType.GuardHut).Should().Be(false);
        SiteStages.ScaffoldIsLarge(BuildingType.Watchtower).Should().Be(true);
        SiteStages.ScaffoldIsLarge(BuildingType.LargeCastle).Should().Be(true);
    }

    [TestMethod]
    public void TheScaffoldOfAMiningTypeIsSmallForAMineAndLargeForTheOthers()
    {
        foreach (
            var mine in new[]
            {
                BuildingType.GraniteMine,
                BuildingType.CoalMine,
                BuildingType.IronMine,
                BuildingType.GoldMine,
            }
        )
        {
            SiteStages.ScaffoldIsLarge(mine).Should().Be(false, because: mine.Name);
        }

        foreach (
            var large in new[]
            {
                BuildingType.IronSmelter,
                BuildingType.GoldSmelter,
                BuildingType.Toolmaker,
                BuildingType.Weaponsmith,
            }
        )
        {
            SiteStages.ScaffoldIsLarge(large).Should().Be(true, because: large.Name);
        }
    }

    [TestMethod]
    public void AProgressOf0DrawsOnlyTheGroundOfALargeSite()
    {
        SiteStages.Parts(0).ToArray().Should().Equal([new SitePart { Layer = SiteLayer.Ground, Fraction = null }]);
    }

    [TestMethod]
    public void AProgressOf1DrawsTheBaseAndNoStageYet()
    {
        // Twice the word is 2, below the 3 the routine tests (0x44fc6d).
        SiteStages.Parts(1).ToArray().Should().Equal([new SitePart { Layer = SiteLayer.Base, Fraction = null }]);
    }

    [TestMethod]
    public void AProgressBelowTheTopBitDrawsTheBaseAndAStageGrownByTwiceTheWord()
    {
        SiteStages
            .Parts(0x1001)
            .ToArray()
            .Should()
            .Equal([
                new SitePart { Layer = SiteLayer.Base, Fraction = null },
                new SitePart { Layer = SiteLayer.Stage, Fraction = 0x2002 },
            ]);
    }

    [TestMethod]
    public void AProgressFromTheTopBitDrawsTheWholeStageAndTheFinishedBuildingGrownByTwiceTheRest()
    {
        SiteStages
            .Parts(0x8001)
            .ToArray()
            .Should()
            .Equal([
                new SitePart { Layer = SiteLayer.Stage, Fraction = null },
                new SitePart { Layer = SiteLayer.Finished, Fraction = 0x0002 },
            ]);
        SiteStages
            .Parts(0x8000)
            .ToArray()
            .Should()
            .Equal(
                new[]
                {
                    new SitePart { Layer = SiteLayer.Stage, Fraction = null },
                },
                because: "a fraction of 0 draws nothing of the building"
            );
    }

    [TestMethod]
    [DataRow((ushort)0)]
    [DataRow((ushort)0x4000)]
    [DataRow((ushort)0xc400)]
    public void TheCastleUnderConstructionDrawsTheFinishedCastleGrownByTheRawProgressWord(ushort progress)
    {
        // The castle's stub 0x44fd2f jumps to 0x44fee2, which grows object 178 by the progress word itself (not doubled) and never reaches
        // the site routine 0x44fa79: no ground, base, or scaffold, even at a progress of 0.
        SiteStages
            .CastleParts(progress)
            .ToArray()
            .Should()
            .Equal([new SitePart { Layer = SiteLayer.Finished, Fraction = progress }]);
    }

    [TestMethod]
    public void TheCastlesDrawingGrowsItsImageOverItsWholeShadowAndAsksForNoOtherLayer()
    {
        var image = Image(width: 2, height: 4);
        var shadow = Image(width: 3, height: 5, value: 9);
        var asked = new System.Collections.Generic.List<SiteLayer>();
        var sites = new SiteDrawings(
            (type, layer) =>
            {
                type.Should().Be(BuildingType.Castle);
                asked.Add(layer);

                return new ObjectDrawing { Image = image, Shadow = shadow };
            }
        );

        var drawing = sites.Of(BuildingType.Castle, 0x8000)!;

        asked.Should().Equal([SiteLayer.Finished]);
        drawing.Image!.Height.Should().Be(3, because: "(0x8000 * 4 >> 16) + 1 rows of the castle, the raw word");
        drawing.Shadow.Should().BeSameAs(shadow, because: "the whole shadow");
    }

    [TestMethod]
    public void ACastleWithNoShadowArtDrawsItsGrownImageAlone()
    {
        var sites = new SiteDrawings(
            (_, layer) =>
                layer == SiteLayer.Finished
                    ? new ObjectDrawing { Image = Image(width: 2, height: 4), Shadow = null }
                    : null
        );

        var drawing = sites.Of(BuildingType.Castle, 0)!;

        drawing.Image!.Height.Should().Be(1, because: "a progress of 0 shows the bottom row (0x406350)");
        drawing.Shadow.Should().BeNull();
    }

    [TestMethod]
    public void AContentSetWithNoCastleArtDrawsNothingForTheCastleUnderConstruction()
    {
        var sites = new SiteDrawings((_, _) => null);

        sites.Of(BuildingType.Castle, 0x4000).Should().BeNull();
    }

    [TestMethod]
    public void TheSiteOfAnotherBuildingFromTheTopBitAsksForTheStageAndTheFinishedLayer()
    {
        var asked = new System.Collections.Generic.List<SiteLayer>();
        var sites = new SiteDrawings(
            (_, layer) =>
            {
                asked.Add(layer);

                return new ObjectDrawing { Image = Image(width: 2, height: 4), Shadow = null };
            }
        );

        sites.Of(BuildingType.Sawmill, 0x8001);

        asked.Should().Equal([SiteLayer.Stage, SiteLayer.Finished]);
    }

    [TestMethod]
    public void AGrowingImageShowsItsBottomRowsByTheFractionOfItsHeight()
    {
        var image = Image(width: 2, height: 4, offsetY: -10);

        var grown = image.Grown(0x8000);

        // (0x8000 * 4 >> 16) + 1 = 3 rows from the bottom (0x406350).
        grown.Height.Should().Be(3);
        grown.OffsetY.Should().Be(-9);
        grown.Rgba.Should().Equal(image.Rgba[(1 * 2 * 4)..]);
        image.Grown(0xffff).Height.Should().Be(4, because: "the whole image at the top of the fraction");
        image.Grown(1).Height.Should().Be(1, because: "one row at the bottom");
    }

    [TestMethod]
    public void AnImageOverAnotherCoversTheUnionAndTheTopWinsWhereItIsCovered()
    {
        var below = Image(width: 2, height: 2, offsetX: 0, offsetY: 0, value: 1);
        var above = Image(width: 2, height: 2, offsetX: 1, offsetY: 1, value: 2);

        var both = below.Over(above);

        (((int, int, int, int))((both.Width, both.Height, both.OffsetX, both.OffsetY))).Should().Be((3, 3, 0, 0));
        ((int)both.Rgba[(0 * 3 + 0) * 4]).Should().Be(1, because: "only the lower image covers the corner");
        ((int)both.Rgba[(1 * 3 + 1) * 4]).Should().Be(2, because: "the upper image covers where both do");
        ((int)both.Rgba[(2 * 3 + 2) * 4])
            .Should()
            .Be(3, because: "the upper image's second row, which carries its row index");
        ((int)both.Rgba[(0 * 3 + 2) * 4 + 3]).Should().Be(0, because: "a pixel neither covers stays transparent");
    }

    [TestMethod]
    public void TheHistoryEditionDrawsTheScaffoldAndTheFinishedBuildingFromTheTablesObjects()
    {
        // The table at 0x44fcfe holds the object 186 (0xba) for the types 2, 4, and 9 and 181 (0xb5) for the type 0x11; the table at 0x44fd16
        // holds the finished buildings' objects 168, 169, 170, and 160. A sprite is the object plus the 1250.
        foreach (var small in new[] { BuildingType.Woodcutter, BuildingType.Stonecutter, BuildingType.Forester })
        {
            ObjectSprites.SiteLayerEntry(SiteLayer.Stage, small).Should().Be(1250 + 186);
        }

        ObjectSprites.SiteLayerEntry(SiteLayer.Stage, BuildingType.Sawmill).Should().Be(1250 + 181);
        ObjectSprites.SiteLayerEntry(SiteLayer.Finished, BuildingType.Sawmill).Should().Be(1250 + 160);
        ObjectSprites.SiteLayerEntry(SiteLayer.Ground, BuildingType.Forester).Should().Be(1250 + 144);
        ObjectSprites.SiteLayerEntry(SiteLayer.Base, BuildingType.Forester).Should().Be(1250 + 145);
        ObjectSprites.SiteLayerEntry(SiteLayer.Stage, BuildingType.Storehouse).Should().Be(1250 + 193);
        ObjectSprites.SiteLayerEntry(SiteLayer.Finished, BuildingType.Storehouse).Should().Be(1250 + 192);
    }

    static ObjectImage Image(int width, int height, int offsetX = 0, int offsetY = 0, byte value = 7)
    {
        var rgba = new byte[width * height * 4];
        for (var pixel = 0; pixel < width * height; pixel++)
        {
            // The row index in the colour, so that a cut shows which rows were kept; every pixel is covered.
            rgba[pixel * 4] = pixel / width == 0 ? value : (byte)(value + pixel / width);
            rgba[pixel * 4 + 3] = 255;
        }

        return new ObjectImage
        {
            Width = width,
            Height = height,
            OffsetX = offsetX,
            OffsetY = offsetY,
            Rgba = rgba,
        };
    }
}
