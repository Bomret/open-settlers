using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Adapters.Simulation;

/// <summary>
/// Writes the state of a settler, building, or flag as the original's named raw values, the form each event of the history
/// holds (ADR 0013, INV-0006): the fields in a fixed order, each a name and its number. It reads the game's lists, which the
/// game shares with it, and changes none.
/// </summary>
/// <param name="settlers">The settler list.</param>
/// <param name="buildings">The building list.</param>
/// <param name="flags">The flag list.</param>
/// <param name="catalog">The content catalog of the game: it gives each good its original code, or the word of the hash of its name.</param>
/// <param name="players">The players' military settings, which give a military building the knights it wants and mark a second party's building with its <c>player</c> field; none leaves both fields out.</param>
public sealed class SnapshotExporter(
    SettlerTable settlers,
    BuildingTable buildings,
    FlagTable flags,
    ContentCatalog catalog,
    PlayerBlocks? players = null
) : IThingSnapshots
{
    /// <inheritdoc/>
    public string GoodText(Good good) => GoodWords.Text(catalog, good);

    /// <summary>The building in the slot: its type, node, flag, status, worker, and fill, as the building table holds them.</summary>
    public ThingState Building(int slot)
    {
        var b = buildings[slot];
        List<(string, int)> fields =
        [
            ("type", BuildingWords.Of(catalog, b.Type)),
            ("constructing", b.Constructing ? 1 : 0),
            ("x", b.X),
            ("y", b.Y),
            ("flag", b.Flag),
            ("status", BuildingEncoder.Status(b)),
            ("worker", BuildingEncoder.Worker(b)),
            ("stamp", b.Stamp),
            ("fill", BuildingEncoder.Fill(b)),
            ("progress", BuildingEncoder.ProgressWord(b)),
        ];
        if (players?.IsSecondParty(b.Player) == true)
        {
            // A second party's building names its player; every other building keeps the fields of a game of one player.
            fields.Add(("player", b.Player));
        }

        var entry = catalog.EntryOf(b.Type);
        if (entry is { KnightRoom: > 0 })
        {
            // The knights inside (the high nibble of byte 8) and on their way (the low nibble): what a military building's readout shows.
            fields.AddRange([
                ("knights", b.Knights.Count),
                ("coming", b.KnightsComing),
                // The gold inside and on its way (the high and the low nibble of byte 9).
                ("gold", b.FillHigh >> 4),
                ("gold-coming", b.FillHigh & 0xf),
                ("distance", b.EnemyDistance),
            ]);
        }

        if (entry is { KnightRoom: > 0 } && players is not null)
        {
            // The knights the building asks for: its room table at the occupation of the line at its enemy distance.
            fields.Add(("wanted", entry.KnightsWantedAt(players.Military[b.Player].OccupationOf(b.EnemyDistance))));
        }

        if (b.Site is { } site)
        {
            fields.AddRange([("planks", site.Planks), ("stones", site.Stones), ("height", site.TargetHeight)]);
        }

        return new ThingState { Fields = fields };
    }

    /// <summary>The flag in the slot: its node, status byte, road bytes, and the goods on it.</summary>
    public ThingState Flag(int slot)
    {
        var flag = flags[slot];
        var fields = new List<(string, int)> { ("x", flag.X), ("y", flag.Y), ("status", FlagEncoder.Status(flag)) };
        for (var direction = 0; direction < Direction.Count; direction++)
        {
            fields.Add(($"road{direction}", FlagEncoder.RoadByte(flag.Side(direction))));
        }

        fields.AddRange(
            flag.Places.Select((place, index) => ($"good{index}", (int)FlagEncoder.GoodWord(place, catalog)))
        );

        return new ThingState { Fields = fields };
    }

    /// <summary>The settler in the slot: the fields of its table item.</summary>
    public ThingState Settler(int slot)
    {
        var s = settlers[slot];
        var raw = SettlerEncoder.Fields(s, catalog);
        return new ThingState
        {
            Fields =
            [
                ("job", JobWords.Of(catalog, s.Job)),
                ("state", raw.State),
                ("player", s.Player),
                ("mode", raw.Mode),
                ("target", raw.Target),
                ("next", raw.Next),
                ("heading", raw.Heading),
                ("frame", s.Frame),
                ("timer", s.Timer),
                ("stamp", raw.Stamp),
                ("x", s.X),
                ("y", s.Y),
            ],
        };
    }
}
