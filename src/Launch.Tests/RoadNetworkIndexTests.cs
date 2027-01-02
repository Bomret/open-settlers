using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The road network finds the road at a side of a flag by an index, because the searches of a late game ask for it many thousand times a tick.
// The index must give the road a look through the whole list gives.
[TestClass]
public sealed class RoadNetworkIndexTests
{
    // The first road of the list that leaves the flag in the direction.
    static Road? Listed(RoadNetwork network, int flag, int direction) =>
        network.Roads.FirstOrDefault(road =>
            (road.FromSlot == flag && road.FromDirection == direction)
            || (road.ToSlot == flag && road.ToDirection == direction)
        );

    static int Differences(RoadNetwork network, int flags) =>
        Enumerable
            .Range(0, flags * 6)
            .Count(side => !ReferenceEquals(network.RoadAt(side / 6, side % 6), Listed(network, side / 6, side % 6)));

    // Three computer players build for 12000 ticks while roads and flags are taken down, so roads are built, split, joined, and removed, and the
    // slots of flags are used again.
    [TestMethod]
    public void TheIndexGivesTheListedRoadOverAPlayedGameWithTakeDownsAndAfterItsRestore()
    {
        var tables = ComputerOpponentLayoutTests.Basic();
        var game = SeededOpponentsTests.Started(tables, "3:40:40:40,8:40:40:40,5:40:40:40");
        void TakeDown(int kind, int x, int y)
        {
            var node = game.Map.Index(x, y);
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = game.Map.At(node).Owner.PlayerNumber,
                    Kind = kind,
                    X = node % game.Map.Size.Width,
                    Y = node / game.Map.Size.Width,
                }
            );
        }

        var gone = 0;
        while (game.TickCount < 12000)
        {
            if (game.TickCount % 1000 == 0)
            {
                // The flags that join two roads go, and every other flag's command is refused.
                foreach (var flag in game.Flags.Where(flag => !flag.IsFree))
                {
                    TakeDown(CommandKind.RemoveFlag, flag.X, flag.Y);
                }
            }
            else if (game.TickCount % 1000 == 500 && game.Network.Roads.Count > 0)
            {
                var road = game.Network.Roads[(int)(game.TickCount / 1000) % game.Network.Roads.Count];
                var (flag, (dx, dy)) = (game.Flags[road.FromSlot], Direction.Steps[road.Directions[0].Value]);
                TakeDown(CommandKind.RemoveRoad, flag.X + dx, flag.Y + dy);
            }

            var before = game.Network.Roads.ToList();
            game.Tick();
            gone += before.Count(road => !game.Network.Roads.Contains(road, ReferenceEqualityComparer.Instance));
            Differences(game.Network, game.Flags.Count)
                .Should()
                .Be(0, because: $"tick {game.TickCount} keeps the index");
        }

        gone.Should().BeGreaterThan(20, because: "roads must leave the list for the index to follow");
        var restored = GameFactory.Restore(tables, game.State());
        restored.Network.Roads.Should().NotBeEmpty();
        Differences(restored.Network, restored.Flags.Count).Should().Be(0);
    }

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
