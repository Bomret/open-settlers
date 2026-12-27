using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition;

/// <summary>
/// Which sprite an object code draws (<c>docs/rules/map-objects.md</c>). The map drawing routine at <c>0x44d5b4</c>
/// subtracts 8 from the code and, below 24, picks a frame of an animation from a counter; the sprite entry is that
/// index plus 1250 (<c>Gfx_DrawObjectSprite</c>, <c>0x44da4d</c>).
/// </summary>
static class ObjectSprites
{
    /// <summary>The first code this view draws besides the flag; codes 2 to 7 draw through other routines (buildings).</summary>
    public const int FirstCode = 8;

    /// <summary>The last object code (7 bits).</summary>
    public const int LastCode = 127;

    /// <summary>The number of object sprite entries: those of codes 8 to 127.</summary>
    public const int EntryCount = LastCode - FirstCode + 1;

    /// <summary>The entry of code 8.</summary>
    public const int FirstEntry = 1250;

    /// <summary>
    /// The sprite entry of a finished castle (<c>docs/rules/castle.md</c>): the object number 178, which the draw
    /// routine of the building type <c>0xe0</c> (<c>0x44e329</c>, through the jump table at <c>0x44e3aa</c> and the
    /// stub at <c>0x44fd2f</c>) stores, plus the 1250 that <c>0x44da4d</c> adds to an object number.
    /// </summary>
    public const int CastleEntry = FirstEntry + 178;

    /// <summary>
    /// The sprite entry of a flag (object code 1, <c>docs/rules/flags.md</c>): <c>0x44db26</c> hands <c>0x44da4d</c> the
    /// object number 0x80, plus the animation frame (state <c>+0x206</c> shifted right 3, 2 bits; see <see cref="Entry"/>) and the top
    /// two bits of the node's object byte shifted right 4, which are clear on a flag node, and <c>0x44da4d</c> adds
    /// the 1250. <b>Inferred:</b> the colour offset of the top bits is not drawn: a flag on a node whose object byte
    /// has bit 7 set (a water triangle) takes 8 more in the original.
    /// </summary>
    public const int FlagEntry = FirstEntry + 0x80;

    /// <summary>The number of frames a flag waves through: entries <see cref="FlagEntry"/> to <see cref="FlagEntry"/> plus 3.</summary>
    public const int FlagFrames = 4;

    /// <summary>
    /// The number of flag entries of all four players: each player's <see cref="FlagFrames"/> frames follow those of the player before it
    /// (<c>docs/rules/flags.md</c>).
    /// </summary>
    public const int FlagEntryCount = 4 * FlagFrames;

    /// <summary>
    /// The sprite entry of the finished building of type 2, the woodcutter's hut (<c>docs/rules/woodcutting.md</c>): the
    /// draw routine of the type (<c>0x44e329</c>, the jump table at <c>0x44e3aa</c>, the stub at <c>0x44e63b</c>)
    /// stores the object number 168, plus the 1250. The type 1 reaches the stub at <c>0x44e62b</c> with 167.
    /// </summary>
    public const int WoodcutterEntry = FirstEntry + 168;

    /// <summary>
    /// The sprite entry of a building site that has not started and whose progress word is 0, a large building waiting to be
    /// levelled: the draw routine of a building under construction (<c>0x44e329</c>, the jump table at <c>0x44e3aa</c>, the common
    /// part from <c>0x44fa79</c>) tests the progress word and, where it is 0, stores the object number 144 (<c>0x44fa69</c>) and
    /// draws nothing else, plus the 1250.
    /// </summary>
    public const int SiteLargeEntry = FirstEntry + 144;

    /// <summary>
    /// The sprite entry of the base of a building site whose progress word is not 0, small or large (a large one once its ground is
    /// levelled): after the piles of the goods on site the draw routine stores the object number 145 (<c>0x44fbf9</c>), plus the 1250;
    /// the scaffold follows it (<see cref="SiteStages"/>).
    /// </summary>
    public const int SiteSmallEntry = FirstEntry + 145;

    /// <summary>
    /// The sprite entry of the scaffold a small building's site grows (<c>docs/rules/construction.md</c>): the common part of the draw routine
    /// for a building under construction picks the object at the building's type in the table at <c>0x44fcfe</c> (<c>0x44fc3d</c>), 186 for
    /// the types 2, 4, and 9, plus the 1250.
    /// </summary>
    public const int ScaffoldSmallEntry = FirstEntry + 186;

    /// <summary>The sprite entry of the scaffold the sawmill's site grows: the table at <c>0x44fcfe</c> holds the object 181 for the type 0x11.</summary>
    public const int ScaffoldLargeEntry = FirstEntry + 181;

