namespace OpenSettlers.Application;

/// <summary>What a share of the statistics measures, in the order the original lays out a player's share rings (<c>docs/rules/statistics.md</c>).</summary>
public enum StatisticsCategory
{
    /// <summary>The land and the strength, weighed down to the sixteenth part, and the buildings together.</summary>
    Overall,

    /// <summary>The nodes the player owns.</summary>
    Land,

    /// <summary>The weights of the player's finished buildings.</summary>
    Buildings,

    /// <summary>The player's knights, weighed by their levels and by the player's morale.</summary>
    Strength,
}
