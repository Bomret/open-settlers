using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using OpenSettlers.Domain;

namespace OpenSettlers.MapView.PlayRuns;

/// <summary>
/// What a play run can observe of the map view: the camera's wrapped integer position, the zoom scale, and the seed
/// and size last applied. In the game view it also holds the game's tick count, the log count in player 0's first storage, and the count of
/// goods on each flag; its dump also gives the game's digest. A <c>dump</c> step writes it and an <c>expect</c> step checks
/// one field of it.
/// </summary>
public sealed record PlayState
{
    /// <summary>The camera's west-east position in map pixels.</summary>
    public required int CameraX { get; init; }

    /// <summary>The camera's north-south position in map pixels.</summary>
    public required int CameraY { get; init; }

    /// <summary>The zoom scale: screen pixels per map pixel.</summary>
    public required float Zoom { get; init; }

    /// <summary>The seed as applied, in the form it was given.</summary>
    public required string Seed { get; init; }

    /// <summary>The size value of the map.</summary>
    public required int Size { get; init; }

    /// <summary>The game's tick count; null in the map view.</summary>
    public long? Ticks { get; init; } = null;

    /// <summary>The log count in player 0's first storage, 0 while player 0 has no storage; null in the map view.</summary>
    public int? Logs { get; init; } = null;

    /// <summary>The count of goods on each flag that holds some, by the flag's node; a flag left out holds none. Null in the map view.</summary>
    public IReadOnlyDictionary<(int X, int Y), int>? FlagGoods { get; init; } = null;

    /// <summary>The things a <c>list</c> step writes; null lists none.</summary>
    public IReadOnlyList<Thing>? Things { get; init; } = null;

    /// <summary>The running game the named-thing steps read events from; null in the map view.</summary>
    public Game? Game { get; init; } = null;

    /// <summary>The plank count in player 0's first storage, 0 while player 0 has no storage; null in the map view.</summary>
    public int? Planks { get; init; } = null;

    /// <summary>The stone count in player 0's first storage, 0 while player 0 has no storage; null in the map view.</summary>
    public int? Stones { get; init; } = null;

    /// <summary>
    /// The count of each food good in player 0's first storage, in the order of <see cref="PlayFields.Food"/> (<c>Good.Foods</c>); null in the map view.
    /// </summary>
    public IReadOnlyList<int>? Food { get; init; } = null;

    /// <summary>The knights that wait in a storage, 0 while none waits; null in the map view.</summary>
    public int? Knights { get; init; } = null;

    /// <summary>The sword count in player 0's first storage; null in the map view.</summary>
    public int? Swords { get; init; } = null;

    /// <summary>The shield count in player 0's first storage; null in the map view.</summary>
    public int? Shields { get; init; } = null;

    /// <summary>The decimals zoom is written with and compared at.</summary>
    public const int ZoomDecimals = 4;

