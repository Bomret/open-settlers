using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenSettlers.Adapters.Simulation;

/// <summary>What reading a layout gave: the layout, or the problems that kept it from loading.</summary>
public sealed record LayoutResult
{
    /// <summary>The layout; null when <see cref="Problems"/> is not empty.</summary>
    public required Layout? Layout { get; init; }

    /// <summary>One line per problem, each naming the file and the entry; empty when the layout loaded.</summary>
    public required IReadOnlyList<string> Problems { get; init; }
}

/// <summary>
/// A layout: the JSONC file that sets up a game in the game view (ADR 0009, <c>CONTEXT.md</c>). This type holds the
/// hand-drawn map and the seed of the game's random generator. The file is one object; each entry is a top-level key
/// and a key this type does not know is refused, so a later entry (the castle, flags, roads, buildings, settlers,
/// goods) is a new key that <see cref="Read"/> learns.
/// <list type="bullet">
/// <item><c>size</c> (required): a map size value the original offers, 1, 2, or 3 (<see cref="MapSize"/>).</item>
/// <item><c>seed</c> (required): the seed of the game's random generator, a string in the free-game screen form.</item>
/// <item><c>height</c> (required): one string for each row of the map, one character for each tile, <c>0</c>-<c>9</c>
/// and <c>a</c>-<c>v</c> for the heights 0 to 31.</item>
/// <item><c>terrain</c> (required): rows like <c>height</c>, one terrain letter for the upper triangle of each tile
/// (<see cref="TerrainLetters"/>).</item>
/// <item><c>terrainLower</c> (optional): the same for the lower triangle; each tile defaults to its upper terrain.</item>
/// <item><c>lakes</c> (optional): rows like <c>height</c>, one character for each tile, <c>.</c> or <c>L</c>; each <c>L</c> sets bit 6 of
/// the Flags layer on its tile, the mark <c>MapGen_FillLakes</c> sets, and the grid then replaces the derived rule
/// (<see cref="BuildMap"/>). A layout with no <c>lakes</c> gets the derived rule.</item>
/// <item><c>objects</c> (optional): a list of <c>{"x": column, "y": row, "code": 1 to 127}</c>, the original's object
/// codes, at most one for each tile.</item>
/// <item><c>castle</c> (optional): <c>{"x", "y"}</c>, the node of the castle, and optionally <c>"stockLevel"</c> and <c>"rate"</c>, its
/// player's start stock level and settler rate, each 0 to 40, <c>"stock"</c>, an object of good names and
/// counts the castle holds in place of its start stock, and <c>"settlers"</c>, an object of job names and counts that wait in it in
/// place of its 20 first settlers (engine stand-ins, <c>docs/rules/layouts.md</c>); <c>flags</c>: a list of
/// <c>{"x", "y"}</c>; <c>buildings</c>: a list of finished-building entries <c>{"type", "x", "y"}</c>, the type the
/// stable name of a building type the content set can place. The building stands finished as the original's mission start places one.
/// <c>docs/rules/layouts.md</c> states which buildings stand with their worker inside. <c>roads</c>: a list of <c>{"x", "y", "directions"}</c>, the flag the road starts at and one
/// direction, 0 to 5, for each step. Each of these entries takes <c>"player"</c>, 0 to 3 (0 by default), and <c>castle</c> also takes a
/// list, one castle for each player (<c>docs/rules/layouts.md</c>, "Players"). <see cref="Apply"/> builds these in the order the file lists them, key by key and
/// entry by entry.</item>
/// <item><c>settlers</c> (optional): entries in an entry state (<c>docs/rules/layouts.md</c>): a carrier on a land road or a boatman on a
/// water road, <c>{"job": "carrier", "state": "waiting-on-road", "x", "y", "direction"}</c> (or <c>"boatman"</c>) on the road that leaves
/// the flag at the node in the direction; <c>goods</c> (optional): <c>{"x", "y", "place", "good"}</c>, a good put on a place (0 to 7) of the
/// flag at the node.</item>
/// </list>
/// </summary>
public sealed class Layout
{
    /// <summary>
    /// The terrain letters, in the order of the terrain codes 0 to 15 (<c>docs/rules/map-form.md</c>): the letter at
    /// index <c>n</c> draws the terrain code <c>n</c>.
    /// </summary>
    public const string TerrainLetters = "wxyzbghijkpmnoqs";

    /// <summary>The height characters, in the order of the heights 0 to 31.</summary>
    public const string HeightCharacters = "0123456789abcdefghijklmnopqrstuv";

