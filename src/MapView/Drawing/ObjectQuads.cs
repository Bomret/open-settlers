using System.Collections.Generic;

namespace OpenSettlers.MapView.Drawing;

/// <summary>One image-sized rectangle to draw: its top-left corner and size in map pixels, and where its image lies in the array texture.</summary>
public readonly record struct ObjectQuad
{
    /// <summary>The left edge in map pixels.</summary>
    public required int X { get; init; }

    /// <summary>The top edge in map pixels.</summary>
    public required int Y { get; init; }

    /// <summary>The width in map pixels.</summary>
    public required int Width { get; init; }

    /// <summary>The height in map pixels.</summary>
    public required int Height { get; init; }

    /// <summary>The image's place in the array texture.</summary>
    public required ImagePlace Place { get; init; }

    /// <summary>The rectangle of an image that hangs from a position by its offsets, its place from <paramref name="layers"/>.</summary>
    public static ObjectQuad Of(ObjectImage image, int x, int y, ImageLayers layers) =>
        new()
        {
            X = x + image.OffsetX,
            Y = y + image.OffsetY,
            Width = image.Width,
            Height = image.Height,
            Place = layers.Of(image),
        };
}

/// <summary>The drawing plan of a map's objects: one rectangle per image the source draws.</summary>
public static class ObjectQuads
{
    /// <summary>
    /// The objects and the settlers in the order <c>0x44d3ae</c> paints them: row by row from the top, each row's
    /// <paramref name="objects"/> and then its <paramref name="settlers"/> (<c>docs/rules/build-sites.md</c>, "The draw order"). A settler a
    /// row above a building is painted over by it; a settler in its row paints over it. Both lists come ordered by row. Objects and settlers
    /// take their places from the same <paramref name="layers"/>, so the view draws them all as one mesh. A settler above the top row comes
    /// first.
    /// </summary>
    public static List<ObjectQuad> Painted(
        IReadOnlyList<ObjectTerm> objects,
        IReadOnlyList<ObjectTerm> settlers,
        IGraphicsSource source,
        ImageLayers layers
    )
    {
        var quads = new List<ObjectQuad>();
        var next = 0;
        foreach (var term in objects)
        {
            // A row's objects come before its settlers.
            for (; next < settlers.Count && settlers[next].Row < term.Row; next++)
            {
                Add(quads, settlers[next], source, layers);
            }

            Add(quads, term, source, layers);
        }

        for (; next < settlers.Count; next++)
        {
            Add(quads, settlers[next], source, layers);
        }

        return quads;
    }

    /// <summary>The rectangles of <c>terms</c> in the order they come: the build markers and the road markers.</summary>
    public static List<ObjectQuad> Flat(IReadOnlyList<ObjectTerm> terms, IGraphicsSource source, ImageLayers layers)
    {
        var quads = new List<ObjectQuad>();
        foreach (var term in terms)
        {
            Add(quads, term, source, layers);
        }

        return quads;
    }

    /// <summary>
    /// The rectangles of the water <c>ripples</c> the source draws, in order, and the surface color they show over (null
    /// where the source draws none). They take their places from <c>layers</c>, which holds the ripples' images alone.
    /// </summary>
    public static (List<ObjectQuad> Quads, byte[]? Surface) Ripples(
        IReadOnlyList<WaterRipple> ripples,
        IGraphicsSource source,
        ImageLayers layers
    )
    {
        var quads = new List<ObjectQuad>();
        byte[]? surface = null;
        foreach (var ripple in ripples)
        {
            if (source.Draw(ripple) is { } drawn)
            {
                surface ??= drawn.Surface;
                Add(quads, ripple.X, ripple.Y, drawn.Image, layers);
            }
        }

        return (quads, surface);
    }

    // A term's shadow, where the source answers with one, comes right before its image, as 0x44da4d draws the mask before the sprite. A term
    // the source draws nothing for, and an image with no pixel, get no quad and no place.
    static void Add(List<ObjectQuad> quads, ObjectTerm term, IGraphicsSource source, ImageLayers layers)
    {
        if (term.Ask(source) is { } drawing)
        {
            Add(quads, term.X, term.Y, drawing.Shadow, layers);
            Add(quads, term.X, term.Y, drawing.Image, layers);
        }
    }

    static void Add(List<ObjectQuad> quads, int x, int y, ObjectImage? image, ImageLayers layers)
    {
        if (image is { Width: > 0, Height: > 0 })
        {
            quads.Add(ObjectQuad.Of(image, x, y, layers));
        }
    }
}
