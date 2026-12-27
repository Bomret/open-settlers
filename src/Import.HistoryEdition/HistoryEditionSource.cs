using System;
using System.Collections.Generic;
using System.IO;
using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition;

/// <summary>
/// The graphics source of the History Edition install (ADR 0014). It keeps the original's encoding inside itself: the
/// slope tables of <see cref="TerrainRules"/> and the texture picks of <see cref="RoadRules"/> choose a mask and a
/// texture entry of <c>loca/SPAD.PA</c>, and the source bakes the two into one RGBA image. The textured fill repeats the
/// texture down every <see cref="TerrainGraphics.TextureHeight"/> rows from the top of the mask
/// (<c>docs/rules/graphics-images.md</c>, "Textured fill"). A term the original has no mask for draws nothing. For the
/// objects it holds the entry picks and the phase folding of <see cref="ObjectSprites"/>, the shadow mask of each object
/// sprite, the surface color of the water ripple, and the image picks of the border posts (<see cref="BorderRules"/>); an
/// object code with no sprite draws nothing. For the settlers it
/// holds the figure tables of the exe (<see cref="SettlerFigureTables"/>), the colour and entry picks, the second figure's
/// shift as an image anchor, and the settler shadow (<see cref="SettlerSprites"/>); a settler term with no image draws nothing.
/// </summary>
public sealed class HistoryEditionSource : IGraphicsSource
{
    readonly TerrainGraphics _terrain;
    readonly RoadGraphics? _roads;
    readonly Dictionary<(int Mask, int Texture), ObjectImage?> _terrainImages = [];
    readonly Dictionary<(int Mask, int Texture), ObjectImage?> _roadImages = [];

    readonly ObjectGraphics? _objects;
    readonly Dictionary<int, ObjectDrawing?> _drawings = [];
    readonly SiteDrawings _sites;
    readonly Dictionary<int, RippleImage?> _ripples = [];
    readonly SettlerSprites? _settlers;
    readonly FlameLists? _flames;

    HistoryEditionSource(
        TerrainGraphics terrain,
        RoadGraphics? roads,
        string? roadsProblem,
        ObjectGraphics? objects,
        string? objectsProblem,
        SettlerSprites? settlers,
        string? settlersProblem,
        FlameLists? flames
    )
    {
        _flames = flames;
        _terrain = terrain;
        _roads = roads;
        RoadsProblem = roadsProblem;
        _objects = objects;
        ObjectsProblem = objectsProblem;
        _settlers = settlers;
        SettlersProblem = settlersProblem;
        _sites = new SiteDrawings(
            (type, layer) => ObjectSprites.SiteLayerEntry(layer, type) is { } entry ? Drawing(entry) : null
        );
    }

    /// <summary>The step offsets the settler graphics parsed, or null where they did not load or no settler is drawn.</summary>
    public StepOffsets? Steps => _settlers?.Steps;

    /// <summary>Why the road graphics did not load, or null. The source draws no road then and still draws the terrain.</summary>
    public string? RoadsProblem { get; }

    /// <summary>
    /// Why the object graphics or the flame lists did not load, or null. The source draws no object, or places no flame,
    /// then and still draws the terrain.
    /// </summary>
    public string? ObjectsProblem { get; }

    /// <summary>Why the settler graphics did not load, or null. The source draws no settler then and still draws the rest.</summary>
    public string? SettlersProblem { get; }

    /// <summary>
    /// Reads the graphics from the install. Throws <see cref="FileNotFoundException"/> for a missing archive and
    /// <see cref="InvalidDataException"/>, naming the entry and the reason, where the terrain graphics are absent or
    /// unreadable. Unreadable road graphics set <see cref="RoadsProblem"/>, unreadable object graphics
    /// <see cref="ObjectsProblem"/>, and unreadable settler graphics <see cref="SettlersProblem"/>, instead. The settlers are
    /// drawn by the figure tables of the exe's <paramref name="tables"/>; with none the source draws no settler. With
    /// <paramref name="tables"/>, the source also reads the flame lists from the exe; lists it cannot read add their
    /// reason, after the objects' own where those failed too, to <see cref="ObjectsProblem"/>, and the source places no
    /// flames then.
    /// </summary>
    public static HistoryEditionSource Load(Install install, RuleTables? tables = null)
    {
        var terrain = TerrainGraphics.Load(install);
        var roads = Try(() => RoadGraphics.Load(install), out var roadsProblem);
        var objects = Try(() => ObjectGraphics.Load(install), out var objectsProblem);
        string? settlersProblem = null;
        var settlers = tables is null ? null : Try(() => SettlerSprites.Load(install, tables), out settlersProblem);
        string? flamesProblem = null;
        var flames = tables is null
            ? null
            : Try(() => FlameLists.Read(install.ReadAll(Install.Program)), out flamesProblem);
        var problems = new List<string>();
        if (objectsProblem is not null)
        {
            problems.Add(objectsProblem);
        }

        if (flamesProblem is not null)
        {
            problems.Add($"no flame lists: {flamesProblem}");
        }

        return new HistoryEditionSource(
            terrain,
            roads,
            roadsProblem,
            objects,
            problems.Count == 0 ? null : string.Join("; ", problems),
            settlers,
            settlersProblem,
            flames
        );
    }

