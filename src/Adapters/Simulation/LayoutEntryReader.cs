using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace OpenSettlers.Adapters.Simulation;

// Reads the placed entries of a layout file: castle, flags, roads, buildings, settlers, and goods, each a step that
// LayoutBuilder puts in a game. Its problems go into the file reader's list.
sealed class LayoutEntryReader(LayoutProblems problems)
{
    void Fail(string entry, string reason) => problems.Fail(entry, reason);

    // The castle, flags, roads, buildings, settlers, and goods entries in the order the file holds them. Null when an entry is bad
    // or repeats an earlier one of its kind.
    public List<LayoutStep>? ReadSteps(JsonElement root, MapSize? size)
    {
        var steps = new List<LayoutStep>();
        var good = true;
        foreach (var property in root.EnumerateObject())
        {
            switch (property.Name)
            {
                case "castle" when property.Value.ValueKind == JsonValueKind.Array:
                    var castle = 0;
                    foreach (var entry in property.Value.EnumerateArray())
                    {
                        good &= ReadEntry($"castle[{castle++}]", entry, CommandKind.PlaceCastle, steps, size);
                    }

                    break;
                case "castle":
                    good &= ReadEntry("castle", property.Value, CommandKind.PlaceCastle, steps, size);
                    break;
                case "flags":
                    good &= ReadList(property, CommandKind.PlaceFlag, steps);
                    break;
                case "roads":
                    good &= ReadList(property, CommandKind.BuildRoad, steps);
                    break;
                case "buildings":
                    good &= ReadEntries(property, ReadBuilding, steps);
                    break;
                case "settlers":
                    good &= ReadEntries(property, ReadSettler, steps);
                    break;
                case "goods":
                    good &= ReadEntries(property, ReadGood, steps);
                    break;
            }
        }

        return good ? steps : null;
    }

    bool ReadList(JsonProperty property, int kind, List<LayoutStep> steps)
    {
        if (property.Value.ValueKind != JsonValueKind.Array)
        {
            Fail(property.Name, $"must be a list of {Shape(kind)}");

            return false;
        }

        var good = true;
        var index = 0;
        foreach (var entry in property.Value.EnumerateArray())
        {
            good &= ReadEntry($"{property.Name}[{index++}]", entry, kind, steps);
        }

        return good;
    }

    bool ReadEntries(
        JsonProperty property,
        Func<string, JsonElement, List<LayoutStep>, bool> read,
        List<LayoutStep> steps
    )
    {
        if (property.Value.ValueKind != JsonValueKind.Array)
        {
            Fail(property.Name, "must be a list");

            return false;
        }

        var good = true;
        var index = 0;
        foreach (var entry in property.Value.EnumerateArray())
        {
            good &= read($"{property.Name}[{index++}]", entry, steps);
        }

        return good;
    }

    const string BuildingShape =
        "{\"type\": a stable name, \"x\", \"y\", and for a military building optionally \"knights\": {\"knight-level-0\": 2}} "
        + "(the node of the building, finished with its flag south-east of it, with the castle's knights inside)";

    // A finished-building entry: the building stands finished at tick 0 as the original's mission start leaves a building
    // (0x41f2d2 places it through 0x449a63 and finishes it).
    bool ReadBuilding(string name, JsonElement entry, List<LayoutStep> steps)
    {
        if (entry.ValueKind != JsonValueKind.Object)
        {
            Fail(name, $"must be {BuildingShape}");

            return false;
        }

        var unknown = entry
            .EnumerateObject()
            .Select(p => p.Name)
            .FirstOrDefault(n => n is not ("type" or "x" or "y" or "knights" or "player"));
        if (unknown is not null)
        {
            Fail(name, $"unknown key {unknown}, a building is {BuildingShape}");

            return false;
        }

        if (!entry.TryGetProperty("type", out var typeEntry))
        {
            Fail(name, $"a building needs a \"type\": a building is {BuildingShape}");

            return false;
        }

        // The game's catalog is not known while the file is read: a name the catalog lacks, or a build-panel name, is refused when
        // the layout is built, with the names the game's content set knows.
        var type = new BuildingType
        {
            Name = typeEntry.ValueKind == JsonValueKind.String ? typeEntry.GetString() ?? "" : "",
        };
        var given = typeEntry.GetRawText();

        if (!Whole(entry, "x", out var x) || !Whole(entry, "y", out var y))
        {
            Fail(name, "x and y must each be a whole number");

            return false;
        }

        if (!ReadPlayer(name, entry, out var player))
        {
            return false;
        }

        Job[]? knights = null;
        if (entry.TryGetProperty("knights", out var knightsEntry) && !ReadKnights(name, knightsEntry, out knights))
        {
            return false;
        }

        var command = new Command
        {
            Tick = 0,
            Player = player,
            Kind = CommandKind.PlaceBuilding,
            X = x,
            Y = y,
            Building = type,
        };
        // The node is the key whatever the player: two buildings never share one.
        var repeated = steps.FirstOrDefault(step =>
            step.Command.Kind == CommandKind.PlaceBuilding && step.Command.X == x && step.Command.Y == y
        );
        if (repeated is not null)
        {
            Fail(name, $"repeats {repeated.Name}");

            return false;
        }

        steps.Add(
            new LayoutStep
            {
                Name = name,
                Command = command,
                Place = game => LayoutBuilder.PlaceBuilding(game, type, given, x, y, player, knights),
            }
        );

        return true;
    }

