using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Godot;
using OpenSettlers.Application.Commands;
using OpenSettlers.Application.Military;
using OpenSettlers.MapView;
using OpenSettlers.MapView.Measuring;

namespace OpenSettlers.Viewer;

/// <summary>
/// Measures the speed of a late game in the game view and quits the tree: exit code 0 where the game kept normal speed, else 1, also
/// where the window is closed before the end. It runs
/// outside Movie Maker, whose frames run on a fixed step, and reads a clock of its own. The steps, one after the other: player 0's castle is
/// placed where none stands, and the game ticks without drawing until it is late (<see cref="GameCounts.IsLate"/>); the game is saved
/// over the first slot and the view goes on with the save; the view shows every zoom level (<see cref="Zoom.Levels"/>) for its seconds, the
/// castle of each player in turn; player 0 places a building and a road. The report is a <see cref="Measurement"/>.
/// <para>
/// Platform-layer finding (Godot 4.7.2, <c>main/main.cpp</c>, <c>Main::iteration</c>): the main loop skips the draw of a frame whose window
/// cannot draw (covered, minimized, or hidden), so such a frame tells nothing of the drawing, and the report fails for it. The node
/// has the lowest process priority, so it reads the clock before the view of the same frame ticks the game.
/// </para>
/// </summary>
public partial class MeasureDriver : Node
{
    // The slot the measured game is saved to.
    const int Slot = 1;

    // The ticks after which a game that is not late is given up, about 9 hours of play.
    const long MostTicks = 400_000;

    // The ticks between two looks at the counts while the game is brought to its late state. The look falls on a tick and not on a time, so
    // the late game starts at the same tick in every run.
    const int LookEvery = 1000;

    // The ticks between two lines that tell how far the game is.
    const int TellEvery = 20_000;

    // The time one frame ticks the game for while the game is not drawn, so the window stays responsive.
    static readonly TimeSpan Slice = TimeSpan.FromMilliseconds(100);

    // The time the frames after an order are measured for.
    static readonly TimeSpan AfterOrder = TimeSpan.FromSeconds(2);

    readonly MapViewControl _view;
    readonly int _secondsPerLevel;
    readonly System.Collections.Generic.IEnumerator<Measurement?> _steps;

    /// <summary>The driver of a measurement on the view that shows each zoom level for <paramref name="secondsPerLevel"/> seconds of game time.</summary>
    public MeasureDriver(MapViewControl view, int secondsPerLevel)
    {
        _view = view;
        _secondsPerLevel = secondsPerLevel;
        _steps = Steps().GetEnumerator();
        ProcessPriority = int.MinValue;
    }

    /// <inheritdoc/>
    public override void _Process(double delta)
    {
        // Each step of the measurement runs up to the next frame it waits for.
        if (_steps.MoveNext() && _steps.Current is null)
        {
            return;
        }

        foreach (var line in _steps.Current?.Lines ?? [])
        {
            Tell(line);
        }

        GetTree().Quit(_steps.Current is { Problems.Count: 0 } ? 0 : 1);
        SetProcess(false);
    }

    /// <inheritdoc/>
    public override void _Notification(int what)
    {
        // A window closed before the end quits with exit code 0, which would read as a measurement that held.
        if (what == NotificationWMCloseRequest && IsProcessing())
        {
            Tell("FAILED: the window was closed before the measurement ended");
            GetTree().Quit(1);
            SetProcess(false);
        }
    }

