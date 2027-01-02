using System;
using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.MapView.Drawing;

/// <summary>Where each generated object lies on the map (<c>docs/rules/map-objects.md</c>), as draw terms.</summary>
public static class ObjectDraws
{
    // The places of a flag's goods (bytes 0xc to 0x13 of the flag item) and where each is drawn, in pixels from the flag's
    // draw position (0x44db26 adds them to the node's x and y; 0x44de9a draws the good at the object's position). The
    // places 0 to 2 are drawn before the flag, the others after it.
    static readonly (int X, int Y)[] GoodPlaces =
    [
        (6, -4),
        (10, -2),
        (-4, -4),
        (10, 2),
        (-8, -2),
        (6, 4),
        (-8, 2),
        (-4, 4),
    ];

    const int GoodsBeforeFlag = 3;

    // The progress below which a building site takes the flames of an early site.
    const int EarlySiteProgress = 16000;

    /// <summary>
    /// The geometry of a flag for a click (<see cref="MapPicking.Pick"/>): the box of the History Edition's flag at its
    /// first animation step, 16 by 19 pixels with its top 18 above the node. It is the same under every graphics source
    /// so that a click names the same node, and so the same command, under each (INV-0009).
    /// </summary>
    public static MapPicking.PickBox FlagGeometry { get; } =
        new()
        {
            Width = 16,
            Height = 19,
            OffsetX = 0,
            OffsetY = -18,
        };

    /// <summary>The castles of players 1 to 3 that stand, which <c>Of</c> draws beside player 0's.</summary>
    public static List<Castle> OtherCastlesOf(Game game) =>
        [.. Enumerable.Range(1, Territory.Players - 1).Select(game.Players.CastleOf).OfType<Castle>()];

    /// <summary>How many players' castles stand: the view redraws when a castle is placed for any player.</summary>
    public static int CastleCount(Game game) => Enumerable.Range(0, Territory.Players).Count(game.Players.HasCastle);

    /// <summary>The goods that lie on the flags of a game, by the flag's node; a flag with no good is left out.</summary>
    public static Dictionary<(int X, int Y), IReadOnlyList<Good>> FlagGoodsOf(Game game) =>
        game
            .Flags.Where(flag => !flag.IsFree && flag.Places.Any(place => !place.IsEmpty))
            .ToDictionary(
                flag => (flag.X, flag.Y),
                flag => (IReadOnlyList<Good>)[.. flag.Places.Select(place => place.Good)]
            );

