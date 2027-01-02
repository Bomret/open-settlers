using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.PlayRuns;

// The play script's save step, save <slot> <name>.
[TestClass]
public sealed class SaveStepTests
{
    [TestMethod]
    [DataRow("save 1 first", 1, "first")]
    [DataRow("save 10 after the  \"fight\" /1", 10, "after the \"fight\" /1")]
    public void TheStepNamesASlotAndTheRestOfTheLineIsTheName(string line, int slot, string name)
    {
        var script = PlayScript.Parse(line, "play/t.play");

        script.Problems.Should().BeEmpty();
        script
            .Steps.Should()
            .Equal(
                new SaveStep
                {
                    Line = 1,
                    Slot = slot,
                    Name = name,
                }
            );
    }

    [TestMethod]
    [DataRow("save", "'save' takes a slot and a name, found 0")]
    [DataRow("save 1", "'save' takes a slot and a name, found 1")]
    [DataRow("save 0 x", "'0' is not a save slot of 1 to 10")]
    [DataRow("save 11 x", "'11' is not a save slot of 1 to 10")]
    [DataRow("save a x", "'a' is not a save slot of 1 to 10")]
    public void AnotherSlotOrNoNameIsAProblem(string line, string problem) =>
        PlayScript.Parse(line, "play/t.play").Problems.Single().Should().Contain(problem);
}