    // The player of an entry: 0 where the key is absent, else a whole number from 0 to 3 (the players of a game, docs/rules/layouts.md).
    bool ReadPlayer(string name, JsonElement entry, out int player)
    {
        player = 0;
        if (!entry.TryGetProperty("player", out var playerEntry))
        {
            return true;
        }

        if (
            playerEntry.ValueKind != JsonValueKind.Number
            || !playerEntry.TryGetInt32(out player)
            || player is < 0 or > 3
        )
        {
            Fail(name, $"player {playerEntry.GetRawText()} is no player of the game: the players are 0 to 3");

            return false;
        }

        return true;
    }

    // The entry states a settler starts in (docs/rules/layouts.md): each job with its states.
    const string SettlerShape =
        "{\"job\": \"carrier\" on a land road or \"boatman\" on a water road, \"state\": \"waiting-on-road\", \"x\", \"y\", "
        + "\"direction\"} (a flag of the road and the direction the road leaves it)";

    bool ReadSettler(string name, JsonElement entry, List<LayoutStep> steps)
    {
        if (entry.ValueKind != JsonValueKind.Object)
        {
            Fail(name, $"must be {SettlerShape}");

            return false;
        }

        string? Text(string key) =>
            entry.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;

        var job = Text("job");
        var state = Text("state");
        if (job is not ("carrier" or "boatman") || state != "waiting-on-road")
        {
            Fail(name, $"no entry state: a settler is {SettlerShape}");

            return false;
        }

        var unknown = entry
            .EnumerateObject()
            .Select(p => p.Name)
            .FirstOrDefault(n => n is not ("job" or "state" or "x" or "y") && n != "direction");
        if (unknown is not null)
        {
            Fail(name, $"unknown key {unknown}, a settler is {SettlerShape}");

            return false;
        }

        var direction = 0;
        if (
            !Whole(entry, "x", out var x)
            || !Whole(entry, "y", out var y)
            || !Whole(entry, "direction", out direction)
            || direction is < 0 or > 5
        )
        {
            Fail(name, "x, y, and a direction from 0 to 5 must be whole numbers");

            return false;
        }

        steps.Add(
            new LayoutStep
            {
                Name = name,
                Command = default,
                Place = game => game.PlaceCarrierOnRoad(x, y, direction, boatman: job == "boatman"),
            }
        );

        return true;
    }

    bool ReadGood(string name, JsonElement entry, List<LayoutStep> steps)
    {
        const string Shape = "{\"x\", \"y\", \"place\": 0 to 7, \"good\": a stable name}";
        if (entry.ValueKind != JsonValueKind.Object)
        {
            Fail(name, $"must be {Shape}");

            return false;
        }

        var unknown = entry
            .EnumerateObject()
            .Select(p => p.Name)
            .FirstOrDefault(n => n is not ("x" or "y" or "place" or "good"));
        if (unknown is not null)
        {
            Fail(name, $"unknown key {unknown}, a good is {Shape}");

            return false;
        }

        if (
            !Whole(entry, "x", out var x)
            || !Whole(entry, "y", out var y)
            || !Whole(entry, "place", out var place)
            || place is < 0 or > 7
            || !entry.TryGetProperty("good", out var named)
        )
        {
            Fail(name, $"must be {Shape}, x, y, and place whole numbers");

            return false;
        }

        // The game's catalog is not known while the file is read: a number or a name the catalog lacks is refused when the layout is
        // built, with the names the game's content set knows.
        var good = new Good { Name = named.ValueKind == JsonValueKind.String ? named.GetString() ?? "" : "" };
        var given = named.GetRawText();
        steps.Add(
            new LayoutStep
            {
                Name = name,
                Command = default,
                Place = game => LayoutBuilder.PlaceGood(game, good, given, x, y, place),
            }
        );

        return true;
    }

