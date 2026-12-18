using System;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The build task's goals 1 to 23 as the engine's building types (<c>docs/rules/computer-build.md</c>, "The goals"): the original's goal number is
/// the type code its placement builds (<c>0x46d832</c>, the counts of <c>0x449a63</c>), and each type has its stable name here, so the rule names
/// no original code (INV-0014). A type of a content set beyond the original's types has no goal, and goals 3 (the boat builder) and 24 and 25
/// (the geologist and the flag, which build no type) name none.
/// </summary>
static class BuildGoals
{
    // The goal of each type; the original's codes 1 to 0x17 but 3 (no engine type) and 0x18 (the castle, goal 24).
    static readonly (int Goal, BuildingType Type)[] Goals =
    [
        (1, BuildingType.Fisher),
        (2, BuildingType.Woodcutter),
        (4, BuildingType.Stonecutter),
        (5, BuildingType.GraniteMine),
        (6, BuildingType.CoalMine),
        (7, BuildingType.IronMine),
        (8, BuildingType.GoldMine),
        (9, BuildingType.Forester),
        (0xa, BuildingType.Storehouse),
        (0xb, BuildingType.GuardHut),
        (0xc, BuildingType.Farm),
        (0xd, BuildingType.Butcher),
        (0xe, BuildingType.PigFarm),
        (0xf, BuildingType.Mill),
        (0x10, BuildingType.Baker),
        (0x11, BuildingType.Sawmill),
        (0x12, BuildingType.IronSmelter),
        (0x13, BuildingType.Toolmaker),
        (0x14, BuildingType.Weaponsmith),
        (0x15, BuildingType.Watchtower),
        (0x16, BuildingType.LargeCastle),
        (0x17, BuildingType.GoldSmelter),
    ];

    /// <summary>The type goal <paramref name="goal"/> builds, or null for a goal with no engine type.</summary>
    public static BuildingType? TypeOf(int goal) =>
        Array.Find(Goals, entry => entry.Goal == goal) is { Type.IsNone: false } found ? found.Type : null;

    /// <summary>The goal of <paramref name="type"/>, or null for a type that has none.</summary>
    public static int? GoalOf(BuildingType type) =>
        Array.Find(Goals, entry => entry.Type == type) is { Type.IsNone: false } found ? found.Goal : null;

    /// <summary>
    /// Whether a computer player can build goal <paramref name="goal"/> in <paramref name="catalog"/>: the geologist and the flag always, a building
    /// goal where its type is an entry of the catalog that a player's placement builds, but the storehouse: the
    /// computer player places none (whether the original's does is open, <c>docs/milestones/m11-storehouse.md</c>).
    /// </summary>
    public static bool IsAvailable(ContentCatalog catalog, int goal) =>
        goal >= 24
        || (
            TypeOf(goal) is { } type
            && type != BuildingType.Storehouse
            && BuildingPlacement.PlaceableOf(catalog).Contains(type)
        );
}