    /// <summary>
    /// The state as one <c>field=value</c> line per field, each ending in a newline. <see cref="PlayFields.All"/> comes first, and the game view adds
    /// <see cref="PlayFields.Game"/>. Where a game runs, these follow: a <see cref="PlayFields.Setting"/> line for each distribution and military
    /// setting, <see cref="PlayFields.Player"/>, <see cref="PlayFields.Phases"/>, a <see cref="PlayFields.ComputerOf"/> line for each computer player,
    /// <see cref="PlayFields.Winner"/>, and <see cref="PlayFields.Digest"/>. Last comes a <see cref="PlayFields.FlagGoods"/> line for each flag that holds
    /// goods, by row and then column.
    /// </summary>
    public string Dump()
    {
        var text = new StringBuilder();
        foreach (var field in Ticks is null ? PlayFields.All : [.. PlayFields.All, .. PlayFields.Game])
        {
            text.Append(field).Append('=').Append(Text(field)).Append('\n');
        }

        if (Game is not null)
        {
            foreach (var (setting, _) in DistributionSetting.All)
            {
                text.Append(PlayFields.SettingField(setting))
                    .Append('=')
                    .Append(Game.Settings.Word(setting))
                    .Append('\n');
            }

            foreach (var setting in MilitarySetting.All)
            {
                text.Append(PlayFields.Setting)
                    .Append(setting.Name)
                    .Append('=')
                    .Append(Game.Players.Military[0].Value(setting))
                    .Append('\n');
            }

            foreach (var field in PlayFields.Player)
            {
                text.Append(field).Append('=').Append(Text(field)).Append('\n');
            }

            text.Append(PlayFields.Phases).Append('=').Append(Game.Players.PhaseCount).Append('\n');
            for (var player = 0; player < Territory.Players; player++)
            {
                if (Game.Players.ComputerOf(player) is { } computer)
                {
                    text.Append(PlayFields.ComputerOf(player))
                        .Append("=character:")
                        .Append(computer.Character.Value)
                        .Append(",intelligence:")
                        .Append(computer.Intelligence.Value)
                        .Append(",executor:")
                        .Append(Game.Players.ExecutorState[player])
                        .Append('\n');
                }
            }

            text.Append(PlayFields.Winner).Append('=').Append(Text(PlayFields.Winner)).Append('\n');
            text.Append(PlayFields.Digest)
                .Append('=')
                .Append(Game.Digest().ToString("x16", CultureInfo.InvariantCulture))
                .Append('\n');
        }

        foreach (
            var ((x, y), count) in (FlagGoods ?? new Dictionary<(int, int), int>())
                .OrderBy(e => e.Key.Y)
                .ThenBy(e => e.Key.X)
        )
        {
            text.Append(PlayFields.FlagGoodsAt(x, y)).Append('=').Append(count).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>
    /// Checks an <c>expect</c> step; null when it holds, else the problem with expected and actual. A game field in the
    /// map view is a problem.
    /// </summary>
    public string? Check(ExpectStep expect)
    {
        if (Ticks is null && PlayFields.IsGame(expect.Field))
        {
            return $"expect {expect.Field}: the map view has no {expect.Field}, use --game-view";
        }

        var holds =
            expect.Field == PlayFields.Time ? HoldsAtTime(expect)
            : PlayFields.IsNumeric(expect.Field)
                ? Compare(Number(expect.Field), double.Parse(expect.Value, CultureInfo.InvariantCulture), expect)
            : Text(expect.Field) == expect.Value;

        return holds ? null : $"expect {expect.Field} {expect.Op} {expect.Value} failed: actual {Text(expect.Field)}";
    }

    /// <summary>
    /// Checks an <c>expect-at</c> step; null when a thing at the node matches, else the problem. A node outside the map
    /// and a kind the view cannot list are problems; a node that holds no match states what it holds.
    /// </summary>
    public string? Check(ExpectAtStep expect)
    {
        var step = $"expect-at {expect.Column} {expect.Row} {expect.What.Text}";
        if (Unlisted(expect.What) is { } unlisted)
        {
            return $"{step}: {unlisted}";
        }

        if (!MapSize.TryFromValue(Size, out var map, out _))
        {
            return $"{step}: the map size {Size} is not one the original offers";
        }

        if (expect.Column >= map.Width || expect.Row >= map.Height)
        {
            return $"{step}: the node is outside the {map.Width} by {map.Height} map";
        }

        var here = (Things ?? []).Where(t => t.X == expect.Column && t.Y == expect.Row).ToList();

        return here.Any(expect.What.Matches)
            ? null
            : $"{step} failed: the node holds {(here.Count == 0 ? "nothing" : string.Join("; ", here.Select(t => t.Line())))}";
    }

    /// <summary>
    /// Checks an <c>expect-count</c> step; null when the count of matching things holds, else the problem with the
    /// actual count. A kind the view cannot list is a problem.
    /// </summary>
    public string? Check(ExpectCountStep expect)
    {
        var step = $"expect-count {expect.What.Text} {expect.Op} {expect.Count}";
        if (Unlisted(expect.What) is { } unlisted)
        {
            return $"{step}: {unlisted}";
        }

        var actual = (Things ?? []).Count(expect.What.Matches);

        return Compare(actual, expect.Count, expect.Op) ? null : $"{step} failed: actual {actual}";
    }

    // The map view lists map objects only, so a count of any other kind would pass for the wrong reason; with no catalog it cannot tell a
    // building type's name from a misspelled one, so it names the text as either. In the game view a building type's name is checked
    // against the game's catalog.
    string? Unlisted(ThingSelector what) =>
        Ticks is null && what.UnlistedInMapView is { } kind
            ? (what.NamesBuildingType ? $"unknown name or building type '{kind}': " : "")
                + $"the map view cannot list {kind}, use --game-view"
            : what.Unknown(Game?.Tables.Catalog);

    double Number(string field) =>
        field switch
        {
            PlayFields.CameraX => CameraX,
            PlayFields.CameraY => CameraY,
            PlayFields.Zoom => Math.Round(Zoom, ZoomDecimals),
            PlayFields.Size => Size,
            PlayFields.Ticks => Ticks ?? throw new InvalidOperationException("the map view has no ticks"),
            PlayFields.Logs => Logs ?? throw new InvalidOperationException("the map view has no logs"),
            PlayFields.Planks => Planks ?? throw new InvalidOperationException("the map view has no planks"),
            PlayFields.Stones => Stones ?? throw new InvalidOperationException("the map view has no stones"),
            PlayFields.Knights => Knights ?? throw new InvalidOperationException("the map view has no knights"),
            PlayFields.Swords => Swords ?? throw new InvalidOperationException("the map view has no swords"),
            PlayFields.Shields => Shields ?? throw new InvalidOperationException("the map view has no shields"),
            _ when Array.IndexOf(PlayFields.Food, field) is >= 0 and var food => Food?[food]
                ?? throw new InvalidOperationException($"the map view has no {field}"),
            PlayFields.Morale => (Game ?? throw new InvalidOperationException("no game runs")).Players.Morale[0].Value,
            PlayFields.GoldTotal => (Game ?? throw new InvalidOperationException("no game runs")).Players.GoldTotal[0],
            PlayFields.Strength => (Game ?? throw new InvalidOperationException("no game runs")).Players.Strength[0],
            _ when PlayFields.StockOf(field) is { } named => StockCount(named),
            _ when PlayFields.SettingOf(field) is { } setting => (
                Game ?? throw new InvalidOperationException("no game runs")
            ).Settings.Word(setting),
            _ when PlayFields.MilitarySettingOf(field) is { } military => (
                Game ?? throw new InvalidOperationException("no game runs")
            )
                .Players.Military[0]
                .Value(military),
            _ when PlayFields.FlagRankNode(field) is { } at => (
                Game ?? throw new InvalidOperationException("no game runs")
            )
                .Flags.Where(flag => flag.X == at.X && flag.Y == at.Y)
                .Select(flag => (double)flag.RequestOf(RequestWord.First).Rank)
                .FirstOrDefault(),
            _ when PlayFields.FlagNode(field) is { } node => FlagGoods?.GetValueOrDefault(node)
                ?? throw new InvalidOperationException("the map view has no flag goods"),
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, "no numeric play field"),
        };

    // The count in player 0's first storage of the good a stock field names; a name that is no good of the content set is a problem of the script.
    double StockCount(string name)
    {
        var game = Game ?? throw new InvalidOperationException("no game runs");
        var good = new Good { Name = name };
        if (!game.Tables.Catalog.Goods.Any(entry => entry.Name == name))
        {
            throw new InvalidOperationException($"'{name}' is no good of the content set");
        }

        return game.Storages.Of(0).Count(good);
    }

    // The game time of the ticks against the step's game time, in whole centiseconds, so a bound between two ticks compares
    // exactly as written.
    bool HoldsAtTime(ExpectStep expect)
    {
        var actual =
            (Ticks ?? throw new InvalidOperationException("the map view has no time")) * GameTime.CentisecondsPerTick;

        return Compare(actual.CompareTo(expect.TimeCentiseconds), 0, expect.Op);
    }

    string Text(string field) =>
        field switch
        {
            PlayFields.Seed => Seed,
            PlayFields.Time => GameTime
                .Of(Ticks ?? throw new InvalidOperationException("the map view has no time"))
                .ToString(),
            PlayFields.Winner => (Game ?? throw new InvalidOperationException("no game runs")).Winner?.ToString(
                CultureInfo.InvariantCulture
            ) ?? "none",
            PlayFields.Digest => (Game ?? throw new InvalidOperationException("no game runs"))
                .Digest()
                .ToString("x16", CultureInfo.InvariantCulture),
            PlayFields.Zoom => Zoom.ToString($"F{ZoomDecimals}", CultureInfo.InvariantCulture),
            _ => Number(field).ToString(CultureInfo.InvariantCulture),
        };

    static bool Compare(double actual, double wanted, ExpectStep expect)
    {
        if (expect.Field == PlayFields.Zoom)
        {
            wanted = Math.Round(wanted, ZoomDecimals);
        }

        return Compare(actual, wanted, expect.Op);
    }

    internal static bool Compare(double actual, double wanted, string op) =>
        op switch
        {
            "<" => actual < wanted,
            "<=" => actual <= wanted,
            ">=" => actual >= wanted,
            ">" => actual > wanted,
            _ => actual == wanted,
        };
}

/// <summary>The fields of a <see cref="PlayState"/>, as <c>dump</c> and <c>expect</c> name them.</summary>
public static class PlayFields
{
    /// <summary>The camera's x.</summary>
    public const string CameraX = "camera-x";