    static string Shape(int kind) =>
        kind == CommandKind.BuildRoad ? "{\"x\", \"y\", \"directions\"}" : "{\"x\", \"y\"}";

    // The size of the map bounds the settlers a castle names (null where the size is bad, and for every other entry).
    bool ReadEntry(string name, JsonElement entry, int kind, List<LayoutStep> steps, MapSize? size = null)
    {
        var road = kind == CommandKind.BuildRoad;
        var castle = kind == CommandKind.PlaceCastle;
        if (entry.ValueKind != JsonValueKind.Object)
        {
            Fail(name, $"must be {Shape(kind)}");

            return false;
        }

        var unknown = entry
            .EnumerateObject()
            .Select(p => p.Name)
            .FirstOrDefault(n =>
                n is not ("x" or "y" or "player")
                && !(road && n == "directions")
                && !(castle && n is "stock" or "stockLevel" or "rate" or "settlers" or "computer")
            );
        if (unknown is not null)
        {
            Fail(name, $"unknown key {unknown}, an entry is {Shape(kind)}");

            return false;
        }

        if (!Whole(entry, "x", out var x) || !Whole(entry, "y", out var y))
        {
            Fail(name, "x and y must each be a whole number");

            return false;
        }

        if (!ReadPlayer(name, entry, out var player))
        {
            return false;
        }

        if (
            castle
            && steps.FirstOrDefault(s => s.Command.Kind == CommandKind.PlaceCastle && s.Command.Player == player)
                is { } earlier
        )
        {
            Fail(name, $"player {player} has a castle already in {earlier.Name}");

            return false;
        }

        int[]? directions = null;
        if (road && !ReadDirections(name, entry, out directions))
        {
            return false;
        }

        Dictionary<Good, int>? stock = null;
        if (castle && entry.TryGetProperty("stock", out var stockEntry) && !ReadStock(name, stockEntry, out stock))
        {
            return false;
        }

        byte? stockLevel = null;
        byte? settlerRate = null;
        if (
            castle
            && (
                !ReadStartParameter(name, entry, "stockLevel", out stockLevel)
                || !ReadStartParameter(name, entry, "rate", out settlerRate)
            )
        )
        {
            return false;
        }

        ComputerPlayer? computer = null;
        if (
            castle
            && entry.TryGetProperty("computer", out var computerEntry)
            && !ReadComputer(name, computerEntry, player, out computer)
        )
        {
            return false;
        }

        Job[]? settlers = null;
        if (
            castle
            && entry.TryGetProperty("settlers", out var settlersEntry)
            && !ReadSettlers(name, settlersEntry, size, out settlers)
        )
        {
            return false;
        }

        var command = new Command
        {
            Tick = 0,
            Player = player,
            Kind = kind,
            X = x,
            Y = y,
            Directions = directions,
            Stock = stock,
            Settlers = settlers,
        };
        var repeated = steps.FirstOrDefault(step => step.Place is null && step.Command == command);
        if (repeated is not null)
        {
            Fail(name, $"repeats {repeated.Name}");

            return false;
        }

        steps.Add(
            new LayoutStep
            {
                Name = name,
                Command = command,
                Check = stock is null ? null : game => LayoutBuilder.StockRefusal(game, stock),
                Computer = computer,
                StockLevel = stockLevel,
                SettlerRate = settlerRate,
            }
        );

        return true;
    }

    // The highest start stock level and settler rate: the free-game screen's bars set 0 to 40 (0x46919a).
    const int HighestStartParameter = 40;

