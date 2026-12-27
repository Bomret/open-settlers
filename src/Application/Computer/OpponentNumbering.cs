using System;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The numbers the computer opponent's own state words count by (<c>docs/rules/computer-survey.md</c>, <c>docs/rules/computer-executor.md</c>): the
/// original's statistics are arrays indexed by a building type's number (the counters of the ring searches, the shares of the census, the goals)
/// and by a good's number (the stock words). The opponent keeps that layout in its own words, and every selection that fills them goes by the
/// engine's stable types, so the rules read no original code of the catalog and the opponent plays under every content set that names a type
/// or a good by its stable name (INV-0014, ADR 0024). A type or a good a set has beyond the original's has no number and counts nowhere.
/// <see cref="Original"/> is the numbering of the game. A test that replays the emulator's maps, which hold types the engine lacks (numbers 25
/// and up), gives its own.
/// </summary>
/// <param name="building">The number of a building type; null is no number.</param>
/// <param name="good">The number of a good given by its name; null is no number.</param>
public sealed class OpponentNumbering(Func<BuildingType, int?> building, Func<string, int?> good)
{
    /// <summary>The number of the castle among the original's building types, goal 24.</summary>
    const int CastleNumber = 0x18;

    /// <summary>The number of the boat builder among the original's building types.</summary>
    const int BoatBuilderNumber = 3;

    // The good numbers of the original, 1 to 26 (the stock word of the good with the number n is the word n - 1). The boat has no engine name
    // of its own: it is a good only the catalog names.
    static readonly string[] Goods =
    [
        Good.Fish.Name,
        Good.Pig.Name,
        Good.Meat.Name,
        Good.Grain.Name,
        Good.Flour.Name,
        Good.Bread.Name,
        Good.Log.Name,
        Good.Plank.Name,
        "boat",
        Good.Stone.Name,
        Good.IronOre.Name,
        Good.Iron.Name,
        Good.Coal.Name,
        Good.GoldOre.Name,
        Good.Gold.Name,
        Good.Shovel.Name,
        Good.Hammer.Name,
        Good.FishingRod.Name,
        Good.ButcherKnife.Name,
        Good.Scythe.Name,
        Good.Hatchet.Name,
        Good.Saw.Name,
        Good.Pickaxe.Name,
        Good.Pliers.Name,
        Good.Sword.Name,
        Good.Shield.Name,
    ];

    /// <summary>The numbering of the game: the original's numbers of the engine's stable types and goods.</summary>
    public static OpponentNumbering Original { get; } = new(OriginalBuilding, OriginalGood);

    // The goal of the type, which is its number, the castle's 24, and the boat builder's 3, whose goal names no type.
    static int? OriginalBuilding(BuildingType type) =>
        type == BuildingType.Castle ? CastleNumber
        : type == BuildingType.BoatBuilder ? BoatBuilderNumber
        : BuildGoals.GoalOf(type);

    static int? OriginalGood(string name) => Array.IndexOf(Goods, name) is >= 0 and var index ? index + 1 : null;

    /// <summary>The number the original gives the building type, 1 to 24, or null for a type the original lacks (a set's own type).</summary>
    public int? OfBuilding(BuildingType type) => building(type);

    /// <summary>The number the original gives the good named <paramref name="name"/>, 1 to 26, or null for a good the original lacks.</summary>
    public int? OfGood(string name) => good(name);

    /// <summary>Whether the type is one the original numbers 11, 21, 22, or 24: the guard hut, the watchtower, the large castle, or the castle.</summary>
    public bool IsMilitary(BuildingType type) => OfBuilding(type) is 11 or 21 or 22 or 24;
}
