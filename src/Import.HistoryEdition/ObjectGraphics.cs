using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenSettlers.Import.HistoryEdition;

/// <summary>
/// The object sprites of a History Edition install, by archive entry (ADR 0014). They are the sprites of codes 8 to 127
/// (entries 1250 to 1369), the castle's, the flag's with its further frames, and the hut's. They are also the goods',
/// the growing boat's, the water's, the build markers', and the flames' (456 to 471). The rest are the border posts'
/// (entries 610 to 619) and the shadow masks of those that have one. Only the History Edition source reads it.
/// </summary>
sealed class ObjectGraphics
{
    /// <summary>
    /// The color of palette index <see cref="SurfaceIndex"/> as four bytes (red, green, blue, alpha): the surface the
    /// water sprites draw over (<c>docs/rules/graphics-images.md</c>, "Sprites drawn over color 8").
    /// </summary>
    public byte[] SurfaceRgba { get; init; } = new byte[4];

    /// <summary>The palette index of the water surface.</summary>
    public const int SurfaceIndex = 8;

    /// <summary>The sprite of each entry the archive holds, at its own size.</summary>
    public required IReadOnlyDictionary<int, ObjectImage> Sprites { get; init; }

    /// <summary>The shadow of each sprite entry that has a mask in the archive. The goods and the water draw no shadow (<c>0x44de9a</c>, <c>0x44ff59</c> draw only the sprite).</summary>
    public IReadOnlyDictionary<int, ObjectImage> Shadows { get; init; } = new Dictionary<int, ObjectImage>();

    /// <summary>The height of the tallest sprite.</summary>
    public required int Headroom { get; init; }

    /// <summary>
    /// The number <c>Gfx_DrawObjectSprite</c> (<c>0x44da4d</c>) adds to an object sprite entry for its shadow mask: it
    /// draws the mask of the number plus 1500 through <c>Gfx_DrawShadow</c> (<c>0x4061a0</c>), then the sprite of the
    /// number plus 1250.
    /// </summary>
    public const int ShadowOffset = 1500 - ObjectSprites.FirstEntry;

    /// <summary>
    /// Reads the sprites from the install. Throws <see cref="FileNotFoundException"/> for a missing archive and
    /// <see cref="InvalidDataException"/>, naming the entry and the reason, for a sprite that is unreadable and for an
    /// archive that holds no object sprite. An entry the archive leaves out has no sprite.
    /// </summary>
    public static ObjectGraphics Load(Install install)
    {
        if (!install.Exists(TerrainGraphics.ArchiveFile))
        {
            throw new FileNotFoundException(
                $"the archive {TerrainGraphics.ArchiveFile} is missing: the install must hold it"
            );
        }

        var archive = ArchiveFile.Read(install.ReadAll(TerrainGraphics.ArchiveFile));
        var palette = TerrainGraphics.Entry(archive, 3, "the palette", data => PaletteFile.Read(data.Span));
        var sprites = new Dictionary<int, ObjectImage>();

        bool Holds(int entry) => entry < archive.RowCount && archive[entry].State != EntryState.Absent;

        void AddSprites(IEnumerable<int> entries, string what)
        {
            foreach (var entry in entries.Where(Holds))
            {
                sprites[entry] = TerrainGraphics.Entry(
                    archive,
                    entry,
                    what,
                    data => ObjectImages.From(SpriteFile.Read(data), palette)
                );
            }
        }

        AddSprites(Enumerable.Range(ObjectSprites.FirstEntry, ObjectSprites.EntryCount), "the sprite");
        AddSprites([ObjectSprites.CastleEntry], "the castle sprite");
        AddSprites([ObjectSprites.FlagEntry], "the flag sprite");
        AddSprites([ObjectSprites.WoodcutterEntry], "the woodcutter's hut sprite");
        AddSprites(ObjectSprites.BuildingEntries, "the building's sprite");
        AddSprites(Enumerable.Range(ObjectSprites.GoodsFirstEntry, ObjectSprites.GoodsCount), "the good's sprite");
        AddSprites(Enumerable.Range(ObjectSprites.BoatEntry(1), 7), "the growing boat's sprite");
        AddSprites(Enumerable.Range(ObjectSprites.WaterFirstEntry, ObjectSprites.WaterCount), "the water sprite");
        AddSprites(Enumerable.Range(ObjectSprites.FlagEntry + 1, ObjectSprites.FlagEntryCount - 1), "the flag sprite");
        AddSprites(Enum.GetValues<BuildMarker>().Select(ObjectSprites.MarkerEntry), "the build marker sprite");
        AddSprites(Enumerable.Range(FlameLists.FirstEntry, 16), "the flame sprite");
        AddSprites(Enumerable.Range(ObjectSprites.DistanceMarkFirstEntry, 16), "the distance mark sprite");
        AddSprites(
            Enumerable
                .Range(
                    ObjectSprites.CursorFirstEntry,
                    ObjectSprites.CursorLastEntry - ObjectSprites.CursorFirstEntry + 1
                )
                .Where(entry => !sprites.ContainsKey(entry)),
            "the road marker sprite"
        );
        AddSprites(BorderRules.Entries, "the border post sprite");

        var shadows = new Dictionary<int, ObjectImage>();
        var shadowed = Enumerable
            .Range(ObjectSprites.FirstEntry, ObjectSprites.EntryCount)
            .Append(ObjectSprites.CastleEntry)
            .Append(ObjectSprites.FlagEntry)
            .Append(ObjectSprites.WoodcutterEntry)
            .Concat(ObjectSprites.BuildingEntries)
            .Concat(Enumerable.Range(ObjectSprites.FlagEntry + 1, ObjectSprites.FlagEntryCount - 1));
        foreach (var entry in shadowed.Where(entry => Holds(entry + ShadowOffset)))
        {
            shadows[entry] = TerrainGraphics.Entry(
                archive,
                entry + ShadowOffset,
                "the shadow mask",
                data => ObjectImages.Shadow(MaskFile.Read(data), palette)
            );
        }

        if (
            sprites.Values.Select(image => image.Width).DefaultIfEmpty().Max() == 0
            || sprites.Values.Select(image => image.Height).DefaultIfEmpty().Max() == 0
        )
        {
            throw new InvalidDataException(
                $"{TerrainGraphics.ArchiveFile} holds no object sprite: entries {ObjectSprites.FirstEntry} to {ObjectSprites.FirstEntry + ObjectSprites.EntryCount - 1} are all absent"
            );
        }

        return new ObjectGraphics
        {
            SurfaceRgba = palette.Rgba(SurfaceIndex).ToArray(),
            Sprites = sprites,
            Shadows = shadows,
            Headroom = sprites.Values.Max(image => image.Height),
        };
    }
}
