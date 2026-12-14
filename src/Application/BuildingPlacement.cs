using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Simulation;

/// <summary>
/// Puts a building on a node with its flag south-east of it, as <c>Building_Place</c> (<c>0x449a63</c>) does
/// (<c>docs/rules/build-sites.md</c>, "Placing a building"): the player's command places a building site
/// (<see cref="PlaceSite"/>), and a layout's finished-building entry places a finished building (<see cref="PlaceFinished"/>),
/// as the original's mission start does (<c>0x41f2d2</c>). No command gives a finished building.
/// </summary>
public sealed class BuildingPlacement(
    RuleTables tables,
    Map map,
    StorageTable storages,
    FlagTable flags,
    BuildingTable buildings,
    GameHistory history,
    Causes causes,
    Removal removal,
    Territory territory,
    PlayerBlocks players
)
{
    /// <summary>The building types of the original that a placement builds, in the order of the game view's build panel: the types of the construction milestone, the six food buildings, the three military buildings, the four mines, the two smelters, the toolmaker, and the weaponsmith. A content set's own types come after them (<see cref="PlaceableOf"/>).</summary>
    public static IReadOnlyList<BuildingType> Types { get; } =
    [
        BuildingType.Woodcutter,
        BuildingType.Forester,
        BuildingType.Stonecutter,
        BuildingType.Sawmill,
        BuildingType.Fisher,
        BuildingType.Farm,
        BuildingType.PigFarm,
        BuildingType.Butcher,
        BuildingType.Mill,
        BuildingType.Baker,
        BuildingType.GuardHut,
        BuildingType.Watchtower,
        BuildingType.LargeCastle,
        BuildingType.GraniteMine,
        BuildingType.CoalMine,
        BuildingType.IronMine,
        BuildingType.GoldMine,
        BuildingType.IronSmelter,
        BuildingType.GoldSmelter,
        BuildingType.Toolmaker,
        BuildingType.Weaponsmith,
    ];

    /// <summary>
    /// The building types a placement builds for <paramref name="catalog"/>, in the order of the game view's build panel: the
    /// original's types (<see cref="Types"/>) the catalog holds, in their order, then every other building type of the catalog but the
    /// castle and the storehouse, in the order of their stable names. A type is the original's by its stable name, never by an original
    /// code, which no entry of a set's own has (INV-0014).
    /// </summary>
    public static IReadOnlyList<BuildingType> PlaceableOf(ContentCatalog catalog) =>
        [
            .. Types.Where(type => catalog.EntryOf(type) is not null),
            .. catalog
                .Buildings.Select(entry => new BuildingType { Name = entry.Name })
                .Where(type => !Types.Contains(type) && type != BuildingType.Castle && type != BuildingType.Storehouse),
        ];

    readonly HashSet<BuildingType> _placeable = [.. PlaceableOf(tables.Catalog)];

    /// <summary>
    /// Places a building site of <paramref name="type"/> on the node, with the needs and the height the original writes. Refused,
    /// with no change and no event, for a type no placement builds, before the castle stands, and where the node holds no site
    /// for the type's size or no room for its flag.
    /// </summary>
    public bool PlaceSite(BuildingType type, int x, int y, int player = 0) =>
        Place(type, x, y, finished: false, player);

    /// <summary>
    /// Places a finished building of <paramref name="type"/> on the node, as the mission start's placement leaves it: the same
    /// placement and checks as <see cref="PlaceSite"/>, then the building stands. A **stand-in** for what the original's
    /// finished building holds beyond that (its status bit 4 and progress word), so the digests of the M3 layouts stay.
    /// </summary>
    public bool PlaceFinished(BuildingType type, int x, int y, int player = 0)
    {
        // An economy player's finished building takes the placement of a site; only the setup's second party takes the seeding below
        // (the mission start, 0x41eeeb). A second party is not in the game (0x42055e), so it is tested before the in-game test.
        if (!players.IsSecondParty(player))
        {
            return players.IsInGame(player) && Place(type, x, y, finished: true, player);
        }

        // A second party's building: the mission start gives the nodes round its first building to the party before it places it
        // (0x41eeeb writes the owner bits of player 1 on the node and its six neighbors, 0x41f2d2 then judges the node for that player).
        // A node that has an owner keeps it, so the other party's land refuses the placement. The nodes the placement seeded go back
        // where it is refused. The second party has no castle, so none must stand.
        var seeded = new List<(int X, int Y)>();
        foreach (var (dx, dy) in Territory.BuildingNodes)
        {
            var (nx, ny) = ((x + dx) & (map.Size.Width - 1), (y + dy) & (map.Size.Height - 1));
            if (territory.Give(nx, ny, player))
            {
                seeded.Add((nx, ny));
            }
        }

        if (Place(type, x, y, finished: true, player))
        {
            return true;
        }

        foreach (var (nx, ny) in seeded)
        {
            territory.TakeBack(nx, ny);
        }

        return false;
    }

    bool Place(BuildingType type, int x, int y, bool finished, int player = 0)
    {
        if (!_placeable.Contains(type))
        {
            return false;
        }

        var size = tables.SizeOf(type);
        var width = map.Size.Width;
        var height = map.Size.Height;
        var flagX = (x + 1) & (width - 1);
        var flagY = (y + 1) & (height - 1);
        var flag = flags.SlotAt(flagX, flagY);
        var site =
            storages.Of(player).Castle is null && !players.IsSecondParty(player)
                ? default
                : BuildSite.Evaluate(tables, map, x, y, player, hasCastle: true, buildings);
        // A mine needs the mine site, a small type the site of a small or a large building or the castle, a large type the site of a
        // large one (the size table 0x42d307, as 0x42cf9d reads it at 0x42d207 to 0x42d24d). **Inferred:** the building takes either the flag standing south-east of
        // it (flag south-east), a road's bits on that node (road south-east), or nothing on or around it (free); the flag button takes the same
        // standings for its flag (on a road, road south-east, free of the flag's own node). The names of the standings and of every site class but the mine are inferred.
        var fits = size switch
        {
            BuildingSize.Mine => site.Site == SiteClass.Mine,
            BuildingSize.Small => site.Site.FitsSmall(),
            BuildingSize.Large => site.Site == SiteClass.Large,
            _ => false,
        };
        var withFlag = site.Node == NodeStanding.FlagSouthEast && flag >= 0 && buildings.OfFlag(flag) is null;
        if (!fits || !(withFlag || site.Node is NodeStanding.RoadSouthEast or NodeStanding.Free && !flags.IsFull))
        {
            return false;
        }

        // The placement (0x449a63) first moves the deposit of the building's node to the nodes around it, as it does for a flag's
        // node (0x449f58), before it writes the building's object and link, then puts the building's flag down on the south-east
        // node where none stands there, as the flag placement does (0x4422c5): the flag object and bit, the deposit moved, the
        // link to the new slot. A flag node of a road whose bits hold no two road directions fails before anything changes.
        if (!withFlag && site.Node == NodeStanding.RoadSouthEast)
        {
            removal.CheckSplit(map.Index(flagX, flagY));
        }

        FlagPlacement.MoveDeposit(map, x, y);
        if (!withFlag)
        {
            FlagPlacement.Apply(map, flagX, flagY, flags.NextSlot);
            flag = FlagSlots.Add(flags, history, flagX, flagY, player);
            history.RecordFlag(flag, EventType.PlaceFlag, causes.Command(history.FlagId(flag)));

            // A flag on a road's node splits the road (0x4662e2), before the building's mark at the flag is set below: the
            // mark (bit 4 of the flag's direction byte) is no road bit.
            if (site.Node == NodeStanding.RoadSouthEast)
            {
                removal.SplitRoad(map.Index(flagX, flagY), flag, causes.Command(history.FlagId(flag)));
            }
        }

        var node = map.Index(x, y);
        var slot = buildings.NextSlot;
        ref var buildingNode = ref map.At(node);
        buildingNode.Roads = buildingNode.Roads.With(1);
        buildingNode.LakeMark = true;
        buildingNode.Object = size == BuildingSize.Large ? MapObject.LargeHut : MapObject.Hut;
        buildingNode.LinkTo(slot);
        ref var flagNode = ref map.At(flagX, flagY);
        flagNode.Roads = flagNode.Roads.With(4);

        var needs = tables.NeedsOf(type);
        if (!finished)
        {
            // The placement (0x449a63) sets the flag's request words: the plank's class and the stone's class, each in the request
            // word the good class table gives it, at rank 0 until the building pass gives the site's requests their rank.
            foreach (var good in new[] { Good.Plank, Good.Stone })
            {
                if (tables.ClassOfGood(good) is { } asked)
                {
                    flags[flag].AskFor(asked.Word, asked);
                }
            }
        }

        buildings.Add(
            new Building(type, x, y, flag, constructing: !finished)
            {
                Player = player,
                // The progress word starts at 1 for the object code 2, a mine or a small building, and 0 for a large one, which waits to
                // be levelled (0x449c26).
                // A second party's finished building keeps the word as the mission start leaves it (0x449c26), where the finished buildings of player 0
                // stand-in for the digests of the M3 layouts.
                Progress =
                    finished && !players.IsSecondParty(player)
                        ? (ushort)0
                        : (ushort)(size == BuildingSize.Large ? 0 : 1),
                Site = finished
                    ? null
                    : new BuildingSite
                    {
                        Planks = needs.Planks,
                        Stones = needs.Stones,
                        TargetHeight = site.Height,
                    },
            }
        );

        if (finished && tables.DiggingOf(type) is not null)
        {
            // A finished mine's cycles start the history from the word the placement left.
            buildings[slot].MineHistory = MineHistory.FromWord(buildings[slot].Progress);
        }

        // The player's emergency program notes the first woodcutter, sawmill, and stonecutter it places (0x449ad1 to 0x449b54).
        players.Emergency(player).NotePlaced(type, slot);

        // A finished military building learns how near another party's land is as soon as it stands (0x45f402): the mission start's placement
        // ends in the territory update, whose rescan does it; a building no knight occupies yet scans on its own.
        if (finished && tables.Catalog.EntryOf(type) is { KnightRoom: > 0 })
        {
            territory.ScanEnemyDistance(buildings[slot]);
        }

        history.FillBuilding(slot);
        var cause = causes.Command(history.BuildingId(slot));
        if (cause.IsCommand)
        {
            causes.Placed(slot, cause);
        }

        history.RecordBuilding(slot, EventType.PlaceBuilding, cause, history.FlagId(flag).ToString());

        return true;
    }
}