    // The object of the scaffold of each type's site, from the table at 0x44fcfe (the emulator's peek of it prints one byte for each type 0 to
    // 0x17), and of its finished building, from the table at 0x44fd16: the types of the huts and the sawmill, then the six food types, the three military types, the storehouse, the four mines, the two smelters, the toolmaker, the weaponsmith, and the boat builder.
    static readonly Dictionary<BuildingType, (int Scaffold, int Finished)> Objects = new()
    {
        [BuildingType.Woodcutter] = (186, 168),
        [BuildingType.Stonecutter] = (186, 169),
        [BuildingType.Forester] = (186, 170),
        [BuildingType.Sawmill] = (181, 160),
        [BuildingType.Fisher] = (186, 167),
        [BuildingType.Farm] = (177, 154),
        [BuildingType.Butcher] = (184, 156),
        [BuildingType.PigFarm] = (177, 155),
        [BuildingType.Mill] = (187, 188),
        [BuildingType.Baker] = (183, 162),
        [BuildingType.GuardHut] = (186, 171),
        [BuildingType.Watchtower] = (179, 158),
        [BuildingType.LargeCastle] = (175, 152),
        [BuildingType.Storehouse] = (193, 192),
        [BuildingType.GraniteMine] = (185, 163),
        [BuildingType.CoalMine] = (185, 164),
        [BuildingType.IronMine] = (185, 165),
        [BuildingType.GoldMine] = (185, 166),
        [BuildingType.IronSmelter] = (182, 161),
        [BuildingType.GoldSmelter] = (180, 159),
        [BuildingType.Toolmaker] = (176, 153),
        [BuildingType.Weaponsmith] = (184, 157),
        [BuildingType.BoatBuilder] = (186, 174),
    };

    /// <summary>
    /// The sprite entries of the building types' sites and finished buildings, besides the castle's. They are the
    /// scaffolds, the two site bases, and the finished buildings of the huts, the sawmill, the food types, and the
    /// military types. They are also the finished buildings of the storehouse, the four mines, the two smelters, the
    /// toolmaker, the weaponsmith, and the boat builder.
    /// </summary>
    public static IEnumerable<int> BuildingEntries { get; } =
    [
        .. Objects
            .Values.SelectMany(objects => new[] { objects.Scaffold, objects.Finished })
            .Select(o => FirstEntry + o),
        SiteLargeEntry,
        SiteSmallEntry,
    ];

    /// <summary>The sprite entry of the scaffold of the site of <paramref name="type"/>, or null for a type the view draws none for.</summary>
    public static int? StageEntry(BuildingType type) =>
        Objects.TryGetValue(type, out var objects) ? FirstEntry + objects.Scaffold : null;

    /// <summary>The sprite entry of a layer of the site of <paramref name="type"/> (<see cref="SiteStages"/>), or null for none.</summary>
    public static int? SiteLayerEntry(SiteLayer layer, BuildingType type) =>
        layer switch
        {
            SiteLayer.Ground => SiteLargeEntry,
            SiteLayer.Base => SiteSmallEntry,
            SiteLayer.Stage => StageEntry(type),
            _ => FinishedEntry(type),
        };

    /// <summary>
    /// The sprite entry of the finished building of <paramref name="type"/>, or null for a type the view draws no sprite for.
    /// </summary>
    public static int? FinishedEntry(BuildingType type) =>
        type == BuildingType.Castle ? CastleEntry
        : Objects.TryGetValue(type, out var objects) ? FirstEntry + objects.Finished
        : null;

    /// <summary>The entry of the sprite of good 0; a good lying on a flag draws entry 320 plus the good (<c>0x44de9a</c>).</summary>
    public const int GoodsFirstEntry = 320;

    /// <summary>The number of good sprites the archive holds after <see cref="GoodsFirstEntry"/>: the original's 26 goods and the codes 0, 27 to 31.</summary>
    public const int GoodsCount = 32;

    /// <summary>The sprite entry of a good lying on a flag (<c>docs/rules/woodcutting.md</c>); a log is good 7, entry 327. The good's original
    /// code comes from its stable name (<see cref="GoodTables.CodeOf"/>); a good with no original code has no sprite, so null.
    /// <b>Inferred:</b> read from the decompile of <c>0x44de9a</c>; no emulator or debugger run of the draw confirms it.</summary>
    public static int? GoodEntry(Good good) => GoodTables.CodeOf(good) is { } code ? GoodsFirstEntry + code : null;

    /// <summary>
    /// The sprite entry of a boat builder's boat at its <paramref name="progress"/>, 1 to 7: the stub <c>0x44e64b</c> draws the object 174
    /// plus the progress through <c>0x44de9a</c>, which adds 320 (<c>docs/rules/boat-builder.md</c>, "The drawing"). The original draws no
    /// shadow for it.
    /// </summary>
    public static int BoatEntry(int progress) => GoodsFirstEntry + 174 + progress;

    /// <summary>The first sprite entry of the marks a military building flies, 182 plus 320.</summary>
    public const int DistanceMarkFirstEntry = 502;

