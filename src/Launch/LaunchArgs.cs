using System.Collections.Generic;
using System.Globalization;
using OpenSettlers.Application.Settlers;
using OpenSettlers.Domain;

namespace OpenSettlers.Launch;

/// <summary>What the engine does after it starts.</summary>
public enum LaunchMode
{
    /// <summary>The asset browser, the default.</summary>
    Browser,

    /// <summary>The asset check, a headless run that sets the process exit code.</summary>
    Check,

    /// <summary>The map view: a generated map drawn from the install's terrain graphics.</summary>
    Map,

    /// <summary>The game view: a game on a generated map that starts at the original's normal speed; its Speed button raises the speed.</summary>
    GameView,

    /// <summary>Seed info: the headless run that prints the digests and counts of one seed and size.</summary>
    SeedInfo,
}

/// <summary>
/// The user arguments after <c>--</c>, read once. <c>--check</c> selects <see cref="LaunchMode.Check"/>, <c>--map</c>
/// selects <see cref="LaunchMode.Map"/>, <c>--game-view</c> selects <see cref="LaunchMode.GameView"/>, <c>--seed-info</c>
/// selects <see cref="LaunchMode.SeedInfo"/>. <c>--layout &lt;file&gt;</c> selects
/// <see cref="LaunchMode.GameView"/> on that layout (alone or with <c>--game-view</c>). No mode flag
/// selects <see cref="LaunchMode.Browser"/>. <c>--content &lt;folder&gt;</c> names the content folder (ADR 0025), and every
/// mode needs it: every mode opens content. The parse reads no environment variable and opens no folder;
/// <see cref="LaunchInstall"/> opens it. <c>--seed &lt;seed&gt;</c> (every form <see cref="Seed.TryParse"/> takes, quoted when
/// it holds spaces) and <c>--size &lt;1..8&gt;</c> belong to <c>--map</c>, <c>--game-view</c>, and <c>--seed-info</c> only.
/// <para>
/// Every bad argument is a line in <see cref="Problems"/> and the launch exits with <see cref="BadArgumentExitCode"/>
/// before it opens the content folder or a window, so that code wins over the exit code 2 of unusable content. The bad
/// arguments: a flag that needs a value and has none, at the end or before another flag (its value is never read
/// as a path), or whose value is empty; an unknown flag, the retired <c>--content-set</c>, <c>--game</c>, and
/// <c>--graphics</c> included; no <c>--content</c>; a bad seed (an unquoted four-group seed is one); a bad size (anything but an
/// integer the original offers); two different mode flags, which select no mode (the browser); <c>--seed</c> or
/// <c>--size</c> with <c>--check</c> or without a mode flag; a repeated <c>--content</c>, <c>--seed</c>, <c>--size</c>,
/// <c>--play</c>, or <c>--layout</c>; <c>--layout</c> with <c>--seed</c>,
/// <c>--size</c>, <c>--map</c>, <c>--check</c>, or <c>--seed-info</c> (the layout holds its own seed and size).
/// <c>--stock &lt;0..40&gt;</c> sets the start stock level of the human player (<see cref="Stock"/>) and belongs to
/// <c>--game-view</c> without a layout only; a value that is no integer from 0 to 40, a repeat, or another mode is a bad argument.
/// Two different mode flags with <c>--stock</c> give only the mode problem. <c>--rate &lt;0..40&gt;</c> sets the settler rate of the
/// human player (<see cref="Rate"/>) under the same rules as <c>--stock</c>, and so does <c>--opponents &lt;value&gt;</c>, which names one to three
/// computer players or takes them from the world number (<see cref="Opponents"/>).
/// <c>--load &lt;1..10&gt;</c> selects <see cref="LaunchMode.GameView"/> on the game of a save slot (alone or with <c>--game-view</c>); another
/// value, a repeat, another mode, or a flag that sets up a game (<c>--seed</c>, <c>--size</c>, <c>--layout</c>, <c>--stock</c>, <c>--rate</c>, and
/// <c>--opponents</c>) with it is a bad argument. <c>--saves &lt;folder&gt;</c> names the folder of the save slots and belongs to the game view only.
/// <c>--measure &lt;1..600&gt;</c> measures the speed of a late game (<see cref="Measure"/>). It belongs to the game view without a layout, needs
/// <c>--saves</c>, because it saves over a slot, and does not run under Movie Maker; another value, a repeat, or another use is a bad argument.
/// <c>--minimized</c> takes no value and minimizes the window of a play run (<see cref="Minimized"/>); without
/// <c>--play</c>, or repeated, it is a bad argument. <c>--play</c> under Movie Maker whose window started at any size
/// other than <see cref="PlayWindowWidth"/> x <see cref="PlayWindowHeight"/> is a bad argument; without Movie Maker only
/// the Movie Maker problem is reported.
/// </para>
/// </summary>
public sealed class LaunchArgs
{
    /// <summary>The process exit code for a bad argument. Exit code 2 stays "no usable content".</summary>
    public const int BadArgumentExitCode = 4;

