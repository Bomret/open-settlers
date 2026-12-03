using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class ZoomTests
{
    static Camera Smallest => new(MapSize.Offered[0]);

    [TestMethod]
    public void AStepInMultipliesTheScale()
    {
        var zoom = new Zoom();
        zoom.ByFactor(Zoom.Step, Smallest, 100, 100);

        ((double)zoom.Scale).Should().BeApproximately(Zoom.Step, 1e-6);
    }

    [TestMethod]
    public void TheScaleStopsAtTheLargest()
    {
        var zoom = new Zoom();
        zoom.ByFactor(1000, Smallest, 100, 100);

        zoom.Scale.Should().Be(Zoom.Max);
    }

    [TestMethod]
    public void TheScaleStopsAtTheSmallestInASmallView()
    {
        var zoom = new Zoom();
        zoom.ByFactor(0.001f, Smallest, 100, 100);

        zoom.Scale.Should().Be(Zoom.Min);
    }

    [TestMethod]
    public void AWideViewCoversAtMostTwoMaps()
    {
        // The smallest map is 1,024 pixels wide: a 4,096-pixel view needs a scale of 2 to cover 2,048.
        var zoom = new Zoom();
        zoom.ByFactor(0.001f, Smallest, 4096, 100);

        ((double)zoom.Scale).Should().BeApproximately(2f, 1e-6);
    }

    [TestMethod]
    public void ATallViewCoversAtMostTwoMaps()
    {
        // The smallest map is 32 rows of 20 pixels, 640 pixels tall: a 2,560-pixel view needs a scale of 2 to cover 1,280.
        var zoom = new Zoom();
        zoom.ByFactor(0.001f, Smallest, 100, 2560);

        ((double)zoom.Scale).Should().BeApproximately(2f, 1e-6);
    }

    [TestMethod]
    public void FitNeverLowersTheScale()
    {
        // A 100-pixel view needs a scale of about 0.08 at the least (max(100/2048, 100/1280)), below the 1 the zoom starts at.
        var zoom = new Zoom();
        zoom.Fit(Smallest, 100, 100);

        zoom.Scale.Should().Be(1f);
    }
}