    // The castle's stockLevel or rate key: a whole number from 0 to 40, or null where the entry does not name it.
    bool ReadStartParameter(string name, JsonElement entry, string key, out byte? parameter)
    {
        parameter = null;
        if (!entry.TryGetProperty(key, out _))
        {
            return true;
        }

        if (!Whole(entry, key, out var value) || value is < 0 or > HighestStartParameter)
        {
            Fail(name, $"{key} must be a whole number from 0 to {HighestStartParameter}");

            return false;
        }

        parameter = (byte)value;

        return true;
    }

    // The castle's computer key (docs/rules/layouts.md, "Players"): {"character": 1 to 11, "intelligence": 0 to 40}. The player is a computer
    // player, as the original's player setup (0x42055e) marks a player by a character from 1 to 11. Only the players 1 to 3 can be one: player 0
    // is played by a person. An engine stand-in: the original takes both from the free game's player settings.
    bool ReadComputer(string name, JsonElement entry, int player, out ComputerPlayer? computer)
    {
        computer = null;
        if (entry.ValueKind != JsonValueKind.Object)
        {
            Fail(name, "computer must be {\"character\", \"intelligence\"}");

            return false;
        }

        var unknown = entry
            .EnumerateObject()
            .Select(p => p.Name)
            .FirstOrDefault(n => n is not ("character" or "intelligence"));
        if (unknown is not null)
        {
            Fail(name, $"computer: unknown key {unknown}, a computer is {{\"character\", \"intelligence\"}}");

            return false;
        }

        if (!Whole(entry, "character", out var character) || character is < Character.First or > Character.Last)
        {
            Fail(name, $"computer: character must be a whole number from {Character.First} to {Character.Last}");

            return false;
        }

        if (!Whole(entry, "intelligence", out var intelligence) || intelligence is < 0 or > Intelligence.Highest)
        {
            Fail(name, $"computer: intelligence must be a whole number from 0 to {Intelligence.Highest}");

            return false;
        }

        if (player == 0)
        {
            Fail(name, "computer: player 0 is played by a person, only the players 1 to 3 are computer players");

            return false;
        }

        computer = new ComputerPlayer
        {
            Character = new Character { Value = character },
            Intelligence = new Intelligence { Value = intelligence },
        };

        return true;
    }

    // The castle's stock key: an object of goods by stable name and counts, each a whole number from 0 to 50000 (the most a count
    // of StorageItem holds). Every good it does not name counts 0. An engine stand-in: the original has no such start.
    bool ReadStock(string name, JsonElement entry, out Dictionary<Good, int>? stock)
    {
        stock = null;
        if (entry.ValueKind != JsonValueKind.Object)
        {
            Fail(name, "stock must be an object of good names and counts, such as {\"grain\": 1}");

            return false;
        }

        var counts = new Dictionary<Good, int>();
        var good = true;
        foreach (var property in entry.EnumerateObject())
        {
            if (counts.ContainsKey(new Good { Name = property.Name }))
            {
                Fail(name, $"stock: {property.Name} is given twice");
                good = false;
            }
            else if (
                property.Value.ValueKind != JsonValueKind.Number
                || !property.Value.TryGetInt32(out var count)
                || count is < 0 or > 50000
            )
            {
                Fail(name, $"stock: {property.Name}: the count must be a whole number from 0 to 50000");
                good = false;
            }
            else
            {
                counts[new Good { Name = property.Name }] = count;
            }
        }

        stock = good ? counts : null;

        return good;
    }

    // The jobs with a stable name (Job.Ported) but the castle settler, by name: the jobs a castle's named settlers take.
    static readonly Dictionary<string, Job> JobsByName = Job
        .Ported.Where(job => job.Name != CastleSettlerName)
        .ToDictionary(job => job.Name);

    const string CastleSettlerName = "castle-settler";

    static readonly string JobNameList =
        string.Join(", ", JobsByName.Keys.SkipLast(1)) + ", or " + JobsByName.Keys.Last();