    /// <summary>
    /// The objects of a map in row-major order, which is the order the original paints them. A draw sits at its
    /// tile's node with the node's height taken off, where its roads meet (<c>docs/rules/map-objects.md</c>); the
    /// sprite's own header offsets apply where the sprite is drawn. Every object is a term, and a source that has no
    /// image for one draws nothing for it. Resources are no objects and are never drawn. With a
    /// <paramref name="castle"/>, it is drawn at its node, by the progress word of its building (the castle of <paramref name="buildings"/> on its node; <paramref name="otherCastles"/> are the castles of the other players, drawn the same way)
    /// while it is under construction. Each other building of <paramref name="buildings"/> is drawn likewise. An animated
    /// object draws its frame at the frame counter <paramref name="counter"/>. A building that burns is drawn with the
    /// <paramref name="flames"/> of its type right after it (ADR 0021), their phase taken from its countdown at the
    /// game's clock <paramref name="clock"/>; once the countdown has run out, nothing is drawn for it. A building is
    /// drawn where its type is one the placement builds for
    /// <paramref name="catalog"/>, the original's types where none is given. Only what stands on a node of
    /// <paramref name="area"/> is given; the whole map without one.
    /// </summary>
    public static List<ObjectTerm> Of(
        Map map,
        Castle? castle = null,
        IReadOnlyList<Building>? buildings = null,
        IReadOnlyDictionary<(int X, int Y), IReadOnlyList<Good>>? flagGoods = null,
        ushort counter = 0,
        ushort clock = 0,
        Func<BuildingType, bool, IReadOnlyList<Flame>>? flames = null,
        ContentCatalog? catalog = null,
        IEnumerable<Castle>? otherCastles = null,
        ViewArea? area = null
    )
    {
        var shown = area ?? ViewArea.Whole(map.Size);
        var standing = StandingOf(map, shown, castle, buildings, counter, clock, flames, catalog, otherCastles);
        var draws = new List<ObjectTerm>();
        for (var row = 0; row < map.Size.Height; row++)
        {
            foreach (var column in shown.Columns(row))
            {
                var node = map.At(column, row);
                if (!node.Object.Exists)
                {
                    continue;
                }

                var (x, y) = Camera.NodePosition(column, row);
                var top = y - node.Height * TerrainTriangles.HeightStep;
                var isFlag = node.Object == MapObject.Flag;
                var goods = isFlag ? flagGoods?.GetValueOrDefault((column, row)) : null;
                AddGoods(draws, goods, row, x, top, 0, GoodsBeforeFlag);
                draws.Add(
                    new MapObjectDraw
                    {
                        Row = row,
                        X = x,
                        Y = top,
                        Object = node.Object,
                        Step = counter,
                        // A flag has no player of its own: it stands on its player's land (the placement needs the node's owner), so the
                        // node's owner is the player Flag_Place stored in the flag (0x4422c5) and the colour reads.
                        Player = isFlag && !node.Owner.IsNobody ? node.Owner.PlayerNumber : 0,
                    }
                );
                AddGoods(draws, goods, row, x, top, GoodsBeforeFlag, GoodPlaces.Length);
            }

            if (standing.TryGetValue(row, out var buildingsOfRow))
            {
                draws.AddRange(buildingsOfRow);
            }
        }

        return draws;
    }

    // The castles and the buildings on the nodes of the area, by their row, each row's in the order they are drawn: after the objects of the row.
    static Dictionary<int, List<ObjectTerm>> StandingOf(
        Map map,
        ViewArea area,
        Castle? castle,
        IReadOnlyList<Building>? buildings,
        ushort counter,
        ushort clock,
        Func<BuildingType, bool, IReadOnlyList<Flame>>? flames,
        ContentCatalog? catalog,
        IEnumerable<Castle>? otherCastles
    )
    {
        var standing = new Dictionary<int, List<ObjectTerm>>();
        List<ObjectTerm> Row(int row) => standing.TryGetValue(row, out var draws) ? draws : standing[row] = [];

        // Every player's castle is drawn the same way: player 0's, then the castles of the other players.
        foreach (var placed in new[] { castle }.OfType<Castle>().Concat(otherCastles ?? []))
        {
            if (!area.Holds(placed.X, placed.Y))
            {
                continue;
            }

            // The castle is no map object; it is drawn at its node in the order of its row, after the objects of its
            // row. inferred: its alignment to the node is that of an object, which the image's own offsets then adjust.
            var (x, y) = Camera.NodePosition(placed.X, placed.Y);
            var height = map.At(placed.X, placed.Y).Height;
            Row(placed.Y)
                .Add(
                    new BuildingDraw
                    {
                        Row = placed.Y,
                        X = x,
                        Y = y - height * TerrainTriangles.HeightStep,
                        Type = BuildingType.Castle,
                        SiteProgress = CastleProgress(buildings, placed),
                    }
                );
        }

        // The buildings drawn are the types the placement builds for the game's catalog; the original's types where none is given.
        var placeable = catalog is null ? BuildingPlacement.Types : BuildingPlacement.PlaceableOf(catalog);
        foreach (
            var hut in buildings?.Where(building =>
                area.Holds(building.X, building.Y) && placeable.Contains(building.Type)
            )
                ?? []
        )
        {
            // A building that was taken down burns (docs/rules/removal.md). Its countdown runs down with the clock between
            // its turns, so the view derives it anew for each frame and writes no game state (INV-0016). Once the countdown
            // has run out, neither the building nor its flames are drawn.
            var countdown = hut.IsDemolishing ? hut.BurnLeft - ClockUnits.Since(clock, hut.Stamp) : 0;
            if (countdown < 0)
            {
                continue;
            }

            // A building is drawn like the castle: at its node in the order of its row. inferred: the alignment is that of an
            // object, as for the castle. A site is drawn by its progress word (0x44e329 reads it at 0x44fa7c).
            var (x, y) = Camera.NodePosition(hut.X, hut.Y);
            var height = map.At(hut.X, hut.Y).Height;
            var top = y - height * TerrainTriangles.HeightStep;
            var draws = Row(hut.Y);
            draws.Add(
                new BuildingDraw
                {
                    Row = hut.Y,
                    X = x,
                    Y = top,
                    Type = hut.Type,
                    SiteProgress = hut.Constructing ? hut.Progress : null,
                }
            );
            if (hut.IsDemolishing && flames is not null)
            {
                draws.AddRange(FlamesOf(hut, flames, countdown, hut.Y, x, top));
            }

            if (AttackCrossOf(hut, catalog, x, top) is { } cross)
            {
                draws.Add(cross);
            }

            if (DistanceMarkOf(hut, counter, x, top) is { } mark)
            {
                draws.Add(mark);
            }

            if (BoatOf(hut, x, top) is { } boat)
            {
                draws.Add(boat);
            }
        }

        return standing;
    }

