using System;
using System.Globalization;

namespace OpenSettlers.Simulation;

/// <summary>
/// A moment or span of game time: a whole count of ticks of 80 milliseconds from the start of the game (<c>CONTEXT.md</c>,
/// <b>Game time</b>). It is written <c>m:ss.ss</c> below one hour and <c>h:mm:ss.ss</c> from one hour, in whole
/// centiseconds and invariant text, the same on every platform and under every system locale.
/// </summary>
public readonly record struct GameTime
{
    /// <summary>The centiseconds of one tick.</summary>
    public const int CentisecondsPerTick = 8;

    const long CentisecondsPerHour = 360_000;
    const long CentisecondsPerMinute = 6_000;

    GameTime(long ticks) => Ticks = ticks;

    /// <summary>The whole ticks from the start of the game.</summary>
    public long Ticks { get; }

    /// <summary>The most ticks a game time counts: its centiseconds still fit in a <see cref="long"/>.</summary>
    public const long MaxTicks = long.MaxValue / CentisecondsPerTick;

    /// <summary>The game time of a tick count from 0 to <see cref="MaxTicks"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The count is negative or above <see cref="MaxTicks"/>.</exception>
    public static GameTime Of(long ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ticks, MaxTicks);

        return new(ticks);
    }

    /// <summary>A moment as a person reads it: its game time, then its tick, as <c>1:20.00 (tick 1000)</c>.</summary>
    public static string Moment(long tick) => string.Create(CultureInfo.InvariantCulture, $"{Of(tick)} (tick {tick})");

    /// <summary>The game time as text: <c>m:ss.ss</c> below one hour, <c>h:mm:ss.ss</c> from one hour.</summary>
    public override string ToString()
    {
        var centiseconds = Ticks * CentisecondsPerTick;
        var hours = centiseconds / CentisecondsPerHour;
        var minutes = centiseconds / CentisecondsPerMinute % 60;
        var seconds = centiseconds / 100 % 60;
        var hundredths = centiseconds % 100;

        return hours == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{minutes}:{seconds:00}.{hundredths:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{hours}:{minutes:00}:{seconds:00}.{hundredths:00}");
    }
}
