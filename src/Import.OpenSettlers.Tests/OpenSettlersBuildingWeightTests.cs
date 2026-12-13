using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The weights of the basic set's building types are the project's own (INV-0001, ADR 0018): none of them is the weight the History Edition
// holds for the same type.
public sealed partial class OpenSettlersRuleTablesTests
{
    // The History Edition's table at 0x41e615 by stable name, as the importer's test pins it (ProgramTablesTests,
    // EachTypeTakesItsWeightFromTheTableAt0x41e615). The basic set never reads it; it is the table the basic set must not equal.
    static readonly Dictionary<string, int> HistoryEditionWeights = new()
    {
        ["castle"] = 20,
        ["fisher-hut"] = 2,
        ["woodcutter-hut"] = 2,
        ["stonecutter-hut"] = 2,
        ["forester-hut"] = 2,
        ["granite-mine"] = 5,
        ["coal-mine"] = 5,
        ["iron-mine"] = 5,
        ["gold-mine"] = 5,
        ["guard-hut"] = 3,
        ["farm"] = 6,
        ["pig-farm"] = 6,
        ["butcher"] = 4,
        ["mill"] = 5,
        ["baker"] = 4,
        ["sawmill"] = 7,
        ["iron-smelter"] = 7,
        ["toolmaker"] = 9,
        ["weaponsmith"] = 4,
        ["watchtower"] = 8,
        ["large-castle"] = 15,
        ["gold-smelter"] = 6,
    };

    [TestMethod]
    public void NoBuildingTypeOfTheBasicSetWeighsWhatTheHistoryEditionHoldsForTheSameType()
    {
        var buildings = Checked().Catalog.Buildings.ToDictionary(entry => entry.Name);

        foreach (var (name, original) in HistoryEditionWeights)
        {
            buildings[name]
                .Weight.Should()
                .NotBe(original, because: $"{name} states an invented weight, not the program's");
        }
    }

    [TestMethod]
    public void EveryBuildingTypeOfTheBasicSetStatesAWeightAboveZero()
    {
        Checked().Catalog.Buildings.Should().OnlyContain(entry => entry.Weight > 0);
    }
}
