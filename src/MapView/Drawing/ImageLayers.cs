using System;
using System.Collections.Generic;
using System.Numerics;

namespace OpenSettlers.MapView.Drawing;

/// <summary>Where an image lies in an array texture: its layer, and its top left corner in it in pixels.</summary>
public readonly record struct ImagePlace
{
    /// <summary>The layer of the array texture.</summary>
    public required int Layer { get; init; }

    /// <summary>The left edge in the layer.</summary>
    public required int X { get; init; }

    /// <summary>The top edge in the layer.</summary>
    public required int Y { get; init; }
}

/// <summary>
/// The images a map view has asked a graphics source for, packed into the layers of one array texture in the order they were first
/// asked for. An image a source returns again keeps its place. A late game asks for more images than a texture may have layers,
/// so a layer holds many: they stand side by side in rows, each row as high as its tallest image.
/// </summary>
public sealed class ImageLayers
{
    // The least width and height of a layer: a layer holds some hundred settlers, and a new image uploads 1 MB.
    const int LeastSide = 512;

    // The step a layer's width and height grow by past it, for an image that is larger.
    const int SizeStep = 32;

    // The blank pixels between two images: the GPU can round the edge of a quad to the pixel next to its image.
    const int Gap = 1;

    readonly Dictionary<ObjectImage, ImagePlace> _places = [with(ReferenceEqualityComparer.Instance)];
    readonly List<ObjectImage> _images = [];
    int _width = LeastSide;
    int _height = LeastSide;

    // The row being filled: its layer, where its next image stands, and how high it is.
    int _layer;
    int _x;
    int _y;
    int _rowHeight;

    /// <summary>The images in the order they were first asked for.</summary>
    public IReadOnlyList<ObjectImage> Images => _images;

    /// <summary>
    /// The array texture that holds every image: its layer count, the power of two at or above the layers in use, and its
    /// width and height, which grow in steps where an image is larger than a layer. So a view that builds the texture again where
    /// the shape changes builds it a few times while a draw meets its images one by one. An empty set takes one layer.
    /// </summary>
    public (int Layers, int Width, int Height) Shape =>
        ((int)BitOperations.RoundUpToPowerOf2((uint)_layer + 1), _width, _height);

    /// <summary>The place of <paramref name="image"/>, the next free one where it has none.</summary>
    public ImagePlace Of(ObjectImage image)
    {
        if (_places.TryGetValue(image, out var place))
        {
            return place;
        }

        _width = Math.Max(_width, Step(image.Width));
        _height = Math.Max(_height, Step(image.Height));
        if (_x + image.Width > _width)
        {
            (_x, _y, _rowHeight) = (0, _y + _rowHeight, 0);
        }

        if (_y + image.Height > _height)
        {
            (_layer, _x, _y, _rowHeight) = (_layer + 1, 0, 0, 0);
        }

        place = new ImagePlace
        {
            Layer = _layer,
            X = _x,
            Y = _y,
        };
        _x += image.Width + Gap;
        _rowHeight = Math.Max(_rowHeight, image.Height + Gap);
        _places[image] = place;
        _images.Add(image);

        return place;
    }

    static int Step(int size) => (size + SizeStep - 1) / SizeStep * SizeStep;
}