    /// <summary>The camera's y.</summary>
    public const string CameraY = "camera-y";

    /// <summary>The zoom scale.</summary>
    public const string Zoom = "zoom";

    /// <summary>The seed.</summary>
    public const string Seed = "seed";

    /// <summary>The size value.</summary>
    public const string Size = "size";

    /// <summary>The game's tick count, in the game view only.</summary>
    public const string Ticks = "ticks";

    /// <summary>
    /// The game time of the game's tick count, in the game view only. It is written, read, and compared as a game time
    /// (<see cref="GameTime"/>), never as a number.
    /// </summary>
    public const string Time = "time";

    /// <summary>The log count in player 0's first storage, in the game view only.</summary>
    public const string Logs = "logs";

    /// <summary>The plank count in player 0's first storage, in the game view only.</summary>
    public const string Planks = "planks";

    /// <summary>The stone count in player 0's first storage, in the game view only.</summary>
    public const string Stones = "stones";

    /// <summary>The knights that wait in a storage, in the game view only.</summary>
    public const string Knights = "knights";

    /// <summary>The sword count in player 0's first storage, in the game view only.</summary>
    public const string Swords = "swords";

    /// <summary>The shield count in player 0's first storage, in the game view only.</summary>
    public const string Shields = "shields";

    /// <summary>
    /// The game's digest (<c>Game.Digest()</c>) as 16 hex digits, in the game view's dump after the last game field. An
    /// <c>expect</c> step compares it as text and takes only <c>=</c>.
    /// </summary>
    public const string Digest = "digest";

