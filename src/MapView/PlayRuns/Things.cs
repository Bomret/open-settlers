using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using OpenSettlers.Domain;

namespace OpenSettlers.MapView.PlayRuns;

/// <summary>
/// A thing (<c>CONTEXT.md</c>) as a <c>list</c> step shows it: its kind, its node, the raw values the engine holds for
/// it in the engine's form, and its name where the name table has one.
/// </summary>
public sealed record Thing
{
    /// <summary>The kind, such as <c>object</c>; a list orders by it first.</summary>
    public required string Kind { get; init; }

    /// <summary>The node's column.</summary>
    public required int X { get; init; }

    /// <summary>The node's row.</summary>
    public required int Y { get; init; }

    /// <summary>The raw values as a field name and its text, in the order a line shows them.</summary>
    public required IReadOnlyList<(string Field, string Value)> Values { get; init; }

    /// <summary>The name from the name table; null where it has none.</summary>
    public required string? Name { get; init; }

    /// <summary>The kind of a map object.</summary>
    public const string ObjectKind = "object";

    /// <summary>The map object as a thing: its code in hex, and its name where <paramref name="names"/> has one.</summary>
    public static Thing Of(PlacedObject mapObject, NameTable? names) =>
        new()
        {
            Kind = ObjectKind,
            X = mapObject.X,
            Y = mapObject.Y,
            Values = [("code", $"0x{mapObject.Code:x2}")],
            Name = names?.ObjectName(mapObject.Code),
        };

    /// <summary>The kind of a settler.</summary>
    public const string SettlerKind = "settler";

    /// <summary>The kind of a building.</summary>
    public const string BuildingKind = "building";

    /// <summary>The kind of a flag.</summary>
    public const string FlagKind = "flag";

    /// <summary>The kind of a road node.</summary>
    public const string RoadKind = "road";

    static string Hex(int value) => $"0x{value:x2}";

    /// <summary>The settler as a thing: every value the engine holds for it, and its job and state names where there are some.</summary>
    public static Thing Of(Settler settler, ContentCatalog catalog)
    {
        // The readout shows the original's own encoding of the settler beside the names (INV-0006).
        var raw = SettlerEncoder.Fields(settler, catalog);

        // A mode that is the exporter word of a good with no original code is a hash: the readout leaves it out and shows the good by
        // name (INV-0006).
        var codeless = GoodWords.IsCodelessWord(catalog, raw.Mode);

        return new()
        {
            Kind = SettlerKind,
            X = settler.X,
            Y = settler.Y,
            Values =
            [
                .. JobWords.HasCode(catalog, settler.Job)
                    ? new[] { ("job", JobWords.Of(catalog, settler.Job).ToString(CultureInfo.InvariantCulture)) }
                    : [],
                .. raw.State == SettlerEncoder.ConvertsState ? [] : new[] { ("state", Hex(raw.State)) },
                ("player", settler.Player.ToString(CultureInfo.InvariantCulture)),
                .. codeless ? [] : new[] { ("mode", Hex(raw.Mode)) },
                ("target", raw.Target.ToString(CultureInfo.InvariantCulture)),
                ("next", Hex(raw.Next)),
                ("heading", raw.Heading.ToString(CultureInfo.InvariantCulture)),
                ("frame", settler.Frame.ToString(CultureInfo.InvariantCulture)),
                ("timer", settler.Timer.ToString(CultureInfo.InvariantCulture)),
                ("stamp", raw.Stamp.ToString(CultureInfo.InvariantCulture)),
                .. CarriedGood(settler, catalog),
                .. AttackPhase(settler) is { } phase ? new[] { ("attack", phase) } : [],
                .. OpponentOf(settler) is { } opponent
                    ? new[] { ("opponent", opponent.ToString(CultureInfo.InvariantCulture)) }
                    : [],
            ],
            Name = SettlerName(settler, raw.State),
        };
    }

    // Where a knight sent to attack is: leaving its building (state 0x41), walking to the target's flag (0x35 with the attack purpose),
    // arrived there (0x34), or in a fight (0x2c to 0x33 at a flag, 0x36 to 0x40 in the field); null for any other settler.
    static string? AttackPhase(Settler settler) =>
        settler.Activity switch
        {
            LeavesToAttack => "leaving",
            WaitsOutStep { Then: KnightWalks { Trip.Purpose: Attacks } } => "leaving",
            KnightWalks { Trip.Purpose: Attacks } => "walking",
            AtEnemyFlag => "arrived",
            AttackerCalls
            or AttackerAwaits
            or DefenderComesOut
            or DefenderStands
            or DefenderFights
            or AttackerWon
            or Dying
            or WonField
            or ResumesWalk
            or WalkerInFight
            or MetInFight
            or Fights => "fighting",
            _ => null,
        };