    /// <summary>
    /// <see cref="Load"/> as the port's loaded source: the source with the walk steps its settler graphics parsed and the
    /// problems of the parts that degraded.
    /// </summary>
    public static GraphicsLoad LoadGraphics(Install install, RuleTables? tables = null)
    {
        var source = Load(install, tables);

        return new GraphicsLoad
        {
            Source = source,
            Steps = source.Steps,
            RoadsProblem = source.RoadsProblem,
            ObjectsProblem = source.ObjectsProblem,
            SettlersProblem = source.SettlersProblem,
        };
    }

    // The loaded graphics, or null with the reason in problem where the install's files are missing or unreadable.
    static T? Try<T>(Func<T> load, out string? problem)
        where T : class
    {
        try
        {
            problem = null;

            return load();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            problem = e.Message;

            return null;
        }
    }

    /// <inheritdoc />
    public int ObjectHeadroom => _objects?.Headroom ?? 0;

    /// <inheritdoc />
    public ObjectDrawing? Draw(MapObjectDraw draw) =>
        ObjectSprites.Entry(draw.Object, draw.Step, draw.Player) is { } entry ? Drawing(entry) : null;

    /// <inheritdoc />
    public ObjectDrawing? Draw(BuildingDraw draw) =>
        draw.SiteProgress is { } progress ? _sites.Of(draw.Type, progress)
        : ObjectSprites.FinishedEntry(draw.Type) is { } entry ? Drawing(entry)
        : null;

    /// <inheritdoc />
    public ObjectDrawing? Draw(GoodAtFlag draw) =>
        ObjectSprites.GoodEntry(draw.Good) is { } entry ? Drawing(entry) : null;

    /// <inheritdoc />
    public ObjectDrawing? Draw(SettlerDraw draw) => _settlers?.Draw(draw);

    /// <inheritdoc />
    public RippleImage? Draw(WaterRipple ripple)
    {
        if (_objects is null)
        {
            return null;
        }

        var entry = ObjectSprites.WaterEntry(ripple.Tile, ripple.Step);
        if (!_ripples.TryGetValue(entry, out var cached))
        {
            cached = Usable(_objects.Sprites.GetValueOrDefault(entry)) is { } image
                ? new RippleImage { Image = image, Surface = _objects.SurfaceRgba }
                : null;
            _ripples[entry] = cached;
        }

        return cached;
    }

    /// <inheritdoc />
    public IReadOnlyList<Flame> Flames(BuildingType type, bool earlySite) => _flames?.Of(type, earlySite) ?? [];

    /// <inheritdoc />
    public ObjectImage? Draw(FlameDraw flame) =>
        Usable(_objects?.Sprites.GetValueOrDefault(FlameLists.Entry(flame.Size, flame.Phase)));

    // The original has no sprite of its own for the cross (docs/rules/military-attack.md, "The cross"): the flag a military building flies at the
    // enemy distance 3 is the thick cross the manual names, and Draw(DistanceMarkDraw) draws it, so this source draws no second one.
    /// <inheritdoc />
    public ObjectImage? Draw(AttackCrossDraw cross) => null;

    /// <inheritdoc />
    public ObjectImage? Draw(BoatDraw boat) =>
        Usable(_objects?.Sprites.GetValueOrDefault(ObjectSprites.BoatEntry(boat.Progress)));

    /// <inheritdoc />
    public ObjectImage? Draw(DistanceMarkDraw mark) =>
        Usable(_objects?.Sprites.GetValueOrDefault(ObjectSprites.DistanceMarkEntry(mark.Distance, mark.Phase)));