    /// <summary>The flag that names the content folder.</summary>
    public const string ContentFlag = "--content";

    /// <summary>The flag that selects the asset check.</summary>
    public const string CheckFlag = "--check";

    /// <summary>The flag that selects the map view.</summary>
    public const string MapFlag = "--map";

    /// <summary>The flag that selects the game view.</summary>
    public const string GameViewFlag = "--game-view";

    /// <summary>The flag that selects seed info.</summary>
    public const string SeedInfoFlag = "--seed-info";

    /// <summary>The flag that gives the seed of the map.</summary>
    public const string SeedFlag = "--seed";

    /// <summary>The flag that gives the size value of the map.</summary>
    public const string SizeFlag = "--size";

    /// <summary>The flag that gives the play script of a play run.</summary>
    public const string PlayFlag = "--play";

    /// <summary>The flag that names the layout file of a game view (<see cref="LaunchMode.GameView"/>).</summary>
    public const string LayoutFlag = "--layout";

    /// <summary>The flag that gives the start stock level of the human player in the game view.</summary>
    public const string StockFlag = "--stock";

    /// <summary>The flag that gives the settler rate of the human player in the game view.</summary>
    public const string RateFlag = "--rate";

    /// <summary>The flag that names the computer players of the game view's games.</summary>
    public const string OpponentsFlag = "--opponents";

    /// <summary>The flag that names the save slot whose game the game view goes on with.</summary>
    public const string LoadFlag = "--load";

    /// <summary>The flag that names the folder of the save slots.</summary>
    public const string SavesFlag = "--saves";

    /// <summary>The flag that measures the speed of a late game in the game view.</summary>
    public const string MeasureFlag = "--measure";

    /// <summary>The flag that minimizes the window of a play run.</summary>
    public const string MinimizedFlag = "--minimized";

    /// <summary>
    /// The window width of a play run in pixels. project.godot sets the window and Movie Maker's frame size to it under
    /// Movie Maker (<c>display/window/size/window_width_override.movie</c> and <c>window_height_override.movie</c>);
    /// keep the two alike.
    /// </summary>
    public const int PlayWindowWidth = 1280;

    /// <summary>The window height of a play run in pixels; see <see cref="PlayWindowWidth"/>.</summary>
    public const int PlayWindowHeight = 720;

    /// <summary>The most seconds a measurement shows one zoom level.</summary>
    const int MaxMeasure = 600;

    /// <summary>The highest start stock level the free-game screen's bar sets, which is the one of its settler rate.</summary>
    const int MaxStock = SettlerSupply.HighestRate;

    /// <summary>The highest settler rate the free-game screen's bar sets.</summary>
    const int MaxRate = SettlerSupply.HighestRate;

    /// <summary>The run's mode; <see cref="LaunchMode.Browser"/> when two different mode flags clash.</summary>
    public required LaunchMode Mode { get; init; }