    /// <summary>
    /// The number of the player who won the game, or <c>none</c> (<c>Game.Winner</c>), in the game view where a game runs; the dump lists it before
    /// <see cref="Digest"/>. An <c>expect</c> step compares it as text and takes only <c>=</c>.
    /// </summary>
    public const string Winner = "winner";

    /// <summary>Player 0's morale as the last phase routine wrote it (<c>Players.Morale</c>, the word <c>+0x184</c>), in the game view where a game runs.</summary>
    public const string Morale = "morale";

    /// <summary>Player 0's gold total as the last phase routine wrote it (<c>Players.GoldTotal</c>, the word <c>+0x188</c>), in the game view where a game runs.</summary>
    public const string GoldTotal = "gold-total";

    /// <summary>Player 0's knight strength (<c>Players.Strength</c>, the dword <c>+0x11a</c>), in the game view where a game runs.</summary>
    public const string Strength = "strength";

    /// <summary>The phases of the game's pass cycle, 33 or 49 (<c>Players.PhaseCount</c>, the state's word <c>+0x286</c>), listed in the game view's dump after the player's fields.</summary>
    public const string Phases = "phases";

    /// <summary>
    /// The field of the computer player <paramref name="player"/>: <c>computer-N</c>, whose value gives its character, its intelligence, and its executor
    /// state. The dump lists one for each computer player, after <see cref="Phases"/>, and none for another player.
    /// </summary>
    public static string ComputerOf(int player) => $"computer-{player}";

    /// <summary>The fields of player 0's block, which a dump lists after the military settings where a game runs.</summary>
    public static readonly string[] Player = [Morale, GoldTotal, Strength];

    /// <summary>Every field of both views, in the order a dump lists them.</summary>
    public static readonly string[] All = [CameraX, CameraY, Zoom, Seed, Size];

    /// <summary>
    /// The counts in player 0's first storage of the food goods 1 to 6 (<c>Good.Foods</c>: fish, pig, meat, grain, flour, bread), in the game view only.
    /// The field of the pig is <c>pigs</c>. The stock bar writes each field's word with a capital.
    /// </summary>
    public static readonly string[] Food = ["fish", "pigs", "meat", "grain", "flour", "bread"];