    /// <summary>
    /// The sprite entry of the mark of an enemy distance at a phase of its waving: <c>0x44ecfc</c>, <c>0x44f6aa</c>, and <c>0x44f79a</c> draw
    /// the object 182 plus 4 times the two low bits of the building's status byte plus the clock's phase (the counter at <c>+0x206</c>
    /// shifted right by 3, masked to 0 to 3) through <c>0x44de9a</c>, which adds 320: the entries 502 to 517
    /// (<c>docs/rules/military-buildings.md</c>, "The drawing"). The original draws no shadow for them.
    /// </summary>
    public static int DistanceMarkEntry(int distance, int phase) =>
        DistanceMarkFirstEntry + 4 * (distance & 3) + (phase & 3);

    /// <summary>The sprite entry of the flag marker, the first of the four build markers.</summary>
    public const int MarkerFirstEntry = 367;

    /// <summary>
    /// The sprite entry of a build marker: <c>0x450d85</c> draws the marker 47 to 50 through <c>0x44de9a</c>, which adds 320,
    /// so the flag, mine, small, and large markers are the entries 367 to 370 (<c>docs/rules/build-sites.md</c>, "The
    /// build-site overlay"). The original draws no shadow for them.
    /// </summary>
    public static int MarkerEntry(BuildMarker marker) => MarkerFirstEntry + (int)marker;

    /// <summary>
    /// The first entry of the sprites the road cursor's words reach through <c>0x44de9a</c>, which adds 320. The range
    /// overlaps the goods (320 to 351) and the build markers (367 to 370); the loader decodes only its entries that no
    /// earlier range loads.
    /// </summary>
    public const int CursorFirstEntry = 321;

    /// <summary>The last of those sprites (<c>docs/rules/graphics-images.md</c>, "Transparent sprites").</summary>
    public const int CursorLastEntry = 372;

    /// <summary>
    /// The sprite entry of a road marker: <c>Road_UpdateCursor</c> (<c>0x44b6ce</c>) writes the word 44 for a blocked
    /// direction, 45 for the way back, and 39 plus the height difference for a slope, with no bound; the end mark is the
    /// word 32 (<b>inferred</b>); <c>0x450f6e</c> draws each word plus 320 (<c>docs/rules/roads.md</c>, "The road
    /// markers"). So a difference of 5 is the blocked mark's entry 364, as the original draws it.
    /// </summary>
    public static int RoadMarkerEntry(RoadMarker marker) =>
        marker.Kind switch
        {
            RoadMarkerKind.End => 352,
            RoadMarkerKind.Blocked => 364,
            RoadMarkerKind.WayBack => 365,
            _ => 359 + marker.Difference,
        };

    /// <summary>The first of the 16 water entries, drawn only over palette index 8 (<c>docs/rules/map-objects.md</c>).</summary>
    public const int WaterFirstEntry = 630;

    /// <summary>The number of water entries.</summary>
    public const int WaterCount = 16;

    /// <summary>
    /// The water entry of the tile with record index <paramref name="tile"/> (row times width plus column) at the frame
    /// counter <paramref name="counter"/>: <c>0x44ff59</c> takes the low word of the tile record's address masked with
    /// 0x3c, doubles it, flips it with 0xa8, adds the counter, shifts right 3 and keeps 4 bits. <b>Inferred:</b> the
    /// record table starts at an address whose bits 2 to 5 are clear, so the masked address is the tile index times 4.
    /// </summary>
    public static int WaterEntry(int tile, ushort counter) =>
        WaterFirstEntry + (((((tile * 4) & 0x3c) * 2 ^ 0xa8) + counter) >> 3 & 0xf);

    /// <summary>
    /// The sprite entry of a map object at the frame counter <paramref name="counter"/> (the game state's <c>+0x206</c>, the
    /// game clock in clock units), or null where the view draws none (a code of 2 to 7 or above 127; 0 is no object).
    /// Indexes 0 to 15 (codes 8 to 23) run through 8 frames and indexes 16 to 23 (codes 24 to 31) through 4, with the
    /// phase <c>(counter + index) &gt;&gt; 4</c> (<c>docs/rules/map-objects.md</c>). A flag waves through
    /// <see cref="FlagFrames"/> frames, <c>(counter &gt;&gt; 3) &amp; 3</c> (<c>0x44db26</c>), in the four frames after the first player's for
    /// each further <paramref name="player"/>.
    /// </summary>
    public static int? Entry(MapObject mapObject, ushort counter = 0, int player = 0)
    {
        var code = mapObject.Code;
        if (mapObject == MapObject.Flag)
        {
            // Inferred, read from the code and recorded by no emulator run, so no test pins it: the object number adds the top two bits of
            // the flag item's byte 3 shifted right by 4, the player Flag_Place stored there (0x4422c5) times 4, so each player has its
            // own four frames (0x44db26, docs/rules/flags.md).
            return FlagEntry + 4 * (player & 3) + ((counter >> 3) & (FlagFrames - 1));
        }

        if (code is < FirstCode or > LastCode)
        {
            return null;
        }

        var index = code - FirstCode;
        var phase = (counter + index) >> 4;
        index = index switch
        {
            < 16 => (index & 0x78) + (phase & 7),
            < 24 => (index & 0x7c) + (phase & 3),
            _ => index,
        };

        return FirstEntry + index;
    }
}
