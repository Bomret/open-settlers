using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests;

// The settlers sprites on the History Edition; the rest of this class is in src/MapView.Tests.
[TestClass]
public sealed class SpriteLayerTests
{
    // A GPU takes some 2048 layers, and the settlers alone have more images than that: each layer holds many.
    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheSettlersSpritesTakeASmallPartOfTheLayersOfAGpu()
    {
        var install = TestProgram.OpenInstall();
        var tables = TestProgram.Tables();
        var figures = new SettlerFigures(StepOffsets.Load(install), tables.Figures);
        var source = HistoryEditionSource.Load(install, tables);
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
        var layers = new ImageLayers();
        var walks = new Walks
        {
            Errand = new ToStorage(),
            Heading = new Heading { Value = 0 },
        };
        var back = new WalksFree
        {
            Trip = new Trip
            {
                Remaining = new Vector(0, 0),
                Purpose = new BackToHut { Carrying = true },
            },
        };
        var carriers =
            from good in Enumerable.Range(1, RuleTables.CarriedFigureCount - 1)
            from frame in Enumerable.Range(0, 0x79)
            from step in Enumerable.Range(0, 128)
            select new Settler(
                new Carrier(),
                0,
                4,
                3,
                0,
                new WalksRoad
                {
                    Load = new Load { Good = TestCatalog.GoodOf(good), Destination = null },
                    Heading = new Heading { Value = 0 },
                }
            )
            {
                Frame = frame,
                Timer = (ushort)(step * 8),
            };
        var others =
            from job in new Job[] { new Woodcutter(), new Fisher() }
            from frame in Enumerable.Range(4, 0x79 - 4)
            from step in Enumerable.Range(0, 128)
            from activity in new Activity[] { walks, back }
            select new Settler(job, 0, 4, 3, 0, activity) { Frame = frame, Timer = (ushort)(step * 8) };
        var settlers = carriers.Concat(others);

        foreach (var settler in settlers)
        {
            ObjectQuads.Flat(figures.Draws(map, [settler], 0), source, layers);
        }

        layers.Images.Count.Should().BeGreaterThan(256);
        layers.Shape.Layers.Should().BeLessThanOrEqualTo(64);
    }
}
