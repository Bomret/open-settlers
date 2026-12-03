using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class ObjectImageEmptyTests
{
    // The doc of Empty: an image with no pixel, for an entry the archive leaves out.
    [TestMethod]
    public void TheEmptyImageHasNoSizeOffsetOrPixel()
    {
        var image = ObjectImage.Empty;

        (((int, int, int, int))((image.Width, image.Height, image.OffsetX, image.OffsetY))).Should().Be((0, 0, 0, 0));
        image.Rgba.Should().BeEmpty();
    }

    [TestMethod]
    public void TheEmptyImageDrawnOverAnImageLeavesItsPixels()
    {
        var image = new ObjectImage
        {
            Width = 1,
            Height = 1,
            OffsetX = 0,
            OffsetY = 0,
            Rgba = [1, 2, 3, 255],
        };

        image.Over(ObjectImage.Empty).Rgba.Should().Equal([1, 2, 3, 255]);
    }
}
