using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.MapView;

/// <summary>
/// The stand-in readout of the castle's log, plank, stone, and food counts in the play view. The original shows stock in its own window,
/// which the engine does not draw; this text only lets a player see a delivery arrive and a site's materials leave.
/// </summary>
public static class CastleReadout
{
    /// <summary>
    /// The text for a castle holding <paramref name="logs"/> logs, <paramref name="planks"/> planks, and <paramref name="stones"/> stones,
    /// then the count of each food good, written with the capitalized word of its <see cref="PlayFields.Food"/> field, the six of
    /// <paramref name="food"/> in the order of <c>Good.Foods</c>, then, on a line of its own so the bar keeps its width, the <paramref name="army"/> (the knights in the castle and the swords and shields in stock), then each of <paramref name="added"/> by its stable name and count.
    /// </summary>
    public static string Text(
        int logs,
        int planks,
        int stones,
        IReadOnlyList<int> food,
        IReadOnlyList<(string Name, int Count)>? added = null,
        (int Knights, int Swords, int Shields)? army = null
    ) =>
        $"Logs {logs}  Planks {planks}  Stones {stones}"
        + string.Concat(
            PlayFields.Food.Select(
                (field, index) =>
                    $"  {char.ToUpperInvariant(field[0])}{field[1..]} {food[index].ToString(CultureInfo.InvariantCulture)}"
            )
        )
        + (
            army is { } troops
                ? string.Create(
                    CultureInfo.InvariantCulture,
                    $"\nKnights {troops.Knights}  Swords {troops.Swords}  Shields {troops.Shields}"
                )
                : ""
        )
        + string.Concat(
            (added ?? []).Select(good => $"  {good.Name} {good.Count.ToString(CultureInfo.InvariantCulture)}")
        );

    /// <summary>
    /// The text of the stock bar in the game view: <see cref="Text"/> over the stock of every storage of player 0, the castle and each storehouse,
    /// summed, with the knights waiting in the castles and each added good (<see cref="AddedGoods"/>) summed over the storages too.
    /// </summary>
    public static string Bar(Game game)
    {
        IReadOnlyList<StorageItem> items = [.. game.Storages.OfPlayer(0)];
        if (items.Count == 0)
        {
            items = [game.Storages.Of(0)];
        }

        return Text(
            items.Sum(item => item.Logs),
            items.Sum(item => item.Planks),
            items.Sum(item => item.Stones),
            [.. Good.Foods.Select(food => items.Sum(item => item.Count(food)))],
            [
                .. items
                    .SelectMany(item => AddedGoods(item, game.Tables.StartStock))
                    .GroupBy(good => good.Name)
                    .OrderBy(group => group.Key, System.StringComparer.Ordinal)
                    .Select(group => (group.Key, group.Sum(good => good.Count))),
            ],
            (
                KnightsIn(game.Settlers),
                items.Sum(item => item.Count(Good.Sword)),
                items.Sum(item => item.Count(Good.Shield))
            )
        );
    }

    /// <summary>The knights of player 0 that wait in the castle, of every level (state 1 of the jobs 22 to 26).</summary>
    public static int KnightsIn(IEnumerable<Settler> settlers) =>
        settlers.Count(settler => settler.Player == 0 && settler.Job is Knight && settler.Activity is WaitsInCastle);

    /// <summary>
    /// The goods the castle holds that the content set's start stock does not list, an added good, each with its count, in the
    /// catalog's order of stable names. A good that any row of <paramref name="startStock"/> names is listed
    /// (<c>RuleTables.StartStock</c>, the rows each content set fills with every good it has, zeros included). The rule reads that
    /// content data and no good's name or original code, so the bar of either content set at game start is the nine fields and
    /// nothing more. An added good a set gave a start count would list there and stay out of the bar. A good the stock holds none
    /// of is left out.
    /// </summary>
    public static IReadOnlyList<(string Name, int Count)> AddedGoods(
        StorageItem stock,
        IEnumerable<IReadOnlyDictionary<Good, byte>> startStock
    )
    {
        var listed = startStock.SelectMany(row => row.Keys).Select(good => good.Name).ToHashSet();

        return
        [
            .. stock
                .Catalog.Goods.Where(entry => !listed.Contains(entry.Name))
                .Select(entry => (entry.Name, Count: stock.Count(new Good { Name = entry.Name })))
                .Where(good => good.Count > 0),
        ];
    }
}
