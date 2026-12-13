using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The list of captured flags of a computer player (docs/rules/computer-flag-roads.md, "The captured list"): a position goes into the first
// empty entry, and a full list drops it (0x430b9b).
[TestClass]
public sealed class CapturedFlagsTests
{
    [TestMethod]
    public void ANinthPositionAddedToAFullListIsDropped()
    {
        var list = new CapturedFlags();
        for (var i = 0; i < CapturedFlags.Capacity; i++)
        {
            list.Add(i, 2 * i);
        }

        list.Add(99, 99);

        Enumerable
            .Range(0, CapturedFlags.Capacity)
            .Select(i => list[i])
            .Should()
            .Equal(
                Enumerable.Range(0, CapturedFlags.Capacity).Select(i => ((int X, int Y)?)(i, 2 * i)),
                because: "the full list keeps its eight entries and takes no ninth"
            );
    }
}