    // The boat a boat builder's house holds, drawn beside it from byte 9 alone (0x44e64b): 10 pixels left of and 5 below where the house
    // is drawn (the emulator verb draw). Judged from the building's own state (INV-0016).
    static BoatDraw? BoatOf(Building hut, int x, int top) =>
        hut.BoatProgress == 0 || hut.Constructing
            ? null
            : new BoatDraw
            {
                Row = hut.Y,
                X = x - 10,
                Y = top + 5,
                Progress = hut.BoatProgress,
            };

    // The cross over a building the attack window offers knights against (docs/rules/military-attack.md): the building the launch takes as a
    // target (AttackLaunch.RuleOf, from the catalog's attack, INV-0014) for player 0, so any other player's building is the enemy's. Judged
    // from the building's own state and the catalog alone (INV-0016); no catalog means no cross. Its place is above the building's node.
    static AttackCrossDraw? AttackCrossOf(Building hut, ContentCatalog? catalog, int x, int top) =>
        catalog is not null && AttackLaunch.RuleOf(hut, 0, catalog) is not null
            ? new AttackCrossDraw
            {
                Row = hut.Y,
                X = x,
                Y = top - CrossRaise,
            }
            : null;

    // How far above a building's node its cross stands.
    const int CrossRaise = 40;

    // The mark a military building that holds knights flies on its flag, drawn right after the building (0x44ec2f, 0x44f5dd, 0x44f6b0): its place
    // is at an offset of the building's node for each of the three types, raised by the knights inside (the high nibble of byte 8, shifted right by
    // 3, 4, or 5 after the shift left by 4 that puts it in the high nibble), its image by the enemy distance and the phase of the clock's counter
    // (shifted right by 3, masked to 0 to 3). A building with no knight inside draws none. The offsets are in the engine's node position:
    // inferred, as the alignment of every object is.
    // simplicity: the offsets and the raise are the three stubs' own constants (0x44ec8f, 0x44f63d, 0x44f72d), and no catalog entry holds
    // a drawing fact for a military type, so a type the catalog adds flies no mark until its entry carries one. Upgrade path: a
    // per-entry mark placement the graphics source reads, as the flame placements are.
    static DistanceMarkDraw? DistanceMarkOf(Building hut, ushort counter, int x, int top)
    {
        if (hut.Constructing || hut.IsDemolishing || hut.Knights.Count == 0)
        {
            return null;
        }

        (int Dx, int Dy, int Raise)? place = hut.Type switch
        {
            var type when type == BuildingType.GuardHut => (-14, 2, hut.Knights.Count * 2),
            var type when type == BuildingType.Watchtower => (13, -18, hut.Knights.Count),
            var type when type == BuildingType.LargeCastle => (-12, -21, hut.Knights.Count / 2),
            _ => null,
        };
        if (place is not { } found)
        {
            return null;
        }

        return new DistanceMarkDraw
        {
            Row = hut.Y,
            X = x + found.Dx,
            Y = top + found.Dy - found.Raise,
            Distance = hut.EnemyDistance,
            Phase = (counter >> 3) & 3,
        };
    }

