using System;
using System.Collections.Generic;

namespace OpenSettlers.MapView.Measuring;

/// <summary>
/// The part of a measurement that is drawn on the screen: the zoom level and the place the view shows, and what the frames and the ticks
/// took. A level ends by the ticks the game ran, so it shows for its seconds of game time however slowly the game runs.
/// </summary>
/// <param name="secondsPerLevel">The seconds of game time each level shows.</param>
/// <param name="levels">The scales to show, in order.</param>
/// <param name="places">How many places the view shows at each level, one after the other.</param>
public sealed class DrawnRun(int secondsPerLevel, IReadOnlyList<float> levels, int places)
{
    readonly int _ticksPerLevel = (int)Math.Ceiling(secondsPerLevel * Game.TicksPerSecond);
    readonly List<(float Scale, int Ticks, Durations Frames)> _shown = [];
    int _levelTicks;
    Durations _levelFrames = new();

    /// <summary>The ticks run.</summary>
    public long Ticks { get; private set; }

    /// <summary>The seconds the frames took.</summary>
    public double Seconds { get; private set; }

    /// <summary>
    /// The whole ticks the game ran less than normal speed asks for in <see cref="Seconds"/>. It holds the time the game never got too, which
    /// <see cref="TickPacer.Dropped"/> misses: the host shortens the time of a long frame before the pacer sees it.
    /// </summary>
    public long Behind => (long)Math.Floor(Seconds * Game.TicksPerSecond - Ticks + 1e-6);

    /// <summary>What each tick took.</summary>
    public Durations TickTimes { get; } = new();

    /// <summary>The time from each drawn frame to the next.</summary>
    public Durations Frames { get; } = new();

    /// <summary>The frames the window could not draw: it was covered or minimized.</summary>
    public int NotDrawn { get; private set; }

    /// <summary>The frames at which another window had the focus.</summary>
    public int Unfocused { get; private set; }

    /// <summary>The levels shown to their end, each with its ticks and its drawn frames.</summary>
    public IReadOnlyList<(float Scale, int Ticks, Durations Frames)> Shown => _shown;

    /// <summary>Whether every level was shown.</summary>
    public bool Done => _shown.Count == levels.Count;

    /// <summary>The scale to show; the last one once the run is done.</summary>
    public float Scale => levels[Math.Min(_shown.Count, levels.Count - 1)];

    /// <summary>The place to show, from 0: each takes an equal part of the level.</summary>
    public int Place => Math.Min(_levelTicks * places / _ticksPerLevel, places - 1);

    /// <summary>Adds what one tick took.</summary>
    public void Tick(double milliseconds) => TickTimes.Add(milliseconds);

    /// <summary>Adds a frame that took <paramref name="seconds"/> and ran <paramref name="ticks"/> ticks.</summary>
    public void Frame(double seconds, int ticks, bool drawn, bool focused)
    {
        Seconds += seconds;
        Ticks += ticks;
        Unfocused += focused ? 0 : 1;
        if (drawn)
        {
            Frames.Add(seconds * 1000);
            _levelFrames.Add(seconds * 1000);
        }
        else
        {
            NotDrawn++;
        }

        _levelTicks += ticks;
        if (_levelTicks >= _ticksPerLevel && !Done)
        {
            _shown.Add((Scale, _levelTicks, _levelFrames));
            _levelTicks = 0;
            _levelFrames = new();
        }
    }
}