    // The steps in order. Each null waits for the next frame; the measurement comes last, and none comes where a step failed.
    System.Collections.Generic.IEnumerable<Measurement?> Steps()
    {
        if (_view.Game is not { } started)
        {
            Tell("FAILED: no game runs");

            yield break;
        }

        // The late state, without drawing: the view stands still and hidden, and a notice stands in its place, so the window does not look
        // frozen for the minutes this takes.
        _view.SetProcess(false);
        _view.Visible = false;
        var notice = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        notice.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(notice);
        if (!started.Players.HasCastle(0) && LateGame.CastleCommand(started) is { } castle)
        {
            started.Enqueue(castle);
        }

        var slice = Stopwatch.GetTimestamp();
        while (!(started.TickCount % LookEvery == 0 && GameCounts.Of(started).IsLate))
        {
            if (started.TickCount >= MostTicks)
            {
                Tell($"FAILED: the game is not late at tick {started.TickCount}: {GameCounts.Of(started)}");

                yield break;
            }

            started.Tick();
            if (started.TickCount % TellEvery == 0)
            {
                Tell($"tick {started.TickCount}: {GameCounts.Of(started)}");
            }

            if (Stopwatch.GetElapsedTime(slice) >= Slice)
            {
                notice.Text =
                    $"Measuring the speed of a late game\n\nThe game plays to its late state without being drawn. This takes some minutes.\nTick {started.TickCount}: {GameCounts.Of(started)}\n\nThen each of the {Zoom.Levels.Count} zoom levels shows for {_secondsPerLevel} seconds.\nLeave the window uncovered until it closes.";
                yield return null;
                slice = Stopwatch.GetTimestamp();
            }
        }

        // Saving and loading. Loading ends where the view has drawn its first frame of the game.
        notice.QueueFree();
        _view.Visible = true;
        var clock = Stopwatch.GetTimestamp();
        if (_view.Save(Slot, "Late game") is { } refused)
        {
            Tell($"FAILED: {refused}");

            yield break;
        }

        var save = Stopwatch.GetElapsedTime(clock);
        clock = Stopwatch.GetTimestamp();
        _view.Open(Slot);
        yield return null;
        var load = Stopwatch.GetElapsedTime(clock);

        // The drawn part.
        var game = _view.Game!;
        var (firstTick, counts, dropped) = (game.TickCount, GameCounts.Of(game), _view.DroppedTicks);
        var castles = Enumerable.Range(0, Territory.Players).Select(game.Players.CastleOf).OfType<Castle>().ToList();
        var run = new DrawnRun(_secondsPerLevel, Zoom.Levels, castles.Count);
        _view.Ticked = run.Tick;
        _view.SetProcess(true);
        (float, int)? shown = null;
        clock = Stopwatch.GetTimestamp();
        var ticks = game.TickCount;
        while (!run.Done)
        {
            if (shown != (run.Scale, run.Place))
            {
                shown = (run.Scale, run.Place);
                _view.Look(run.Scale, castles[run.Place].X, castles[run.Place].Y);
            }

            yield return null;
            run.Frame(
                Stopwatch.GetElapsedTime(clock).TotalSeconds,
                (int)(game.TickCount - ticks),
                DisplayServer.WindowCanDraw(),
                GetWindow().HasFocus()
            );
            clock = Stopwatch.GetTimestamp();
            ticks = game.TickCount;
        }

        _view.Ticked = null;
        dropped = _view.DroppedTicks - dropped;

        // The orders, in the widest view of player 0's land.
        _view.Look(Zoom.Min, castles[0].X, castles[0].Y);
        var building = new Durations();
        var buildings = game.Buildings.Count(item => item is { Player: 0, IsFree: false });
        foreach (var wait in Order(game, LateGame.BuildingCommand(game), building))
        {
            yield return wait;
        }

        var stands = game.Buildings.Count(item => item is { Player: 0, IsFree: false }) > buildings;
        var road = new Durations();
        var roads = game.Network.Roads.Count;
        foreach (var wait in Order(game, stands ? LateGame.RoadCommand(game) : null, road))
        {
            yield return wait;
        }

        yield return new Measurement
        {
            Machine =
                $"{OS.GetProcessorName()}, {OS.GetProcessorCount()} processors, {RenderingServer.GetVideoAdapterName()}, window {GetWindow().Size.X} x {GetWindow().Size.Y}",
            Build =
                $"{(IsOptimized() ? "optimized" : "not optimized")} C# code, Godot {Engine.GetVersionInfo()["string"]}",
            WorldNumber = _view.Snapshot().Seed,
            Size = _view.Snapshot().Size,
            FirstTick = firstTick,
            Counts = counts,
            Run = run,
            Dropped = dropped,
            Save = save,
            Load = load,
            PlaceBuilding = stands ? building : null,
            PlaceRoad = game.Network.Roads.Count > roads ? road : null,
        };
    }

    // Gives an order and measures the frames after it. The search for the order's node, which is no work of the game, ends before the clock starts.
    static System.Collections.Generic.IEnumerable<Measurement?> Order(Game game, Command? order, Durations frames)
    {
        if (order is not { } given)
        {
            yield break;
        }

        game.Enqueue(given);
        var start = Stopwatch.GetTimestamp();
        var clock = start;
        while (Stopwatch.GetElapsedTime(start) < AfterOrder)
        {
            yield return null;
            frames.Add(Stopwatch.GetElapsedTime(clock).TotalMilliseconds);
            clock = Stopwatch.GetTimestamp();
        }
    }

    // Whether the compiler optimized the game's code, which decides how fast it runs whatever the build is called.
    static bool IsOptimized() =>
        typeof(Game).Assembly.GetCustomAttribute<DebuggableAttribute>() is not { IsJITOptimizerDisabled: true };

    static void Tell(string line) => GD.Print($"measure: {line}");
}