    // The slot of the knight a fighting knight fights, where its activity holds it.
    static int? OpponentOf(Settler settler) =>
        settler.Activity switch
        {
            Fights fights => fights.Opponent,
            AttackerAwaits awaits => awaits.Defender,
            AttackerWon won => won.Defender,
            MetInFight met => met.Walker,
            _ => null,
        };

    static string? SettlerName(Settler settler, int state)
    {
        var name = string.Join(
            " ",
            new[] { settler.Job.Name, NameTable.StateName(state) }.Where(name => !string.IsNullOrEmpty(name))
        );

        return name.Length > 0 ? name : null;
    }

    /// <summary>
    /// The building as a thing: its raw type, never the walk's type index, and its raw status. A type with no original code shows its
    /// stable name alone, with no raw value beside it (INV-0006). A military building and the castle show their enemy distance; a
    /// military building also shows the knights it wants at that distance where <paramref name="military"/>, its player's settings, is given.
    /// </summary>
    public static Thing Of(Building building, ContentCatalog catalog, MilitarySettings? military = null)
    {
        List<(string, string)> values =
        [
            .. BuildingWords.HasCode(catalog, building.Type)
                ? new[] { ("type", Hex(BuildingWords.Of(catalog, building.Type))) }
                : [],
            ("player", building.Player.ToString(CultureInfo.InvariantCulture)),
            ("constructing", building.Constructing ? "true" : "false"),
            ("status", Hex(BuildingEncoder.Status(building))),
            ("flag", building.Flag.ToString(CultureInfo.InvariantCulture)),
            ("worker", BuildingEncoder.Worker(building).ToString(CultureInfo.InvariantCulture)),
        ];
        var entry = catalog.EntryOf(building.Type);
        if (entry is { KnightRoom: > 0 })
        {
            // A military building's knights inside and on their way (the high and the low nibble of its byte 8).
            values.AddRange([
                ("knights", building.Knights.Count.ToString(CultureInfo.InvariantCulture)),
                ("coming", building.KnightsComing.ToString(CultureInfo.InvariantCulture)),
                // The gold it holds and the gold on its way (the high and the low nibble of its byte 9).
                ("gold", (building.FillHigh >> 4).ToString(CultureInfo.InvariantCulture)),
                ("gold-coming", (building.FillHigh & 0xf).ToString(CultureInfo.InvariantCulture)),
            ]);
        }

        if (entry is { KnightRoom: > 0 } || building.Type == BuildingType.Castle)
        {
            values.Add(("distance", building.EnemyDistance.ToString(CultureInfo.InvariantCulture)));
        }

        if (building.UnderAttack)
        {
            values.Add(("under-attack", "true"));
        }

        if (entry is { KnightRoom: > 0 } && military is not null)
        {
            // The knights the building asks for: its room table at the occupation of the line at its enemy distance.
            values.Add(
                (
                    "wanted",
                    entry
                        .KnightsWantedAt(military.OccupationOf(building.EnemyDistance))
                        .ToString(CultureInfo.InvariantCulture)
                )
            );
        }

        if (building.Site is { } site)
        {
            values.AddRange([
                ("planks", site.Planks.ToString(CultureInfo.InvariantCulture)),
                ("stones", site.Stones.ToString(CultureInfo.InvariantCulture)),
                ("height", site.TargetHeight.ToString(CultureInfo.InvariantCulture)),
            ]);
        }

        return new Thing
        {
            Kind = BuildingKind,
            X = building.X,
            Y = building.Y,
            Values = values,
            Name = building.Type.Name,
        };
    }

    /// <summary>
    /// The things a <c>list</c> step shows: every thing of <paramref name="game"/> in the game view once a game runs,
    /// otherwise the map objects of <paramref name="map"/>; empty for no map.
    /// </summary>
    public static IReadOnlyList<Thing> Listed(bool gameView, Game? game, Map? map, NameTable? names) =>
        gameView && game is not null ? Of(game, names) : [.. (map?.Objects ?? []).Select(o => Of(o, names))];

