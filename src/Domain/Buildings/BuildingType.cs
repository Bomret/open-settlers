using System;

namespace OpenSettlers.Domain.Buildings;

/// <summary>
/// A kind of building (<c>docs/rules/build-sites.md</c>): the entry of the <see cref="ContentCatalog"/> that its <see cref="Name"/> names
/// (ADR 0020). The stable name is the type's whole identity: equality, hashing, and text go by it. The facts of a type are the entry's,
/// read through <see cref="RuleTables"/>; the original's number of a type is an attribute of the entry that a source of the original's
/// data sets and the exporters read, and whose presence the readout reads. The type of a slot that holds no building is <see cref="None"/>, which has no name and is never an entry.
/// </summary>
public readonly record struct BuildingType
{
    readonly string? _name;

    /// <summary>The type's stable name (<c>woodcutter-hut</c>); empty for the type of a slot that holds no building.</summary>
    public string Name
    {
        get => _name ?? "";
        init => _name = value;
    }

    /// <summary>Whether <paramref name="other"/> is the type with this stable name.</summary>
    public bool Equals(BuildingType other) => string.Equals(Name, other.Name, StringComparison.Ordinal);

    /// <summary>A hash of the stable name that is the same on every run.</summary>
    public override int GetHashCode() => (int)Fnv1a.Of(Name);

    /// <summary>Whether this is the type of a slot that holds no building.</summary>
    public bool IsNone => Name.Length == 0;

    /// <summary>The castle, a storage with a door of its own, built from no needs.</summary>
    public static BuildingType Castle => new() { Name = "castle" };

    /// <summary>
    /// The boat builder, a small building whose worker takes a hammer (<c>docs/rules/boat-builder.md</c>). **Inferred** name: the manual's
    /// boat builder (PDF page 56).
    /// </summary>
    public static BuildingType BoatBuilder => new() { Name = "boat-builder" };

    /// <summary>
    /// The woodcutter's hut: its handler asks for the job of the woodcutter, whose work is to cut trees
    /// (<c>docs/rules/woodcutting.md</c>).
    /// </summary>
    public static BuildingType Woodcutter => new() { Name = "woodcutter-hut" };

    /// <summary>The stonecutter's hut, a small building (<c>docs/rules/build-sites.md</c>, "The four types"). **Inferred** name.</summary>
    public static BuildingType Stonecutter => new() { Name = "stonecutter-hut" };

    /// <summary>The forester's hut, a small building (<c>docs/rules/build-sites.md</c>, "The four types"). **Inferred** name.</summary>
    public static BuildingType Forester => new() { Name = "forester-hut" };

    /// <summary>The sawmill, a large building (<c>docs/rules/build-sites.md</c>, "The four types"). **Inferred** name.</summary>
    public static BuildingType Sawmill => new() { Name = "sawmill" };

    /// <summary>
    /// The fisher's hut, a small building (<c>docs/rules/food-buildings.md</c>): its worker's walk ends by the water with the put of
    /// fish.
    /// </summary>
    public static BuildingType Fisher => new() { Name = "fisher-hut" };

    /// <summary>The farm, a large building: its worker's walk ends with the put of grain (<c>docs/rules/food-buildings.md</c>).</summary>
    public static BuildingType Farm => new() { Name = "farm" };

    /// <summary>The butcher, a large building: its job takes in pigs and puts meat (<c>docs/rules/food-buildings.md</c>).</summary>
    public static BuildingType Butcher => new() { Name = "butcher" };

    /// <summary>
    /// The pig farm, a large building and the farm's twin in size, materials, and scaffold: its job takes in grain and puts pigs
    /// (<c>docs/rules/food-buildings.md</c>).
    /// </summary>
    public static BuildingType PigFarm => new() { Name = "pig-farm" };

    /// <summary>
    /// The mill, a small building: its job takes in grain and puts flour
    /// (<c>docs/rules/food-buildings.md</c>).
    /// </summary>
    public static BuildingType Mill => new() { Name = "mill" };

    /// <summary>The baker, a large building: its job takes in flour and puts bread (<c>docs/rules/food-buildings.md</c>).</summary>
    public static BuildingType Baker => new() { Name = "baker" };

    /// <summary>
    /// The guard hut, the smallest military building (<c>docs/rules/military-buildings.md</c>). **Inferred** name: the manual calls it the
    /// guard hut.
    /// </summary>
    public static BuildingType GuardHut => new() { Name = "guard-hut" };

    /// <summary>The watchtower, a large military building (<c>docs/rules/military-buildings.md</c>). **Inferred** name: the manual calls it the watch tower.</summary>
    public static BuildingType Watchtower => new() { Name = "watchtower" };

    /// <summary>
    /// The large castle, the largest military building: a building of its own, no storage, and none of the first castle
    /// (<see cref="Castle"/>) (<c>docs/rules/military-buildings.md</c>). **Inferred** name: the manual calls it a castle.
    /// </summary>
    public static BuildingType LargeCastle => new() { Name = "large-castle" };

    /// <summary>
    /// The granite mine, a mine (<c>docs/rules/mining-buildings.md</c>). **Inferred** name: the handler of the type 5 asks for job 9 and reads
    /// the first of the four mine words of the player block; the manual lists the granite mine with the other three mines, and the survey
    /// ordered the mines granite, coal, iron, gold. The miner's digging confirms which deposit it takes.
    /// </summary>
    public static BuildingType GraniteMine => new() { Name = "granite-mine" };

    /// <summary>The coal mine, the second mine type (<c>docs/rules/mining-buildings.md</c>). **Inferred** name, as <see cref="GraniteMine"/>.</summary>
    public static BuildingType CoalMine => new() { Name = "coal-mine" };

    /// <summary>The iron mine, the third mine type (<c>docs/rules/mining-buildings.md</c>). **Inferred** name, as <see cref="GraniteMine"/>.</summary>
    public static BuildingType IronMine => new() { Name = "iron-mine" };

    /// <summary>The gold mine, the fourth mine type (<c>docs/rules/mining-buildings.md</c>). **Inferred** name, as <see cref="GraniteMine"/>.</summary>
    public static BuildingType GoldMine => new() { Name = "gold-mine" };

    /// <summary>
    /// The iron smelter, a large building whose worker is the smelter worker, job 10 (<c>docs/rules/mining-buildings.md</c>). **Inferred**
    /// name: the manual's iron foundry (PDF page 50).
    /// </summary>
    public static BuildingType IronSmelter => new() { Name = "iron-smelter" };

    /// <summary>
    /// The gold smelter, a large building that asks for the same worker as the <see cref="IronSmelter"/> (<c>docs/rules/mining-buildings.md</c>).
    /// **Inferred** name: the manual's gold foundry (PDF page 50).
    /// </summary>
    public static BuildingType GoldSmelter => new() { Name = "gold-smelter" };

    /// <summary>
    /// The toolmaker, a large building whose worker needs a hammer and a saw (<c>docs/rules/mining-buildings.md</c>). **Inferred** name: the
    /// manual's tool maker (PDF page 65).
    /// </summary>
    public static BuildingType Toolmaker => new() { Name = "toolmaker" };

    /// <summary>
    /// The weaponsmith, a large building whose worker needs a hammer and pliers (<c>docs/rules/mining-buildings.md</c>). **Inferred** name:
    /// the manual's blacksmith, who makes the swords and shields (PDF pages 52 and 58).
    /// </summary>
    public static BuildingType Weaponsmith => new() { Name = "weaponsmith" };

    /// <summary>The storehouse: a storage like the castle (<c>docs/rules/removal.md</c>).</summary>
    public static BuildingType Storehouse => new() { Name = "storehouse" };

    /// <summary>The type of a slot no building holds.</summary>
    public static BuildingType None => default;

    /// <inheritdoc />
    public override string ToString() => Name;
}