    /// <inheritdoc />
    public ObjectImage? Draw(BorderPost post) => Usable(_objects?.Sprites.GetValueOrDefault(BorderRules.Entry(post)));

    /// <inheritdoc />
    public ObjectImage? Draw(BuildMarker marker) =>
        Usable(_objects?.Sprites.GetValueOrDefault(ObjectSprites.MarkerEntry(marker)));

    /// <inheritdoc />
    public ObjectImage? Draw(RoadMarker marker) =>
        ObjectSprites.RoadMarkerEntry(marker) is var entry
        && entry is >= ObjectSprites.CursorFirstEntry and <= ObjectSprites.CursorLastEntry
            ? Usable(_objects?.Sprites.GetValueOrDefault(entry))
            : null;

    // What the archive draws for an object sprite entry, made once so that equal entries answer with one instance: the
    // sprite and the shadow mask at its entry plus 250, or null where it has neither.
    ObjectDrawing? Drawing(int entry)
    {
        if (_objects is null)
        {
            return null;
        }

        if (!_drawings.TryGetValue(entry, out var cached))
        {
            var image = Usable(_objects.Sprites.GetValueOrDefault(entry));
            var shadow = Usable(_objects.Shadows.GetValueOrDefault(entry));
            cached = image is null && shadow is null ? null : new ObjectDrawing { Image = image, Shadow = shadow };
            _drawings[entry] = cached;
        }

        return cached;
    }

    // A sprite with no pixel draws nothing.
    static ObjectImage? Usable(ObjectImage? image) => image is { Width: > 0, Height: > 0 } ? image : null;

    /// <inheritdoc />
    public ObjectImage? Draw(TerrainTriangle triangle)
    {
        var pick = triangle.Upper
            ? TerrainRules.Upper(triangle.Apex, triangle.Left, triangle.Right, triangle.Terrain)
            : TerrainRules.Lower(triangle.Apex, triangle.Left, triangle.Right, triangle.Terrain);

        return pick is { } draw
            ? Image(
                _terrainImages,
                draw.Mask,
                draw.Texture,
                _terrain.Masks[TerrainGraphics.MaskLayer(draw.Mask)],
                _terrain.Textures[TerrainGraphics.TextureLayer(draw.Texture)],
                -TerrainGraphics.LayerWidth / 2
            )
            : null;
    }

    /// <inheritdoc />
    public ObjectImage? Draw(RoadStrip strip) =>
        _roads is not null && RoadRules.Of(strip) is { } draw
            ? Image(
                _roadImages,
                draw.Mask,
                draw.Texture,
                _roads.Masks[RoadGraphics.MaskLayer(draw.Mask)],
                _roads.Textures[RoadGraphics.TextureLayer(draw.Texture)],
                0
            )
            : null;

    // The image of a mask and a texture entry, made once: the texture's color where the mask covers, nothing elsewhere.
    // A mask with no pixel draws nothing. A terrain mask hangs from its anchor centered, so the caller passes the shift.
    static ObjectImage? Image(
        Dictionary<(int Mask, int Texture), ObjectImage?> cache,
        int maskEntry,
        int textureEntry,
        MaskImage mask,
        byte[] texture,
        int shiftX
    )
    {
        if (cache.TryGetValue((maskEntry, textureEntry), out var cached))
        {
            return cached;
        }

        ObjectImage? image = null;
        if (mask.Width > 0 && mask.Height > 0)
        {
            var rgba = new byte[mask.Width * mask.Height * 4];
            for (var y = 0; y < mask.Height; y++)
            {
                for (var x = 0; x < mask.Width; x++)
                {
                    if (mask.Layer[y * TerrainGraphics.LayerWidth + x] != 0)
                    {
                        Array.Copy(
                            texture,
                            ((y % TerrainGraphics.TextureHeight) * TerrainGraphics.LayerWidth + x) * 4,
                            rgba,
                            (y * mask.Width + x) * 4,
                            4
                        );
                    }
                }
            }

            image = new ObjectImage
            {
                Width = mask.Width,
                Height = mask.Height,
                OffsetX = mask.OffsetX + shiftX,
                OffsetY = mask.OffsetY,
                Rgba = rgba,
            };
        }

        cache[(maskEntry, textureEntry)] = image;

        return image;
    }
}