    /// <summary>
    /// Every thing of the game: the map objects off the flags' and buildings' nodes, the settlers, the buildings and
    /// flags (a free slot shows none), and each road node once with the directions its roads leave in.
    /// </summary>
    public static IReadOnlyList<Thing> Of(Game game, NameTable? names)
    {
        var buildings = game
            .Buildings.Select((building, slot) => (building, slot))
            .Where(e => !e.building.IsFree)
            .ToList();
        var flags = game.Flags.Select((flag, slot) => (flag, slot)).Where(entry => !entry.flag.IsFree).ToList();
        var taken = buildings
            .Select(e => (e.building.X, e.building.Y))
            .Concat(flags.Select(entry => (entry.flag.X, entry.flag.Y)))
            .ToHashSet();

        return
        [
            .. game.Map.Objects.Where(o => !taken.Contains((o.X, o.Y))).Select(o => Of(o, names)),
            .. game.Settlers.Select((settler, slot) => Of(game, settler, slot)),
            .. buildings.Select(e => Of(game, e.building, e.slot)),
            .. flags.Select(entry => new Thing
            {
                Kind = FlagKind,
                X = entry.flag.X,
                Y = entry.flag.Y,
                Values =
                [
                    ("slot", entry.slot.ToString(CultureInfo.InvariantCulture)),
                    ("id", game.History.FlagId(entry.slot).ToString()),
                    .. GoodsOf(entry.flag),
                ],
                Name = null,
            }),
            .. RoadNodes(game)
                .Select(node => new Thing
                {
                    Kind = RoadKind,
                    X = node.Key.X,
                    Y = node.Key.Y,
                    Values = [("dirs", string.Join(",", node.Value))],
                    Name = null,
                }),
        ];
    }

    // A good is shown by its stable name, with no raw value beside it (INV-0006).
    static string GoodText(Good good) => good.Name;

    // The goods that lie on the places of a flag, named and in the order of the places, as one value; none where the flag holds none.
    static (string, string)[] GoodsOf(Flag flag)
    {
        var goods = flag.Places.Where(place => !place.IsEmpty).Select(place => GoodText(place.Good)).ToArray();

        return goods.Length == 0 ? [] : [("goods", string.Join(",", goods))];
    }

    // The good a settler carries, named, as one value; none where he carries none (a carrier with a load, the settler who steps out
    // with a good or puts it down). A carrier handing a good over shows it only where the good has no original code, since his raw mode
    // word is then left out (INV-0006); for an original good the mode word shows it.
    static (string, string)[] CarriedGood(Settler settler, ContentCatalog catalog) =>
        Load(settler, catalog) is { } good ? [("carrying", GoodText(good))] : [];

    static Good? Load(Settler settler, ContentCatalog catalog) =>
        settler.Activity switch
        {
            WalksRoad { Load: { Good.IsNone: false } load } => load.Good,
            HandsOver { Load: { Good.IsNone: false } load } when catalog.Require(load.Good).OriginalCode is null =>
                load.Good,
            StepsOutWithGood { Good.IsNone: false } stepping => stepping.Good,
            PutsDownGood { Good.IsNone: false } putting => putting.Good,
            _ => null,
        };

    // The settler with the ID of its slot, and the flag its state makes the target (state 0x42 waits next to it; state 2 walks to it
    // or along the road that leaves it, but not the walk home, which targets a storage). No other state is known to hold a flag
    // slot in the target.
    static Thing Of(Game game, Settler settler, int slot)
    {
        var thing = Of(settler, game.Tables.Catalog);
        var flag = settler.Activity switch
        {
            WaitsAtFlag waiting => FlagLink(game, waiting.Flag),
            Walks { Errand: not ToStorage } walking => FlagLink(game, walking.Errand.Flag),
            _ => null,
        };

        return thing with
        {
            Values =
            [
                .. thing.Values,
                ("id", game.History.SettlerId(slot).ToString()),
                .. flag is { } id ? [("flag-id", id)] : Array.Empty<(string, string)>(),
            ],
        };
    }

