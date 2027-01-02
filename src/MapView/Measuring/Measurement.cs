using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenSettlers.MapView.Measuring;

/// <summary>
/// What the measurement of a late game found, and whether the game kept normal speed (<c>docs/agents/verification.md</c>, "The
/// measurement of a late game").
/// </summary>
public sealed record Measurement
{
    // The longest frame that placing a building or a road may draw, in milliseconds.
    const double LongestPlacing = 100;

    // The time saving and loading must each stay under, in seconds.
    const double LongestStorage = 5;

    // A game that keeps up is up to one tick behind the clock: the tick in progress and the ticks of the last frame.
    const long MostBehind = 1;

    /// <summary>The machine the measurement ran on.</summary>
    public required string Machine { get; init; }

    /// <summary>The build of the code that was measured.</summary>
    public required string Build { get; init; }

    /// <summary>The seed of the game's map.</summary>
    public required string WorldNumber { get; init; }

    /// <summary>The size value of the game's map.</summary>
    public required int Size { get; init; }

    /// <summary>The tick the drawn part started at.</summary>
    public required long FirstTick { get; init; }

    /// <summary>What the game held at <see cref="FirstTick"/>.</summary>
    public required GameCounts Counts { get; init; }

    /// <summary>The drawn part.</summary>
    public required DrawnRun Run { get; init; }

    /// <summary>The ticks the pacer dropped in the drawn part (<see cref="TickPacer.Dropped"/>).</summary>
    public required long Dropped { get; init; }

    /// <summary>What saving the game took.</summary>
    public required TimeSpan Save { get; init; }

    /// <summary>What loading it took, up to the view that shows it.</summary>
    public required TimeSpan Load { get; init; }

    /// <summary>The frames after the order to place a building; null where the game took none.</summary>
    public required Durations? PlaceBuilding { get; init; }

    /// <summary>The frames after the order to build a road; null where the game took none.</summary>
    public required Durations? PlaceRoad { get; init; }

    /// <summary>One line for each bound the game broke; none where it kept normal speed.</summary>
    public IReadOnlyList<string> Problems =>
        [
            .. new[]
            {
                Counts.IsLate ? null : $"the game is not late: {Counts}",
                Dropped == 0 ? null : $"the pacer dropped {Dropped} ticks",
                Run.Behind <= MostBehind ? null : $"the game is {Run.Behind} ticks behind the clock",
                Run.NotDrawn == 0
                    ? null
                    : $"the window could not draw {Run.NotDrawn} frames: it was covered or minimized",
                StorageProblem("saving", Save),
                StorageProblem("loading", Load),
                PlacingProblem("building", PlaceBuilding),
                PlacingProblem("road", PlaceRoad),
            }.OfType<string>(),
        ];

    /// <summary>The report, line by line, the verdict last.</summary>
    public IReadOnlyList<string> Lines =>
        [
            $"machine: {Machine}",
            $"build: {Build}",
            $"game: seed {WorldNumber}, size {Size}, from tick {FirstTick}, {Counts}",
            Text($"saving: {Save.TotalSeconds:F2} s, loading: {Load.TotalSeconds:F2} s"),
            .. Run.Shown.Select(level => Text($"zoom {level.Scale:F2}: {level.Ticks} ticks, frames {level.Frames}")),
            Text($"drawn: {Run.Ticks} ticks in {Run.Seconds:F1} s, {Dropped} dropped, {Run.Behind} behind the clock"),
            $"ticks: {Run.TickTimes}",
            $"frames: {Run.Frames}",
            $"placing a building: frames {PlaceBuilding?.ToString() ?? "none"}",
            $"placing a road: frames {PlaceRoad?.ToString() ?? "none"}",
            $"window: {Run.NotDrawn} frames not drawn, {Run.Unfocused} without the focus",
            .. Problems.Select(problem => $"FAILED: {problem}"),
            .. Problems.Count == 0 ? ["held: normal speed with no dropped tick"] : Array.Empty<string>(),
        ];

    static string? StorageProblem(string what, TimeSpan took) =>
        took.TotalSeconds < LongestStorage ? null : Text($"{what} took {took.TotalSeconds:F1} s");

    static string? PlacingProblem(string what, Durations? frames) =>
        frames is null ? $"no {what} could be placed"
        : frames.Longest <= LongestPlacing ? null
        : Text($"placing a {what} drew a frame of {frames.Longest:F1} ms");

    static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
