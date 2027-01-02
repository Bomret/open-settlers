using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.Drawing;

[TestClass]
public sealed class ImageLayersTests
{
    static ObjectImage Image(int width, int height) =>
        new()
        {
            Width = width,
            Height = height,
            OffsetX = 0,
            OffsetY = 0,
            Rgba = new byte[width * height * 4],
        };

    // A fixed set of images of mixed sizes, met one at a time as a game view's frames meet them.
    static List<ObjectImage> Images(int count) =>
        [.. Enumerable.Range(0, count).Select(i => Image(1 + i % 97, 1 + i % 61))];

    // The view builds the array texture again only where the shape changes: the shape grows in steps, so a thousand
    // images met one at a time change it a handful of times, not once per image.
    [TestMethod]
    public void TheShapeChangesAFewTimesWhileImagesAreMetOneAtATime()
    {
        var layers = new ImageLayers();
        var shapes = new HashSet<(int, int, int)>();
        foreach (var image in Images(1000))
        {
            layers.Of(image);
            shapes.Add(layers.Shape);
        }

        shapes.Count.Should().BeLessThanOrEqualTo(6);
    }

    [TestMethod]
    public void AnEmptySetTakesOneLayer() => new ImageLayers().Shape.Should().Be((1, 512, 512));

    // The places are by image identity: two images equal by value but not the same object take two places.
    [TestMethod]
    public void TwoValueEqualButDistinctImagesTakeTwoPlacesAndOneImageKeepsItsOwn()
    {
        var layers = new ImageLayers();
        var (first, second) = (Image(4, 2), Image(4, 2) with { });

        var place = layers.Of(first);

        layers.Of(second).Should().NotBe(place);
        layers.Of(first).Should().Be(place);
        layers.Images.Should().HaveCount(2);
    }

    // A late game needs more images than an array texture may have layers.
    [TestMethod]
    public void EveryImageLiesInsideTheShapeAndNoTwoImagesTouchHoweverManyThereAre()
    {
        var layers = new ImageLayers();
        var images = Images(5000).Append(Image(700, 40)).Append(Image(3, 3)).ToList();
        var places = images.Select(layers.Of).ToList();

        var (count, width, height) = layers.Shape;
        count.Should().BeLessThanOrEqualTo(64, because: "the images fill their layers");
        places
            .Zip(images)
            .Should()
            .OnlyContain(at =>
                at.First.Layer < count
                && at.First.X + at.Second.Width <= width
                && at.First.Y + at.Second.Height <= height
            );
        // Each image takes the pixel column right of it and the pixel row below it too: at a zoom between two pixels the GPU can round a
        // quad's edge to the pixel next to its image, which must be blank.
        var taken = new bool[count, width + 1, height + 1];
        var shared = 0;
        foreach (var (place, image) in places.Zip(images))
        {
            for (var x = 0; x <= image.Width; x++)
            {
                for (var y = 0; y <= image.Height; y++)
                {
                    ref var at = ref taken[place.Layer, place.X + x, place.Y + y];
                    shared += at ? 1 : 0;
                    at = true;
                }
            }
        }

        shared.Should().Be(0);
    }
}
