namespace OpenSettlers.Application;

/// <summary>The time between two entries of a share ring (<c>docs/rules/statistics.md</c>).</summary>
public enum StatisticsSpacing
{
    /// <summary>Every share check, 1500 clock units: 15 seconds.</summary>
    EveryCheck,

    /// <summary>Every 4th share check: a minute.</summary>
    EveryMinute,

    /// <summary>Every 20th share check: 5 minutes.</summary>
    EveryFiveMinutes,

    /// <summary>Every 100th share check: 25 minutes.</summary>
    EveryTwentyFiveMinutes,
}
