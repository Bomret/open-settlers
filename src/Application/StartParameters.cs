namespace OpenSettlers.Application;

/// <summary>
/// What a game was started with and keeps to its end: the values the game's factory was given beside the content set and the map. A restored game is
/// built with them again.
/// </summary>
public sealed record StartParameters
{
    /// <summary>The start stock level of a player whose setup names none (<see cref="PlayerSetup.StockLevel"/>).</summary>
    public required int StockLevel { get; init; }

    /// <inheritdoc cref="MainPass.EveryPassTurns"/>
    public required bool EveryPassTurns { get; init; }

    /// <summary>Whether the storages hand their goods out to the requests of the building sites (<see cref="Storage.StorageDistribution"/>).</summary>
    public required bool HandsOutGoods { get; init; }

    /// <summary>Whether the storages gain new settlers and knights over time (<see cref="Settlers.SettlerSupply"/>).</summary>
    public required bool SettlerSupply { get; init; }

    /// <summary>The settler rate of a player whose setup names none (<see cref="PlayerSetup.SettlerRate"/>); read only where <see cref="SettlerSupply"/> is set.</summary>
    public required int SettlerRate { get; init; }

    /// <summary>The players of the game and what each was given.</summary>
    public required GameStart Setup { get; init; }
}