    /// <summary>The fields the game view dumps after <see cref="All"/>: the ticks and their game time, the log, plank, and stone counts, then <see cref="Food"/>, then the knights, swords, and shields.</summary>
    public static readonly string[] Game = [Ticks, Time, Logs, Planks, Stones, .. Food, Knights, Swords, Shields];

    /// <summary>
    /// The start of the field of a flag's goods, in the game view only: <c>flag-goods:&lt;column&gt;,&lt;row&gt;</c> is the
    /// count of goods on the flag at that node, 0 where none lie there.
    /// </summary>
    public const string FlagGoods = "flag-goods:";

    /// <summary>The field of the goods on the flag at the node.</summary>
    public static string FlagGoodsAt(int x, int y) => $"{FlagGoods}{x},{y}";

    /// <summary>The node a <see cref="FlagGoods"/> field names; null for any other field.</summary>
    public static (int X, int Y)? FlagNode(string field) => NodeOf(field, FlagGoods);

    /// <summary>
    /// The start of the field of a flag's request rank, in the game view only: <c>flag-rank:&lt;column&gt;,&lt;row&gt;</c> is the rank of the
    /// first request word of the flag at that node (<see cref="Flag.RequestOf"/>), 0 where no flag stands there or it asks for nothing. A
    /// building site's flag holds its plank request there.
    /// </summary>
    public const string FlagRank = "flag-rank:";

    /// <summary>The node a <see cref="FlagRank"/> field names; null for any other field.</summary>
    public static (int X, int Y)? FlagRankNode(string field) => NodeOf(field, FlagRank);

    static (int X, int Y)? NodeOf(string field, string prefix)
    {
        if (!field.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var parts = field[prefix.Length..].Split(',');
        return
            parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var x)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var y)
            ? (x, y)
            : null;
    }

    /// <summary>
    /// The start of the field of a distribution setting, in the game view only: <c>setting:&lt;name&gt;</c> is the setting's word
    /// (<see cref="DistributionSettings.Word"/>), <c>setting:coal-mine-food</c> for example.
    /// </summary>
    public const string Setting = "setting:";

    /// <summary>The field of the distribution setting.</summary>
    public static string SettingField(DistributionSetting setting) => Setting + setting.Name;

    /// <summary>The setting a <see cref="Setting"/> field names; null for any other field and for a name that is no setting's.</summary>
    public static DistributionSetting? SettingOf(string field) =>
        field.StartsWith(Setting, StringComparison.Ordinal) ? DistributionSetting.Named(field[Setting.Length..]) : null;

    /// <summary>
    /// The military setting a <see cref="Setting"/> field names (<c>setting:front-line-occupation</c>), whose value is the setting's value
    /// (<see cref="MilitarySettings.Value"/>); null for any other field and for a name that is no military setting's.
    /// </summary>
    public static MilitarySetting? MilitarySettingOf(string field) =>
        field.StartsWith(Setting, StringComparison.Ordinal) ? MilitarySetting.Named(field[Setting.Length..]) : null;

    /// <summary>
    /// The start of the field of the count of a good in player 0's first storage, in the game view only: <c>stock:&lt;name&gt;</c> is the count of the good the
    /// stable name names (<c>stock:iron</c>, <c>stock:coal</c>), whatever the good is.
    /// </summary>
    public const string Stock = "stock:";

    /// <summary>The good name a <see cref="Stock"/> field holds; null for any other field and for an empty name.</summary>
    public static string? StockOf(string field) =>
        field.StartsWith(Stock, StringComparison.Ordinal) && field.Length > Stock.Length ? field[Stock.Length..] : null;

    /// <summary>Whether an <c>expect</c> step can name the field.</summary>
    public static bool IsKnown(string field) => All.Contains(field) || IsGame(field);

    /// <summary>Whether the field belongs to the game view only.</summary>
    public static bool IsGame(string field) =>
        Game.Contains(field)
        || Player.Contains(field)
        || field == Winner
        || field == Digest
        || FlagNode(field) is not null
        || FlagRankNode(field) is not null
        || SettingOf(field) is not null
        || MilitarySettingOf(field) is not null
        || StockOf(field) is not null;

    /// <summary>Whether the field is a number; the seed, the winner, and the digest are text and take only <c>=</c>, and the time is a game time.</summary>
    public static bool IsNumeric(string field) => field != Seed && field != Winner && field != Digest && field != Time;
}