    // The building with the ID of its slot, and its flag and worker as IDs. A building that burns holds its countdown in the
    // worker word, so it has no worker link.
    static Thing Of(Game game, Building building, int slot)
    {
        var thing = Of(building, game.Tables.Catalog, game.Players.Military[building.Player]);
        var worker =
            !building.IsDemolishing && building.Worker is { } slotOfWorker && slotOfWorker < game.Settlers.Count
                ? slotOfWorker
                : (int?)null;
        var flag = FlagLink(game, building.Flag);

        return thing with
        {
            Values =
            [
                .. thing.Values,
                ("id", game.History.BuildingId(slot).ToString()),
                .. flag is { } flagId ? [("flag-id", flagId)] : Array.Empty<(string, string)>(),
                .. worker is { } standing
                    ? [("worker-id", game.History.SettlerId(standing).ToString())]
                    : Array.Empty<(string, string)>(),
                .. StorageValues(game, slot),
                // The knights the attack window offers player 0 against the building.
                .. game.AttackOffer(building.X, building.Y) is { } offer
                    ? [("attackable", offer.Offered.ToString(CultureInfo.InvariantCulture))]
                    : Array.Empty<(string, string)>(),
            ],
        };
    }

    // A storage building's stock, one field `stock:<good>` for each good of the catalog, and the count of settlers waiting in its item
    // (`waiting`); none for a building that holds no storage item.
    static (string, string)[] StorageValues(Game game, int buildingSlot)
    {
        var item = game.Storages.OfBuilding(buildingSlot);
        if (item is null)
        {
            return [];
        }

        var waiting = game.Settlers.Count(settler =>
            settler.Activity is WaitsInCastle { Storage: var storage } && storage == item.Slot
        );

        return
        [
            .. game.Tables.Catalog.Goods.Select(entry =>
                (
                    "stock:" + entry.Name,
                    item.Count(new Good { Name = entry.Name }).ToString(CultureInfo.InvariantCulture)
                )
            ),
            ("waiting", waiting.ToString(CultureInfo.InvariantCulture)),
        ];
    }

    // The ID of the flag in the slot, or null where no flag stands there.
    static string? FlagLink(Game game, int slot) =>
        slot >= 0 && slot < game.Flags.Count && !game.Flags[slot].IsFree ? game.History.FlagId(slot).ToString() : null;

    // The directions each road node's roads leave in: a road's steps run from its starting flag, each node holding the
    // way on and the way back; the ending flag holds the way back only.
    static Dictionary<(int X, int Y), SortedSet<int>> RoadNodes(Game game)
    {
        var nodes = new Dictionary<(int X, int Y), SortedSet<int>>();
        void Add((int X, int Y) node, int direction)
        {
            if (!nodes.TryGetValue(node, out var directions))
            {
                nodes[node] = directions = [];
            }

            directions.Add(direction);
        }

        var size = game.Map.Size;
        foreach (var road in game.Network.Roads)
        {
            var flag = game.Flags[road.FromSlot];
            var node = (flag.X, flag.Y);
            foreach (var direction in road.Directions)
            {
                Add(node, direction);
                var (dx, dy) = RoadBuilding.Steps[direction];
                node = ((node.X + dx + size.Width) % size.Width, (node.Y + dy + size.Height) % size.Height);
                Add(node, (direction + 3) % 6);
            }
        }

        return nodes;
    }

    /// <summary>The line of the thing: <c>&lt;kind&gt; &lt;column&gt;,&lt;row&gt; &lt;field&gt;=&lt;raw&gt; ... &lt;name&gt;</c>, no newline.</summary>
    public string Line()
    {
        var text = new StringBuilder();
        text.Append(Kind)
            .Append(' ')
            .Append(X.ToString(CultureInfo.InvariantCulture))
            .Append(',')
            .Append(Y.ToString(CultureInfo.InvariantCulture));
        foreach (var (field, value) in Values)
        {
            text.Append(' ').Append(field).Append('=').Append(value);
        }

        if (Name is not null)
        {
            text.Append(' ').Append(Name);
        }

        return text.ToString();
    }

    /// <summary>
    /// The text of a <c>.things.txt</c> file: one line for each thing, each ending in a newline, by kind, then row, then
    /// column, and by line text for things on one node; empty for no things.
    /// </summary>
    public static string File(IEnumerable<Thing> things) =>
        string.Concat(
            things
                .OrderBy(t => t.Kind, StringComparer.Ordinal)
                .ThenBy(t => t.Y)
                .ThenBy(t => t.X)
                .ThenBy(t => t.Line(), StringComparer.Ordinal)
                .Select(t => t.Line() + "\n")
        );
}
