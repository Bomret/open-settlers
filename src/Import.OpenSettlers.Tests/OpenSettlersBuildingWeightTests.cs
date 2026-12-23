using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using static OpenSettlers.Tests.BasicSet;

namespace OpenSettlers.Tests;

// The weights of the basic set's building types are the project's own (INV-0001, ADR 0018): none of them is the weight the History Edition
// holds for the same type (HistoryEditionBuildingWeights, the table at 0x41e615 the importer's test pins). The basic set never reads it.
[TestClass]
public sealed class OpenSettlersBuildingWeightTests
{
    [TestMethod]
    public void NoBuildingTypeOfTheBasicSetWeighsWhatTheHistoryEditionHoldsForTheSameType()
    {
        // The charcoal burner is the type the original lacks.
        var shared = Checked().Catalog.Buildings.Where(entry => entry.Name != "charcoal-burner").ToList();

        shared.Should().HaveCount(23, because: "the basic set draws every type of the original's table");
        foreach (var entry in shared)
        {
            entry
                .Weight.Should()
                .NotBe(
                    HistoryEditionBuildingWeights.Of(new BuildingType { Name = entry.Name }),
                    because: $"{entry.Name} states an invented weight, not the program's"
                );
        }
    }

    [TestMethod]
    public void EveryBuildingTypeOfTheBasicSetStatesAWeightAboveZero()
    {
        Checked().Catalog.Buildings.Should().OnlyContain(entry => entry.Weight > 0);
    }
}