    /// <summary>The content folder as given; null when no valid content flag was given.</summary>
    public string? Content { get; init; }

    /// <summary>The seed as given, for display; null when no valid seed flag was given.</summary>
    public string? SeedText { get; init; }

    /// <summary>The parsed seed; null when no valid seed flag was given.</summary>
    public Seed? Seed { get; init; }

    /// <summary>The size the size flag gave; null when no valid size flag was given.</summary>
    public MapSize? Size { get; init; }

    /// <summary>The layout file path as given; null when no valid layout flag was given.</summary>
    public string? Layout { get; init; }

    /// <summary>
    /// The start stock level the stock flag gave, 0 to <see cref="MaxStock"/>; null when no valid stock flag was given, and the
    /// game then takes the level the seed draws (<see cref="StartStock.LevelOf"/>).
    /// </summary>
    public int? Stock { get; init; }

    /// <summary>
    /// The settler rate the rate flag gave, 0 to <see cref="MaxRate"/>; null when no valid rate flag was given, and the game then
    /// takes the rate the seed draws (<see cref="StartStock.SettlerRateOf"/>).
    /// </summary>
    public int? Rate { get; init; }

    /// <summary>
    /// The setups of the computer players the opponents flag named, on the seats 1, 2, and 3 in turn (<see cref="Launch.Opponents"/>); null where its
    /// value is <c>seed</c>, and each game then takes the ones its world number gives (<see cref="MapView.MapViewState.Opponents"/>); empty when no
    /// valid opponents flag was given, and the game then holds player 0 alone.
    /// </summary>
    public IReadOnlyList<PlayerSetup>? Opponents { get; init; } = [];

    /// <summary>The save slot to load, 1 to <see cref="SaveSlots.Count"/>; null when no valid load flag was given.</summary>
    public int? Load { get; init; }

    /// <summary>The folder of the save slots as given; null when no valid saves flag was given.</summary>
    public string? Saves { get; init; }

    /// <summary>
    /// The seconds of game time the measurement of a late game (<see cref="MapView.Measuring.Measurement"/>) shows each zoom level, 1 to
    /// <see cref="MaxMeasure"/>; null when no valid measure flag was given, and nothing is measured.
    /// </summary>
    public int? Measure { get; init; }

    /// <summary>The play script path as given; null when no valid play flag was given.</summary>
    public string? Play { get; init; }

    /// <summary>Whether the play run minimizes its window (<see cref="MinimizedFlag"/>); false without the flag.</summary>
    public bool Minimized { get; init; }

    /// <summary>One line per bad argument; empty when the arguments are good.</summary>
    public IReadOnlyList<string> Problems { get; init; } = [];