    // The flames of a burning building at its draw position, in the source's order. The first flame's phase follows the
    // countdown, and each further flame's is 3 more, modulo 8.
    static IEnumerable<FlameDraw> FlamesOf(
        Building hut,
        Func<BuildingType, bool, IReadOnlyList<Flame>> flames,
        int countdown,
        int row,
        int x,
        int y
    )
    {
        var phase = ((countdown >> 3) & 7) ^ 7;
        foreach (var flame in flames(hut.Type, hut.Constructing && hut.Progress < EarlySiteProgress))
        {
            yield return new FlameDraw
            {
                Row = row,
                X = x + flame.X,
                Y = y + flame.Y,
                Size = flame.Size,
                Phase = phase,
            };
            phase = (phase + 3) & 7;
        }
    }

    /// <summary>
    /// The water ripples of a map in row-major order: one on each tile with a water triangle, drawn by <c>0x44ff59</c> at the tile's horizontal field times 8 and its row's top plus 8, with no
    /// height. That is 16 pixels west of where an object of the tile at height 0 is drawn, so in the engine's layout the
    /// node's position less 16 in x. <b>Inferred:</b> the alignment, as for the objects. Only the tiles of <paramref name="area"/>
    /// are given; the whole map without one.
    /// </summary>
    public static List<WaterRipple> WaterOf(Map map, ushort counter, ViewArea? area = null)
    {
        var shown = area ?? ViewArea.Whole(map.Size);
        var draws = new List<WaterRipple>();
        for (var row = 0; row < map.Size.Height; row++)
        {
            foreach (var column in shown.Columns(row))
            {
                var tile = map.Index(column, row);
                if (map.At(tile).WaterTriangle)
                {
                    var (x, y) = Camera.NodePosition(column, row);
                    draws.Add(
                        new WaterRipple
                        {
                            Row = row,
                            X = x - 16,
                            Y = y,
                            Tile = tile,
                            Step = counter,
                        }
                    );
                }
            }
        }

        return draws;
    }

    // The castle under construction is drawn by its progress word (0x44fd2f jumps to 0x44fee2, docs/rules/construction.md), which its
    // building, the castle of the game's buildings on its node (the building slot of its player's storage), holds until it stands. Without
    // the game's buildings the castle is drawn whole.
    static ushort? CastleProgress(IReadOnlyList<Building>? buildings, Castle placed) =>
        buildings?.FirstOrDefault(building =>
            building.Type == BuildingType.Castle && building.X == placed.X && building.Y == placed.Y
        )
            is { Constructing: true } castle
            ? castle.Progress
            : null;

    static void AddGoods(List<ObjectTerm> draws, IReadOnlyList<Good>? goods, int row, int x, int y, int from, int to)
    {
        for (var place = from; place < to && goods is not null && place < goods.Count; place++)
        {
            if (!goods[place].IsNone)
            {
                draws.Add(
                    new GoodAtFlag
                    {
                        Row = row,
                        X = x + GoodPlaces[place].X,
                        Y = y + GoodPlaces[place].Y,
                        Good = goods[place],
                    }
                );
            }
        }
    }
}