    // The castle's settlers key: an object of job names and counts, each count a whole number from 0, whose settlers wait in the
    // castle after its castle settler, each job's together in the order the file names them. With the castle settler they fit in
    // the settler table of the map's size less the one place the game keeps free (SettlerTable.IsFull). An engine stand-in.
    bool ReadSettlers(string name, JsonElement entry, MapSize? size, out Job[]? settlers)
    {
        settlers = null;
        if (entry.ValueKind != JsonValueKind.Object)
        {
            Fail(name, "settlers must be an object of job names and counts, such as {\"jobless\": 1}");

            return false;
        }

        var named = new List<Job>();
        var seen = new HashSet<string>();
        var good = true;
        foreach (var property in entry.EnumerateObject())
        {
            if (property.Name == CastleSettlerName)
            {
                Fail(
                    name,
                    $"settlers: {CastleSettlerName} is the castle's own settler, whom the castle always holds and no layout names"
                );
                good = false;
            }
            else if (!JobsByName.TryGetValue(property.Name, out var job))
            {
                Fail(name, $"settlers: {property.Name} is no job's name: a castle names {JobNameList}");
                good = false;
            }
            else if (!seen.Add(property.Name))
            {
                Fail(name, $"settlers: {property.Name} is given twice");
                good = false;
            }
            else if (
                property.Value.ValueKind != JsonValueKind.Number
                || !property.Value.TryGetInt32(out var count)
                || count < 0
            )
            {
                Fail(name, $"settlers: {property.Name}: the count must be a whole number from 0");
                good = false;
            }
            else if (size is null)
            {
                // A bad or missing size fails the load already; with no table to bound the count, no settlers are made.
                good = false;
            }
            else if (named.Count + (long)count + 1 > SettlerTable.SizeOf(size) - 1)
            {
                Fail(
                    name,
                    $"settlers: {named.Count + (long)count} settlers and the castle settler are more than the "
                        + $"{SettlerTable.SizeOf(size) - 1} the settler table holds"
                );
                good = false;
            }
            else
            {
                named.AddRange(Enumerable.Repeat(job, count));
            }
        }

        settlers = good ? [.. named] : null;

        return good;
    }

    // The knights key of a finished military building: an object of knight job names and counts, each count a whole number from 1,
    // whose knights go inside the building in the order the file names them, from the castle's own (docs/rules/territory.md). The
    // castle's knights and the building's room bound the count when the layout is built.
    bool ReadKnights(string name, JsonElement entry, out Job[]? knights)
    {
        knights = null;
        if (entry.ValueKind != JsonValueKind.Object || !entry.EnumerateObject().Any())
        {
            Fail(name, "knights must be an object of knight job names and counts, such as {\"knight-level-0\": 2}");

            return false;
        }

        var named = new List<Job>();
        var seen = new HashSet<string>();
        foreach (var property in entry.EnumerateObject())
        {
            if (!JobsByName.TryGetValue(property.Name, out var job) || job is not Knight)
            {
                Fail(name, $"knights: {property.Name} is no knight's job name: knights are {KnightNameList}");

                return false;
            }

            if (!seen.Add(property.Name))
            {
                Fail(name, $"knights: {property.Name} is given twice");

                return false;
            }

            if (
                property.Value.ValueKind != JsonValueKind.Number
                || !property.Value.TryGetInt32(out var count)
                || count < 1
            )
            {
                Fail(name, $"knights: {property.Name}: the count must be a whole number from 1");

                return false;
            }

            if (count > MostKnights)
            {
                Fail(
                    name,
                    $"knights: {property.Name}: {count} knights are more than the {MostKnights} that any building has room for"
                );

                return false;
            }

            named.AddRange(Enumerable.Repeat(job, count));
        }

        knights = [.. named];

        return true;
    }

    // The largest room a building has: the basic set's knight room is 1 to 15 (the knight count of an exported building is a nibble).
    const int MostKnights = 15;

    static readonly string KnightNameList = string.Join(
        ", ",
        JobsByName.Values.OfType<Knight>().Select(job => job.Name)
    );

    // The directions of a road: one or more whole numbers from 0 to 5. A bad list is a problem naming the entry.
    bool ReadDirections(string name, JsonElement entry, out int[]? directions)
    {
        directions = null;
        if (
            !entry.TryGetProperty("directions", out var list)
            || list.ValueKind != JsonValueKind.Array
            || list.GetArrayLength() == 0
            || list.EnumerateArray()
                .Any(d => d.ValueKind != JsonValueKind.Number || !d.TryGetInt32(out var v) || v is < 0 or > 5)
        )
        {
            Fail(name, "directions must be a list of one or more whole numbers from 0 to 5");

            return false;
        }

        directions = [.. list.EnumerateArray().Select(d => d.GetInt32())];

        return true;
    }

    public static bool Whole(JsonElement drawn, string key, out int value)
    {
        value = 0;

        return drawn.TryGetProperty(key, out var element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out value);
    }
}
