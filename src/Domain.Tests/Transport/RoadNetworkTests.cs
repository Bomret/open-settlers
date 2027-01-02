using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Transport;

// The road network answers the road at a side of a flag from an index. RoadNetworkIndexTests in the launch tests holds the index against the road list of
// a played game.
[TestClass]
public sealed class RoadNetworkTests
{
    // No rule puts two roads on one side of a flag. Where a list holds two, the first counts, and the second after the first is gone.
    [TestMethod]
    public void TheFirstOfTwoRoadsAtOneSideCountsAndTheSecondOnceItIsGone()
    {
        static Road From(int slot, int to) =>
            new()
            {
                FromSlot = slot,
                FromDirection = new Direction { Value = 2 },
                ToSlot = to,
                ToDirection = new Direction { Value = 5 },
                Directions = [new Direction { Value = 2 }],
                Water = false,
            };
        var (first, second) = (From(0, 1), From(0, 2));
        var network = new RoadNetwork();
        network.Add(first);
        network.Add(second);

        network.RoadAt(0, 2).Should().BeSameAs(first);
        network.Remove(first);

        network.RoadAt(0, 2).Should().BeSameAs(second);
        network.RoadAt(1, 5).Should().BeNull();
    }
}
