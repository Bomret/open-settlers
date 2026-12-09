using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Simulation;

/// <summary>
/// The storages of the game: one for each of the four players (<c>CONTEXT.md</c>), found through the player. A storage with no castle placed yet holds no slots and no goods.
/// </summary>
/// <param name="catalog">The content catalog of the game: each storage holds a place for each of its goods.</param>
public sealed class StorageTable(ContentCatalog catalog)
{
    /// <summary>The number of players, and so of storages.</summary>
    public const int PlayerCount = 4;

    readonly CastleStock[] _storages =
    [
        .. Enumerable.Range(0, PlayerCount).Select(player => new CastleStock(catalog, player)),
    ];

    /// <summary>The storages in player order.</summary>
    public IEnumerable<CastleStock> All => _storages;

    /// <summary>The storage of the player. Throws <see cref="ArgumentOutOfRangeException"/> for a player outside 0 to 3, naming it.</summary>
    public CastleStock Of(int player) =>
        (uint)player < PlayerCount
            ? _storages[player]
            : throw new ArgumentOutOfRangeException(nameof(player), player, $"player {player} is outside 0 to 3");
}
