using System;
using System.Collections.Generic;

namespace OpenSettlers.Domain.Goods;

/// <summary>
/// A kind of good (<c>docs/rules/goods.md</c>): the entry of the <see cref="ContentCatalog"/> that its <see cref="Name"/> names (ADR 0020).
/// The stable name is the good's whole identity: equality, hashing, and text go by it. The facts of a good are the entry's, read through
/// <see cref="RuleTables"/>; the original's number of a good is an attribute of the entry that a source of the original's data sets and the
/// exporters read, and whose presence the readout reads. No good is <see cref="None"/>, which has no name and is never an entry.
/// </summary>
public readonly record struct Good
{
    readonly string? _name;

    /// <summary>The good's stable name (<c>log</c>); empty for no good.</summary>
    public string Name
    {
        get => _name ?? "";
        init => _name = value;
    }

    /// <summary>Whether <paramref name="other"/> is the good with this stable name.</summary>
    public bool Equals(Good other) => string.Equals(Name, other.Name, StringComparison.Ordinal);

    /// <summary>A hash of the stable name that is the same on every run.</summary>
    public override int GetHashCode() => (int)Fnv1a.Of(Name);

    /// <summary>No good.</summary>
    public static Good None => default;

    /// <summary>
    /// The log: the woodcutter puts it on his flag (<c>0x438013</c>, <c>docs/rules/woodcutting.md</c>), and the castle's word for
    /// it, <c>0x12</c> of the storage item, rises with each delivered log.
    /// </summary>
    public static Good Log => new() { Name = "log" };

    /// <summary>
    /// The plank: a building site's request for planks (class 1 of the request word at <c>0x42</c>, row 8 of
    /// <c>0x464117</c>) takes the castle's stock word of this good (<c>docs/rules/construction-materials.md</c>).
    /// </summary>
    public static Good Plank => new() { Name = "plank" };

    /// <summary>
    /// The stone: the stonecutter puts it on his flag (<c>0x438182</c>), and a building site's request for stones (class 4 of
    /// the request word at <c>0x44</c>, row 10 of <c>0x464117</c>) takes the castle's stock word of this good.
    /// </summary>
    public static Good Stone => new() { Name = "stone" };

    /// <summary>
    /// The boat: the boat builder carries it out to his flag, good 9 (the byte 11 of the step out, <c>0x432de3</c>,
    /// <c>docs/rules/boat-builder.md</c>). A road's request makes a boatman of a settler without a job and a boat of the same storage
    /// (<c>0x42b4bc</c>, <c>docs/rules/carriers.md</c>, "The boatman").
    /// </summary>
    public static Good Boat => new() { Name = "boat" };

    /// <summary>
    /// The fish: the fisher's walk ends with the put of it on his flag (<c>0x43837f</c>); its class is class 0 of the request word
    /// at <c>0x42</c>, which the meat and the bread share (<c>docs/rules/food-buildings.md</c>). **Inferred** name.
    /// </summary>
    public static Good Fish => new() { Name = "fish" };

    /// <summary>
    /// The pig: the job of the type 0xe puts it (<c>0x433577</c>) and the job of the type 0xd takes it in (class 3 of the
    /// request word at <c>0x42</c>, <c>0x43d249</c>). **Inferred** name.
    /// </summary>
    public static Good Pig => new() { Name = "pig" };

    /// <summary>The meat: the job of the type 0xd puts it (<c>0x4333a5</c>); class 0 of the word at <c>0x42</c>. **Inferred** name.</summary>
    public static Good Meat => new() { Name = "meat" };

    /// <summary>
    /// The grain: the farm's walk ends with the put of it (<c>0x43847d</c>), and the jobs of the types 0xe and 0xf take it in
    /// (class 4 of the request word at <c>0x42</c>, <c>0x43d1e1</c> and <c>0x43d3b0</c>). **Inferred** name.
    /// </summary>
    public static Good Grain => new() { Name = "grain" };

    /// <summary>
    /// The flour: the job of the type 0xf puts it (<c>0x433a1e</c>) and the job of the type 0x10 takes it in (class 5 of the
    /// request word at <c>0x42</c>, <c>0x43d44c</c>). **Inferred** name.
    /// </summary>
    public static Good Flour => new() { Name = "flour" };

    /// <summary>The bread: the job of the type 0x10 puts it (<c>0x43384f</c>); class 0 of the word at <c>0x42</c>. **Inferred** name.</summary>
    public static Good Bread => new() { Name = "bread" };

    /// <summary>
    /// The sword: a new knight takes one from the castle's stock (<c>0x428a75</c>, <c>docs/rules/new-settlers.md</c>), and the weaponsmith makes it
    /// first of a pair (good 25, <c>0x4330be</c>, <c>docs/rules/weaponsmithing.md</c>). **Inferred** name; the sprite of good 25 is a blade.
    /// </summary>
    public static Good Sword => new() { Name = "sword" };

    /// <summary>
    /// The shield: a new knight takes one from the castle's stock (<c>0x428a75</c>), and the weaponsmith makes it second of a pair (good 26,
    /// <c>0x4330be</c>, <c>docs/rules/weaponsmithing.md</c>). **Inferred** name, by elimination.
    /// </summary>
    public static Good Shield => new() { Name = "shield" };

    /// <summary>
    /// The iron ore: the iron smelter asks for it in the second word of its flag's requests (class 1, <c>0x43d10f</c> to <c>0x43d131</c>) and takes
    /// it into its work (<c>0x434133</c>, <c>docs/rules/smelting.md</c>). **Inferred** name.
    /// </summary>
    public static Good IronOre => new() { Name = "iron-ore" };

    /// <summary>
    /// The iron: the iron smelter's work puts it on the flag (the byte 11 of the step out is 12, <c>0x4342df</c>). **Inferred** name.
    /// </summary>
    public static Good Iron => new() { Name = "iron" };

    /// <summary>
    /// The coal: both smelters ask for it in the first word of their flag's requests (class 2, <c>0x43d10f</c>) and take it into their work
    /// (<c>0x434133</c>). **Inferred** name.
    /// </summary>
    public static Good Coal => new() { Name = "coal" };

    /// <summary>
    /// The gold ore: the gold smelter asks for it in the second word of its flag's requests (class 0, <c>0x43d12c</c>). **Inferred** name.
    /// </summary>
    public static Good GoldOre => new() { Name = "gold-ore" };

    /// <summary>
    /// The gold: the gold smelter's work puts it on the flag (the byte 11 of the step out is 15, <c>0x4342ec</c>). **Inferred** name.
    /// </summary>
    public static Good Gold => new() { Name = "gold" };

    // The nine tools the toolmaker makes, the goods 16 to 24 of the original (<c>docs/rules/toolmaking.md</c>): the names are the catalogs' own.

    /// <summary>The shovel (good 16), the first of the toolmaker's tools.</summary>
    public static Good Shovel => new() { Name = "shovel" };

    /// <summary>The hammer (good 17).</summary>
    public static Good Hammer => new() { Name = "hammer" };

    /// <summary>The fishing rod (good 18).</summary>
    public static Good FishingRod => new() { Name = "fishing-rod" };

    /// <summary>The butcher's knife (good 19).</summary>
    public static Good ButcherKnife => new() { Name = "butcher-knife" };

    /// <summary>The scythe (good 20).</summary>
    public static Good Scythe => new() { Name = "scythe" };

    /// <summary>The hatchet (good 21).</summary>
    public static Good Hatchet => new() { Name = "hatchet" };

    /// <summary>The saw (good 22).</summary>
    public static Good Saw => new() { Name = "saw" };

    /// <summary>The pickaxe (good 23).</summary>
    public static Good Pickaxe => new() { Name = "pickaxe" };

    /// <summary>The pliers (good 24), the last of the toolmaker's tools.</summary>
    public static Good Pliers => new() { Name = "pliers" };

    /// <summary>The six food goods in the order the food readout shows them: fish, pig, meat, grain, flour, bread.</summary>
    public static IReadOnlyList<Good> Foods { get; } = [Fish, Pig, Meat, Grain, Flour, Bread];

    /// <summary>Whether this is no good.</summary>
    public bool IsNone => Name.Length == 0;

    /// <summary>The good's stable name.</summary>
    public override string ToString() => Name;
}