    /// <summary>
    /// Reads <c>args</c>, the arguments after <c>--</c>. <c>movieMaker</c> tells whether Godot runs under Movie Maker, which
    /// <c>--play</c> needs. <c>startWindow</c> is the window's pixel size at startup; <c>--play</c> under Movie Maker needs exactly
    /// <see cref="PlayWindowWidth"/> x <see cref="PlayWindowHeight"/>, and null, the default, is no such size. Never throws. A
    /// stray argument that is no flag and no flag's value is ignored.
    /// </summary>
    public static LaunchArgs Parse(string[] args, bool movieMaker = false, (int Width, int Height)? startWindow = null)
    {
        string? play = null;
        var playGiven = false;
        string? layout = null;
        var layoutGiven = false;
        var problems = new List<string>();
        string? content = null;
        var contentGiven = false;
        string? modeFlag = null;
        string? conflictFlag = null;
        LaunchMode? mode = null;
        string? seedText = null;
        Seed? seed = null;
        MapSize? size = null;
        var seedGiven = false;
        var sizeGiven = false;
        int? stock = null;
        var stockGiven = false;
        int? rate = null;
        var rateGiven = false;
        IReadOnlyList<PlayerSetup>? opponents = [];
        var opponentsGiven = false;
        int? load = null;
        var loadGiven = false;
        string? saves = null;
        var savesGiven = false;
        int? measure = null;
        var measureGiven = false;
        var minimized = false;
        for (var i = 0; i < args.Length; i++)
        {
            var flag = args[i];
            if (
                flag
                is ContentFlag
                    or SeedFlag
                    or SizeFlag
                    or PlayFlag
                    or LayoutFlag
                    or StockFlag
                    or RateFlag
                    or OpponentsFlag
                    or LoadFlag
                    or SavesFlag
                    or MeasureFlag
            )
            {
                // The value is the next argument unless it is missing or another flag; it is not consumed
                // then, so a mode flag after the flag still selects its mode.
                if (i + 1 >= args.Length || args[i + 1].StartsWith("--"))
                {
                    problems.Add($"{flag} needs a value");
                    contentGiven |= flag == ContentFlag;
                    playGiven |= flag == PlayFlag;
                    layoutGiven |= flag == LayoutFlag;
                    stockGiven |= flag == StockFlag;
                    rateGiven |= flag == RateFlag;
                    opponentsGiven |= flag == OpponentsFlag;
                    loadGiven |= flag == LoadFlag;
                    savesGiven |= flag == SavesFlag;
                    measureGiven |= flag == MeasureFlag;

                    continue;
                }

                var value = args[++i];
                if (
                    flag == ContentFlag && contentGiven
                    || flag == PlayFlag && playGiven
                    || flag == LayoutFlag && layoutGiven
                    || flag == SeedFlag && seedGiven
                    || flag == SizeFlag && sizeGiven
                    || flag == StockFlag && stockGiven
                    || flag == RateFlag && rateGiven
                    || flag == OpponentsFlag && opponentsGiven
                    || flag == LoadFlag && loadGiven
                    || flag == SavesFlag && savesGiven
                    || flag == MeasureFlag && measureGiven
                )
                {
                    problems.Add($"repeated {flag}");
                }
                else if (flag == ContentFlag)
                {
                    contentGiven = true;
                    content = value.Length > 0 ? value : null;
                    if (content is null)
                    {
                        problems.Add($"{ContentFlag} needs a value");
                    }
                }
                else if (flag == StockFlag)
                {
                    stockGiven = true;
                    if (
                        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var level)
                        && level <= MaxStock
                    )
                    {
                        stock = level;
                    }
                    else
                    {
                        problems.Add($"bad {StockFlag} '{value}': not a start stock level, use 0 to {MaxStock}");
                    }
                }
                else if (flag == RateFlag)
                {
                    rateGiven = true;
                    if (
                        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var given)
                        && given <= MaxRate
                    )
                    {
                        rate = given;
                    }
                    else
                    {
                        problems.Add($"bad {RateFlag} '{value}': not a settler rate, use 0 to {MaxRate}");
                    }
                }
                else if (flag == OpponentsFlag)
                {
                    opponentsGiven = true;
                    opponents = Launch.Opponents.Parse(value, out var problem);
                    if (problem is not null)
                    {
                        problems.Add(problem);
                    }
                }
                else if (flag == LoadFlag)
                {
                    loadGiven = true;
                    if (
                        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var slot)
                        && slot is >= 1 and <= SaveSlots.Count
                    )
                    {
                        load = slot;
                    }
                    else
                    {
                        problems.Add($"bad {LoadFlag} '{value}': not a save slot, use 1 to {SaveSlots.Count}");
                    }
                }
                else if (flag == MeasureFlag)
                {
                    measureGiven = true;
                    if (
                        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
                        && seconds is >= 1 and <= MaxMeasure
                    )
                    {
                        measure = seconds;
                    }
                    else
                    {
                        problems.Add($"bad {MeasureFlag} '{value}': not a number of seconds, use 1 to {MaxMeasure}");
                    }
                }
                else if (flag == SavesFlag)
                {
                    savesGiven = true;
                    saves = value.Length > 0 ? value : null;
                    if (saves is null)
                    {
                        problems.Add($"{SavesFlag} needs a value");
                    }
                }
                else if (flag == PlayFlag)
                {
                    playGiven = true;
                    play = value.Length > 0 ? value : null;
                    if (play is null)
                    {
                        problems.Add($"{PlayFlag} needs a value");
                    }
                }
                else if (flag == LayoutFlag)
                {
                    layoutGiven = true;
                    layout = value.Length > 0 ? value : null;
                    if (layout is null)
                    {
                        problems.Add($"{LayoutFlag} needs a value");
                    }
                }
                else if (flag == SeedFlag)
                {
                    seedGiven = true;
                    if (Adapters.Simulation.Seed.TryParse(value, out var parsed, out var reason))
                    {
                        seed = parsed;
                        seedText = value;
                    }
                    else
                    {
                        problems.Add($"bad {SeedFlag} '{value}': {reason}");
                    }
                }
                else if (flag == SizeFlag)
                {
                    sizeGiven = true;
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                    {
                        problems.Add($"bad {SizeFlag} '{value}': not a size number, use 1 to 8");
                    }
                    else if (!MapSize.TryFromValue(number, out size, out var reason))
                    {
                        problems.Add($"bad {SizeFlag}: {reason}");
                    }
                }
            }
            else if (flag is CheckFlag or MapFlag or GameViewFlag or SeedInfoFlag)
            {
                if (modeFlag is null)
                {
                    modeFlag = flag;
                    mode = flag switch
                    {
                        CheckFlag => LaunchMode.Check,
                        MapFlag => LaunchMode.Map,
                        GameViewFlag => LaunchMode.GameView,
                        _ => LaunchMode.SeedInfo,
                    };
                }
                else if (modeFlag != flag)
                {
                    conflictFlag ??= flag;
                    mode = LaunchMode.Browser;
                }
            }
            else if (flag == MinimizedFlag)
            {
                if (minimized)
                {
                    problems.Add($"repeated {MinimizedFlag}");
                }

                minimized = true;
            }
            else if (flag.StartsWith("--"))
            {
                problems.Add($"unknown flag {flag}");
            }
        }

        if (conflictFlag is not null)
        {
            problems.Add($"{modeFlag} and {conflictFlag} are different modes, give only one");
        }

        if (modeFlag == SeedInfoFlag && conflictFlag is null && !seedGiven)
        {
            problems.Add($"{SeedInfoFlag} needs {SeedFlag}");
        }

        if (loadGiven)
        {
            if (modeFlag is CheckFlag or MapFlag or SeedInfoFlag && conflictFlag is null)
            {
                problems.Add($"{LoadFlag} starts the game view, it does not go with {modeFlag}");
            }

            foreach (
                var (given, flag) in new[]
                {
                    (seedGiven, SeedFlag),
                    (sizeGiven, SizeFlag),
                    (layoutGiven, LayoutFlag),
                    (stockGiven, StockFlag),
                    (rateGiven, RateFlag),
                    (opponentsGiven, OpponentsFlag),
                }
            )
            {
                if (given)
                {
                    problems.Add($"{flag} does not apply to {LoadFlag}, the save holds a whole game");
                }
            }
        }
        else if (layoutGiven)
        {
            // A layout starts the game view with its own seed and size; the mode flags other than the game view's
            // select another mode.
            if (modeFlag is CheckFlag or MapFlag or SeedInfoFlag && conflictFlag is null)
            {
                problems.Add($"{LayoutFlag} starts the game view, it does not go with {modeFlag}");
            }

            if (seedGiven)
            {
                problems.Add($"{SeedFlag} does not apply to {LayoutFlag}, the layout has its own");
            }

            if (sizeGiven)
            {
                problems.Add($"{SizeFlag} does not apply to {LayoutFlag}, the layout has its own");
            }
        }

        if (
            savesGiven
            && conflictFlag is null
            && modeFlag != GameViewFlag
            && !((layoutGiven || loadGiven) && modeFlag is null)
        )
        {
            problems.Add($"{SavesFlag} applies to the game view only");
        }

        if (measureGiven && conflictFlag is null)
        {
            if (layoutGiven)
            {
                problems.Add($"{MeasureFlag} does not apply to {LayoutFlag}");
            }
            else if (modeFlag != GameViewFlag && !(loadGiven && modeFlag is null))
            {
                problems.Add($"{MeasureFlag} applies to the game view only");
            }
            else if (movieMaker)
            {
                problems.Add($"{MeasureFlag} does not run under Movie Maker, whose frames run on a fixed step");
            }
            else if (!savesGiven)
            {
                // The measurement saves over a slot, and the person's own slots are not its to write.
                problems.Add(
                    $"{MeasureFlag} needs {SavesFlag} <folder>: it saves the measured game over the first slot there"
                );
            }
        }

        if (!layoutGiven && !loadGiven && modeFlag is null or CheckFlag)
        {
            var where = modeFlag is null ? "the asset browser" : CheckFlag;
            if (seedGiven)
            {
                problems.Add($"{SeedFlag} does not apply to {where}, use {MapFlag} or {SeedInfoFlag}");
            }

            if (sizeGiven)
            {
                problems.Add($"{SizeFlag} does not apply to {where}, use {MapFlag} or {SeedInfoFlag}");
            }
        }

        if (!contentGiven)
        {
            // Every mode opens content, and no environment variable stands in for the flag (ADR 0025, INV-0022).
            problems.Add($"{ContentFlag} <folder> is missing: it names the folder of the content set");
        }

        if (stockGiven && !loadGiven && conflictFlag is null && (modeFlag != GameViewFlag || layoutGiven))
        {
            problems.Add($"{StockFlag} applies to {GameViewFlag} without {LayoutFlag} only");
        }

        if (rateGiven && !loadGiven && conflictFlag is null && (modeFlag != GameViewFlag || layoutGiven))
        {
            problems.Add($"{RateFlag} applies to {GameViewFlag} without {LayoutFlag} only");
        }

        if (opponentsGiven && !loadGiven && conflictFlag is null && (modeFlag != GameViewFlag || layoutGiven))
        {
            problems.Add($"{OpponentsFlag} applies to {GameViewFlag} without {LayoutFlag} only");
        }

        if (playGiven && modeFlag is not (MapFlag or GameViewFlag) && !((layoutGiven || loadGiven) && modeFlag is null))
        {
            problems.Add($"{PlayFlag} needs {MapFlag} or {GameViewFlag}");
        }

        if (minimized && !playGiven)
        {
            problems.Add($"{MinimizedFlag} needs {PlayFlag}");
        }

        if (playGiven && !movieMaker)
        {
            problems.Add($"{PlayFlag} needs Movie Maker: start with --write-movie and --fixed-fps");
        }
        else if (playGiven && startWindow != (PlayWindowWidth, PlayWindowHeight))
        {
            // Movie Maker takes its frame size from the project settings and never from the window; the same settings
            // start the window at that size, and the play driver pins the content size to the window. A window that
            // starts at another size shows that the settings did not apply or the display clamped or scaled the window,
            // so the frames would not show the view at the size it was drawn.
            var started = startWindow is { } window ? $"{window.Width} x {window.Height}" : "an unknown size";
            problems.Add(
                $"{PlayFlag} needs a window of {PlayWindowWidth} x {PlayWindowHeight} at startup, not {started}: display/window/size/window_width_override.movie and window_height_override.movie in project.godot set it, and the display must not clamp or scale it"
            );
        }

        return new LaunchArgs
        {
            Play = play,
            Layout = layout,
            Load = load,
            Saves = saves,
            Measure = measure,
            Mode = mode ?? (layoutGiven || loadGiven ? LaunchMode.GameView : LaunchMode.Browser),
            Content = content,
            SeedText = seedText,
            Seed = seed,
            Size = size,
            Stock = stock,
            Rate = rate,
            Opponents = opponents,
            Minimized = minimized,
            Problems = problems,
        };
    }
}
