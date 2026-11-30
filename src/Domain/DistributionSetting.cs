using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Domain;

/// <summary>
/// One distribution setting of a player (<c>CONTEXT.md</c>, <c>docs/rules/distribution.md</c>): the rank base of one building type's
/// request for one good, or the weight of one tool. The stable name is the setting's whole identity (<c>coal-mine-food</c>,
/// <c>hatchet-weight</c>). The original keeps each as a 16-bit word of the player block; <see cref="Offset"/> is where.
/// </summary>
public readonly record struct DistributionSetting
{
    /// <summary>The most a setting's slider shows: the steps of the panels run 0 to this (<c>0x448b65</c>, <c>0x448f55</c>).</summary>
    public const int MaxStep = 50;

    /// <summary>The words one step of a slider adds (<c>0x51e</c>, the multiplier of the click handlers).</summary>
    public const int WordsPerStep = 0x51e;

    readonly string? _name;

    /// <summary>The setting's stable name; empty for no setting.</summary>
    public string Name
    {
        get => _name ?? "";
        init => _name = value;
    }

    /// <summary>The setting with this stable name, or null where none has it.</summary>
    public static DistributionSetting? Named(string name)
    {
        foreach (var (setting, _) in All)
        {
            if (setting.Name == name)
            {
                return setting;
            }
        }

        return null;
    }

    /// <summary>The offset of the setting's word in the player block of the original, from the player pointer (negative for a tool weight).</summary>
    public int Offset
    {
        get
        {
            var name = Name;

            return All.First(entry => entry.Setting.Name == name).Offset;
        }
    }

    /// <summary>The word a step of the slider stores: the step times <see cref="WordsPerStep"/>.</summary>
    public static ushort WordOfStep(int step) => (ushort)(step * WordsPerStep);

    static DistributionSetting Make(string name) => new() { Name = name };

    /// <summary>Food to the granite mine (<c>+0x140</c>, read by the handler at <c>0x42db65</c>).</summary>
    public static DistributionSetting GraniteMineFood => Make("granite-mine-food");

    /// <summary>Food to the coal mine (<c>+0x142</c>, <c>0x42dc43</c>).</summary>
    public static DistributionSetting CoalMineFood => Make("coal-mine-food");

    /// <summary>Food to the iron mine (<c>+0x144</c>, <c>0x42dd21</c>).</summary>
    public static DistributionSetting IronMineFood => Make("iron-mine-food");

    /// <summary>Food to the gold mine (<c>+0x146</c>, <c>0x42ddff</c>).</summary>
    public static DistributionSetting GoldMineFood => Make("gold-mine-food");

    /// <summary>Planks to a building site's request (<c>+0x148</c>, <c>0x42d786</c>).</summary>
    public static DistributionSetting ConstructionPlanks => Make("construction-planks");

    /// <summary>Planks to the boat builder (<c>+0x14a</c>, <c>0x42e4f3</c>).</summary>
    public static DistributionSetting BoatBuilderPlanks => Make("boat-builder-planks");

    /// <summary>Planks to the toolmaker (<c>+0x14c</c>, <c>0x42e5ec</c>).</summary>
    public static DistributionSetting ToolmakerPlanks => Make("toolmaker-planks");

    /// <summary>Iron to the toolmaker (<c>+0x14e</c>, <c>0x42e65d</c>).</summary>
    public static DistributionSetting ToolmakerIron => Make("toolmaker-iron");

    /// <summary>Iron to the weaponsmith (<c>+0x150</c>, <c>0x42e7b0</c>).</summary>
    public static DistributionSetting WeaponsmithIron => Make("weaponsmith-iron");

    /// <summary>Coal to the iron smelter (<c>+0x152</c>, <c>0x42dee1</c>).</summary>
    public static DistributionSetting IronSmelterCoal => Make("iron-smelter-coal");

    /// <summary>Coal to the gold smelter (<c>+0x154</c>, <c>0x42e026</c>).</summary>
    public static DistributionSetting GoldSmelterCoal => Make("gold-smelter-coal");

    /// <summary>Coal to the weaponsmith (<c>+0x156</c>, <c>0x42e73f</c>).</summary>
    public static DistributionSetting WeaponsmithCoal => Make("weaponsmith-coal");

    /// <summary>Grain to the pig farm (<c>+0x158</c>, <c>0x42e184</c>).</summary>
    public static DistributionSetting PigFarmGrain => Make("pig-farm-grain");

    /// <summary>Grain to the mill (<c>+0x15a</c>, <c>0x42e34f</c>).</summary>
    public static DistributionSetting MillGrain => Make("mill-grain");

    /// <summary>The weight of the shovel among the tools the toolmaker makes (<c>-0x80</c>). **Inferred** tool.</summary>
    public static DistributionSetting ShovelWeight => Make("shovel-weight");

    /// <summary>The weight of the hammer (<c>-0x7e</c>). **Inferred** tool.</summary>
    public static DistributionSetting HammerWeight => Make("hammer-weight");

    /// <summary>The weight of the fishing rod (<c>-0x7c</c>). **Inferred** tool.</summary>
    public static DistributionSetting FishingRodWeight => Make("fishing-rod-weight");

    /// <summary>The weight of the butcher's knife (<c>-0x7a</c>). **Inferred** tool.</summary>
    public static DistributionSetting ButcherKnifeWeight => Make("butcher-knife-weight");

    /// <summary>The weight of the scythe (<c>-0x78</c>). **Inferred** tool.</summary>
    public static DistributionSetting ScytheWeight => Make("scythe-weight");

    /// <summary>The weight of the hatchet (<c>-0x76</c>). **Inferred** tool.</summary>
    public static DistributionSetting HatchetWeight => Make("hatchet-weight");

    /// <summary>The weight of the saw (<c>-0x74</c>). **Inferred** tool.</summary>
    public static DistributionSetting SawWeight => Make("saw-weight");

    /// <summary>The weight of the pickaxe (<c>-0x72</c>). **Inferred** tool.</summary>
    public static DistributionSetting PickaxeWeight => Make("pickaxe-weight");

    /// <summary>The weight of the pliers (<c>-0x70</c>). **Inferred** tool.</summary>
    public static DistributionSetting PliersWeight => Make("pliers-weight");

    /// <summary>Every setting with the offset of its word in the player block, in the order of the offsets.</summary>
    public static IReadOnlyList<(DistributionSetting Setting, int Offset)> All { get; } =
    [
        (ShovelWeight, -0x80),
        (HammerWeight, -0x7e),
        (FishingRodWeight, -0x7c),
        (ButcherKnifeWeight, -0x7a),
        (ScytheWeight, -0x78),
        (HatchetWeight, -0x76),
        (SawWeight, -0x74),
        (PickaxeWeight, -0x72),
        (PliersWeight, -0x70),
        (GraniteMineFood, 0x140),
        (CoalMineFood, 0x142),
        (IronMineFood, 0x144),
        (GoldMineFood, 0x146),
        (ConstructionPlanks, 0x148),
        (BoatBuilderPlanks, 0x14a),
        (ToolmakerPlanks, 0x14c),
        (ToolmakerIron, 0x14e),
        (WeaponsmithIron, 0x150),
        (IronSmelterCoal, 0x152),
        (GoldSmelterCoal, 0x154),
        (WeaponsmithCoal, 0x156),
        (PigFarmGrain, 0x158),
        (MillGrain, 0x15a),
    ];

    /// <summary>The setting whose word the original keeps at the offset, or null.</summary>
    public static DistributionSetting? AtOffset(int offset)
    {
        foreach (var entry in All)
        {
            if (entry.Offset == offset)
            {
                return entry.Setting;
            }
        }

        return null;
    }

    /// <summary>Whether <paramref name="other"/> has this stable name.</summary>
    public bool Equals(DistributionSetting other) => string.Equals(Name, other.Name, StringComparison.Ordinal);

    /// <summary>A hash of the name.</summary>
    public override int GetHashCode() => (int)Fnv1a.Of(Name);

    /// <inheritdoc/>
    public override string ToString() => Name;
}