    /// <summary>The characters of the <c>lakes</c> grid: <c>.</c> leaves Flags bit 6 clear, <c>L</c> sets it.</summary>
    public const string LakeCharacters = ".L";

    readonly string[] _height;
    readonly string[] _terrain;
    readonly string[] _terrainLower;
    readonly string[]? _lakes;
    readonly IReadOnlyList<PlacedObject> _objects;
    readonly IReadOnlyList<LayoutStep> _steps;
    readonly string _file;

    internal Layout(
        string file,
        MapSize size,
        Seed seed,
        string[] height,
        string[] terrain,
        string[] terrainLower,
        string[]? lakes,
        IReadOnlyList<PlacedObject> objects,
        IReadOnlyList<LayoutStep> steps
    )
    {
        _file = file;
        _steps = steps;
        Size = size;
        Seed = seed;
        _height = height;
        _terrain = terrain;
        _terrainLower = terrainLower;
        _lakes = lakes;
        _objects = objects;
    }

    /// <summary>The size of the map.</summary>
    public MapSize Size { get; }

    /// <summary>The seed of the game's random generator.</summary>
    public Seed Seed { get; }

    /// <summary>
    /// Reads a layout from JSONC text (comments and trailing commas allowed). <paramref name="file"/> names the
    /// file in each problem; each problem line is <c>file: entry: reason</c>. A layout with any problem loads
    /// nothing. Never throws for the text it is given.
    /// </summary>
    public static LayoutResult Read(string jsonc, string file = "layout")
    {
        var reader = new LayoutReader(file);
        var layout = reader.Read(jsonc);

        return layout is not null && reader.Problems.Count == 0
            ? new LayoutResult { Layout = layout, Problems = [] }
            : new LayoutResult { Layout = null, Problems = reader.Problems };
    }

    /// <summary>
    /// Reads the layout file at <paramref name="path"/> like <see cref="Read"/>. A file that is missing or cannot be
    /// read, or an empty path, is a problem naming the path.
    /// </summary>
    public static LayoutResult ReadFile(string path)
    {
        if (path.Length == 0)
        {
            return new LayoutResult { Layout = null, Problems = ["'': file: the path is empty"] };
        }

        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return new LayoutResult { Layout = null, Problems = [$"{path}: file: cannot be read: {e.Message}"] };
        }

