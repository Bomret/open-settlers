using System;
using System.Globalization;

namespace OpenSettlers.Application;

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

    /// <summary>
    /// Reads a game time written <c>[h:]m:ss[.f]</c> as whole centiseconds, which need not fall on a tick: an optional hours
    /// part of one or more digits, minutes of one or more digits (exactly two after hours), exactly two digits of seconds,
    /// and an optional fraction of one or two digits. Minutes and seconds stay below 60, the digits are ASCII, and the value
    /// stays within the span of <see cref="MaxTicks"/>. False for any other text.
    /// </summary>
    public static bool TryParse(string text, out long centiseconds)
    {
        centiseconds = 0;
        var dot = text.IndexOf('.', StringComparison.Ordinal);
        var hundredths = 0L;
        if (dot >= 0)
        {
            var fraction = text[(dot + 1)..];
            if (fraction.Length is not (1 or 2) || !IsDigits(fraction))
            {
                return false;
            }

            hundredths =
                long.Parse(fraction, NumberStyles.None, CultureInfo.InvariantCulture) * (fraction.Length == 1 ? 10 : 1);
        }

        var parts = (dot < 0 ? text : text[..dot]).Split(':');
        if (
            parts.Length is not (2 or 3)
            || !Array.TrueForAll(parts, IsDigits)
            || parts[^1].Length != 2
            || (parts.Length == 3 && parts[1].Length != 2)
        )
        {
            return false;
        }

        if (
            !Int128.TryParse(
                parts.Length == 3 ? parts[0] : "0",
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var hours
            )
            || !Int128.TryParse(parts[^2], NumberStyles.None, CultureInfo.InvariantCulture, out var minutes)
            || minutes >= 60
            || hours > MaxTicks * CentisecondsPerTick / CentisecondsPerHour
        )
        {
            return false;
        }

        var seconds = int.Parse(parts[^1], NumberStyles.None, CultureInfo.InvariantCulture);
        var total = hours * CentisecondsPerHour + minutes * CentisecondsPerMinute + seconds * 100 + hundredths;
        if (seconds >= 60 || total > MaxTicks * CentisecondsPerTick)
        {
            return false;
        }

        centiseconds = (long)total;

        return true;
    }

    static bool IsDigits(string part) => part.Length > 0 && !part.AsSpan().ContainsAnyExceptInRange('0', '9');

    /// <summary>A moment as a person reads it: its game time, then its tick, as <c>1:20.00 (tick 1000)</c>.</summary>
    public static string Moment(long tick) => $"{GameTime.Of(tick)} (tick {tick})";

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
