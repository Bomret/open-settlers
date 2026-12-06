using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The territory update over typed state with made-up weights (TestCatalog): the rules of the update that need no program table. The
// emulator comparison with the program's weights is TerritoryUpdateTests in the adapters' tests.
[TestClass]
public sealed class TerritoryTests
{
    sealed class Rig(Map map, BuildingTable buildings, Territory territory)
    {
        public Map Map => map;

        public Territory Territory => territory;

        public Building Add(BuildingType type, int x, int y, int player = 0, bool knight = false, bool site = false)
        {
            var building = new Building(type, x, y, 0, constructing: site || type == BuildingType.Castle)
            {
                Player = player,
            };
            if (knight)
            {
                building.Knights.Add(1);
                building.Occupied = true;
            }

            buildings.Add(building);

            return building;
        }

        public int Owned(int player) =>
            Enumerable.Range(0, Map.Count).Count(index => Map.At(index).Owner == Owner.Player(player));
    }

    static Rig NewRig(int size = 1)
    {
        var map = new Map(MapSize.Offered[size - 1]);
        var buildings = new BuildingTable();

        return new Rig(map, buildings, new Territory(map, buildings, MadeProgram.Made()));
    }

    [TestMethod]
    public void ACastleClaimsItsNodeAndEveryNodeWithinEightSteps()
    {
        var rig = NewRig();
        rig.Add(BuildingType.Castle, 15, 5);

        rig.Territory.Update(15, 5);

        rig.Territory.OwnedNodes(0).Should().Be(217);
    }

    [TestMethod]
    public void ANodeThatLosesItsOwnerIsHandedToTheTakeDownWithNoOwnerAndItsOldOwnersCountFallen()
    {
        var rig = NewRig();
        rig.Add(BuildingType.Castle, 15, 5);
        var tower = rig.Add(BuildingType.Watchtower, 19, 5, knight: true);
        rig.Territory.Update(15, 5);
        rig.Territory.Update(19, 5);
        var grown = rig.Territory.OwnedNodes(0);
        var seen = new List<(int X, int Y, bool Nobody, int Count)>();
        rig.Territory.TakeDownLost = (x, y) =>
            seen.Add((x, y, rig.Map.At(x, y).Owner.IsNobody, rig.Territory.OwnedNodes(0)));
        tower.IsDemolishing = true;

        rig.Territory.Update(19, 5);

        rig.Territory.OwnedNodes(0).Should().Be(217, because: "the castle's nodes stay");
        seen.Count.Should().Be(grown - 217, because: "one call for each lost node");
        seen.All(node => node.Nobody).Should().BeTrue(because: "the node holds no owner while the take-down runs");
        seen.Select(node => node.Count)
            .ToList()
            .Should()
            .Equal(
                Enumerable.Range(0, seen.Count).Select(call => grown - 1 - call).ToList(),
                because: "the count has fallen by the node already"
            );
        rig.Owned(0).Should().Be(217);
    }

    [TestMethod]
    public void ASiteAnUnoccupiedBuildingAndABurningBuildingClaimNothing()
    {
        var rig = NewRig();
        rig.Add(BuildingType.Castle, 15, 5);
        rig.Territory.Update(15, 5);
        rig.Add(BuildingType.GuardHut, 15, 20, site: true);
        rig.Add(BuildingType.Watchtower, 15, 24);
        rig.Add(BuildingType.LargeCastle, 20, 20, knight: true).IsDemolishing = true;

        foreach (var (x, y) in new[] { (15, 20), (15, 24), (20, 20) })
        {
            rig.Territory.Update(x, y);
        }

        rig.Territory.OwnedNodes(0).Should().Be(217);
    }

    [TestMethod]
    public void AnOccupiedBuildingAddsItsNodesAndTwoClaimsOfOnePlayerCountANodeOnce()
    {
        var rig = NewRig();
        rig.Add(BuildingType.Castle, 15, 5);
        rig.Territory.Update(15, 5);
        rig.Add(BuildingType.GuardHut, 20, 9, knight: true);
        rig.Territory.Update(20, 9);

        rig.Territory.OwnedNodes(0).Should().Be(rig.Owned(0));
        (rig.Territory.OwnedNodes(0) > 217).Should().BeTrue();
    }

    [TestMethod]
    public void AClaimReachingAcrossTheEdgeOfTheSmallestMapCountsEachNodeOnce()
    {
        var rig = NewRig();
        rig.Add(BuildingType.Castle, 28, 28);
        rig.Territory.Update(28, 28);
        rig.Add(BuildingType.GuardHut, 3, 2, knight: true);
        rig.Territory.Update(3, 2);

        rig.Territory.OwnedNodes(0).Should().Be(rig.Owned(0));
        rig.Map.At(0, 0).Owner.Should().Be(Owner.Player(0));
    }

    [TestMethod]
    public void WhereTwoPlayersWeighTheSameTheLowerNumberedPlayerGetsTheNode()
    {
        var rig = NewRig();
        rig.Add(BuildingType.Castle, 20, 8, player: 1);
        rig.Add(BuildingType.Castle, 8, 8);

        rig.Territory.Update(14, 8);

        rig.Map.At(14, 8).Owner.Should().Be(Owner.Player(0));
    }

    [TestMethod]
    public void ANodeGoesToTheHeavierClaimAndEachPlayersCountFollows()
    {
        var rig = NewRig();
        rig.Add(BuildingType.Castle, 20, 8, player: 1);
        rig.Territory.Update(20, 8);
        rig.Add(BuildingType.Castle, 8, 8);
        rig.Territory.Update(8, 8);

        rig.Map.At(15, 8).Owner.Should().Be(Owner.Player(1));
        rig.Territory.OwnedNodes(0).Should().Be(rig.Owned(0));
        rig.Territory.OwnedNodes(1).Should().Be(rig.Owned(1));
    }

    // The update runs on a castle's placement, a military building's first knight, and a removal, never on every tick: a node of the
    // castle's territory whose owner is cleared behind the game's back stays clear over ticks that change no claim, where an update
    // on each tick would give it back.
    [TestMethod]
    public void TicksThatChangeNoClaimRunNoUpdate()
    {
        var game = GameBench.Create(MadeProgram.Made(), GameBench.Flat());
        GameBench.Apply(game, CommandKind.PlaceCastle, 15, 5).Should().BeTrue();
        game.Map.At(18, 5).Owner.Should().Be(Owner.Player(0), because: "the castle claims the node");
        game.Map.At(18, 5).Owner = Owner.Nobody;

        GameBench.Run(game, 200);

        game.Map.At(18, 5).Owner.IsNobody.Should().BeTrue();
    }
}
