using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The opponent's numbering against the install's catalog, which the Application tests cannot reach: it keeps the History Edition opponent's
// statistics on the numbers the program gives (ADR 0024), now that the recorded suites run on codeless catalogs.
[TestClass]
public sealed class OpponentNumberingInstallTests
{
    [TestMethod]
    [TestCategory(Needs.Install)]
    public void EveryBuildingTypeOfTheInstallThatTheOpponentNumbersHasTheNumberTheInstallGivesIt()
    {
        var entries = TestProgram
            .Tables()
            .Catalog.Buildings.Where(entry => entry.OriginalCode is >= 1 and <= 24)
            .ToArray();

        entries.Should().HaveCount(24, because: "the original numbers 24 building types for the opponent");
        foreach (var entry in entries)
        {
            OpponentNumbering
                .Original.OfBuilding(new BuildingType { Name = entry.Name })
                .Should()
                .Be(entry.OriginalCode, because: entry.Name);
        }
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void EveryGoodOfTheInstallHasTheNumberTheInstallGivesIt()
    {
        var entries = TestProgram.Tables().Catalog.Goods.Where(entry => entry.OriginalCode is >= 1 and <= 26).ToArray();

        entries.Should().HaveCount(26, because: "the original numbers 26 goods for the opponent");
        foreach (var entry in entries)
        {
            OpponentNumbering.Original.OfGood(entry.Name).Should().Be(entry.OriginalCode, because: entry.Name);
        }
    }
}