        return Read(text, path);
    }

    /// <summary>
    /// The setup of the game this layout plays on, read from the whole file before any entry applies: player 0, and each other player
    /// a castle, flag, road, or building entry names. A player with building entries and no castle entry is a second party; every other
    /// player has an economy. A castle entry gives its player the start stock level and the settler rate it names. A game made without the
    /// setup refuses the entries of the players it lacks.
    /// </summary>
    public GameStart Setup =>
        new()
        {
            Players =
            [
                SetupOf(0),
                .. _steps
                    .Select(step => step.Command.Player)
                    .Where(player => player != 0)
                    .Distinct()
                    .Order()
                    .Select(SetupOf),
            ],
        };

    /// <summary>
    /// Builds the castle, flags, roads, and buildings of the layout in the game, one entry at a time in the order the
    /// file lists them (key by key, entry by entry), as <see cref="Game.Enqueue"/> takes them at the game's tick: the
    /// effect of each entry is known before the next is queued. Returns null when every entry was built, or the
    /// problem <c>file: entry: reason</c> of the first entry the game refused, which stops the build. A refusal leaves
    /// the earlier entries in the game, so the caller shows nothing of it and starts no play on that game.
    /// </summary>
    public string? Apply(Game game) => LayoutBuilder.Apply(game, _steps, _file);

    /// <summary>
    /// Builds the map the layout draws, with the random generator at the state the map generator leaves it in for
    /// the layout's seed (<c>MapGen_Generate</c> loads the seed words and steps twice). The Height, Terrain, and
    /// Object layers hold what the layout draws, and these bytes are derived from them as the generator derives
    /// them:
    /// <list type="bullet">
    /// <item>bit 7 of the Object layer on each tile with a water triangle (<c>MapGen_MarkWaterAdjacent</c>, the
    /// generator's own rule, <see cref="MapGenerator.MarkWaterAdjacentTiles"/>);</item>
    /// <item>bit 6 of the Flags layer (<c>MapGen_FillLakes</c>): where the layout draws a <c>lakes</c> grid, on each tile the
    /// grid marks and on no other, so a layout matches the generator tile for tile; where it draws none, by the rule
    /// <see cref="MarkLakeMiddles"/> states, a superset of the generator's marks: every middle the generator marks is
    /// marked, and so is each water tile at height 0 whose six neighbors are at height 0 that the generator leaves
    /// unmarked.</item>
    /// </list>
    /// Not derived: the lake detail byte stays 0 (the generator draws it from the random generator, and a drawn
    /// map keeps the game's draws its own), and bit 6 of the Flags layer for a large object
    /// (<c>MapGen_ResolveObjectOverlap</c>), which needs the program's class table and which no rule reads yet; a
    /// <c>lakes</c> grid can mark it by hand.
    /// </summary>
    public Map BuildMap()
    {
        var map = new MapLayers(Size);
        var seed = Seed.ToMapSeed();
        map.Generator = new RandomGenerator
        {
            W0 = seed.W0,
            W1 = seed.W1,
            W2 = seed.W2,
        }
            .Step()
            .Step();
        var height = map.Bytes(MapLayer.Height);
        var terrain = map.Bytes(MapLayer.Terrain);
        var objects = map.Bytes(MapLayer.Object);
        for (var y = 0; y < Size.Height; y++)
        {
            for (var x = 0; x < Size.Width; x++)
            {
                var tile = map.Index(x, y);
                height[tile] = (byte)HeightCharacters.IndexOf(_height[y][x]);
                terrain[tile] = (byte)(
                    TerrainLetters.IndexOf(_terrain[y][x]) << 4 | TerrainLetters.IndexOf(_terrainLower[y][x])
                );
            }
        }

        foreach (var drawn in _objects)
        {
            objects[map.Index(drawn.X, drawn.Y)] = drawn.Code;
        }

        MapGenerator.MarkWaterAdjacentTiles(terrain, objects);
        if (_lakes is null)
        {
            MarkLakeMiddles(map);
        }
        else
        {
            var flags = map.Bytes(MapLayer.Flags);
            for (var y = 0; y < Size.Height; y++)
            {
                for (var x = 0; x < Size.Width; x++)
                {
                    if (_lakes[y][x] == 'L')
                    {
                        flags[map.Index(x, y)] |= 0x40;
                    }
                }
            }
        }

        return MapImporter.Import(map);
    }

    PlayerSetup SetupOf(int player)
    {
        var castle = _steps.FirstOrDefault(step =>
            step.Command.Kind == CommandKind.PlaceCastle && step.Command.Player == player
        );

        return new PlayerSetup
        {
            Player = player,
            // Player 0 is the person's: a building of it with no castle entry is refused where the layout is built.
            SecondParty =
                player != 0
                && castle is null
                && _steps.Any(step => step.Command.Kind == CommandKind.PlaceBuilding && step.Command.Player == player),
            Computer = castle?.Computer,
            StockLevel = castle?.StockLevel,
            SettlerRate = castle?.SettlerRate,
        };
    }

    // MapGen_FillLakes (0x422a0e): the generator marks the tiles of a lake (those it reaches by growing from a tile
    // whose six neighbors lie at or below the water level) with flag bit 6 and the ring around them without, and the
    // lake tiles end at height 0 with two water triangles. The state the generator marks from is not drawn: the ring
    // ends at height 0 as well, and MapGen_KeepMainLand drops land to height 0 without a mark. So the rule reads the
    // drawn bytes: a tile at height 0 whose two triangles are water and whose six neighbors, east, south-east, south,
    // west, north-west, and north, are at height 0 too. Against generated maps (LayoutTests) this marks every tile
    // the generator marks, and also tiles at height 0 that it leaves unmarked; a layout that draws the marks in its
    // lakes grid has no need of the rule.
    static void MarkLakeMiddles(MapLayers map)
    {
        var height = map.Bytes(MapLayer.Height);
        var terrain = map.Bytes(MapLayer.Terrain);
        var flags = map.Bytes(MapLayer.Flags);
        (int Dx, int Dy)[] around = [(1, 0), (1, 1), (0, 1), (-1, 0), (-1, -1), (0, -1)];
        for (var y = 0; y < map.Size.Height; y++)
        {
            for (var x = 0; x < map.Size.Width; x++)
            {
                var tile = map.Index(x, y);
                if (
                    (height[tile] & 0x1f) == 0
                    && terrain[tile] >> 4 < 4
                    && (terrain[tile] & 0xf) < 4
                    && around.All(step => (height[map.Index(x + step.Dx, y + step.Dy)] & 0x1f) == 0)
                )
                {
                    flags[tile] |= 0x40;
                }
            }
        }
    }
}
