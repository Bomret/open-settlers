using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// Removing a military building (docs/rules/removal.md, "Taking a military building down"): its knights go home, its territory goes, and what
// stands on the nodes the player loses is taken down. The world is ConstructionWorld's: the castle at 15,5 with its flag at 16,6, a road
// from there to the flag at 18,6, and a building at 17,5 whose flag that is. The tables are made up, so no test needs the install; the
// program's own numbers are compared in MilitaryRemovalTests.
[TestClass]
public sealed class MilitaryRemovalLogicTests
{
    const int HutX = 17;
    const int HutY = 5;

    static Game Occupied(BuildingType type, int knights)
    {
        var game = ConstructionWorld.Create(handsOutGoods: true);
        Assert.IsTrue(game.PlaceFinishedBuilding(type, HutX, HutY), "the building stands");
        Until(game, () => game.Buildings[1].Knights.Count == knights);
        ConstructionWorld.Run(game, 600);
        Assert.AreEqual(knights, game.Buildings[1].Knights.Count, "the knights are inside");

        return game;
    }

    static void Until(Game game, Func<bool> done, int ticks = 3000)
    {
        for (var tick = 0; tick < ticks && !done(); tick++)
        {
            game.Tick();
        }
    }

    static void Remove(Game game, int x = HutX, int y = HutY) =>
        ConstructionWorld.Do(game, CommandKind.RemoveBuilding, x, y);

    // The building table drops its free slots from the end, so a burnt building's slot is free or gone.
    static bool Gone(Game game, int slot) => slot >= game.Buildings.Count || game.Buildings[slot].IsFree;

    static HashSet<(int X, int Y)> Owned(Game game) =>
        [
            .. Enumerable
                .Range(0, game.Map.Count)
                .Where(index => game.Map.At(index).Owner == Owner.Player(0))
                .Select(index => (index % game.Map.Size.Width, index / game.Map.Size.Width)),
        ];

    static Settler[] Knights(Game game) => [.. game.Settlers.Skip(1).Where(settler => settler.Job is Knight)];

    [TestMethod]
    [DataRow("guard-hut", 1)]
    [DataRow("watchtower", 2)]
    [DataRow("large-castle", 3)]
    public void RemovingAnOccupiedBuildingSendsEveryKnightHomeAndGivesItsNodesBack(string name, int knights)
    {
        var type = name switch
        {
            "guard-hut" => BuildingType.GuardHut,
            "watchtower" => BuildingType.Watchtower,
            _ => BuildingType.LargeCastle,
        };
        var game = ConstructionWorld.Create(handsOutGoods: true);
        var castleNodes = Owned(game);
        Assert.IsTrue(game.PlaceFinishedBuilding(type, HutX, HutY));
        Until(game, () => game.Buildings[1].Knights.Count == knights);
        ConstructionWorld.Run(game, 600);

        Remove(game);

        CollectionAssert.AreEquivalent(
            castleNodes.ToList(),
            Owned(game).ToList(),
            "the castle's nodes stay the player's, the building's go"
        );
        Assert.AreEqual(castleNodes.Count, game.OwnedNodes(0), "the count follows");
        Assert.IsFalse(game.Buildings[1].Occupied);
        ConstructionWorld.Run(game, 3000);
        Assert.AreEqual(3, Knights(game).Length);
        Assert.IsTrue(
            Knights(game).All(knight => knight.Activity is WaitsInCastle),
            string.Join(", ", Knights(game).Select(knight => knight.Activity.GetType().Name))
        );
    }

    [TestMethod]
    public void RemovingABuildingBeforeItsFirstKnightArrivesSendsTheKnightHomeAndLeavesTheTerritory()
    {
        var game = ConstructionWorld.Create(handsOutGoods: true);
        var castleNodes = Owned(game);
        Assert.IsTrue(game.PlaceFinishedBuilding(BuildingType.Watchtower, HutX, HutY));
        Until(game, () => game.Buildings[1].KnightsComing > 0, 200);
        Assert.IsFalse(game.Buildings[1].Occupied, "no knight has arrived");

        Remove(game);

        Assert.AreEqual(0, game.Buildings[1].KnightsComing);
        ConstructionWorld.Run(game, 3000);
        CollectionAssert.AreEquivalent(castleNodes.ToList(), Owned(game).ToList(), "no owner changed");
        Assert.IsTrue(Knights(game).All(knight => knight.Activity is WaitsInCastle));
    }

    // The nodes of the large castle's claim past the castle's own, where a flag, a road, and a building can stand once the knights are in.
    static (List<(int X, int Y)> Extra, Game Game) WorldWithLargeCastle()
    {
        var game = ConstructionWorld.Create(handsOutGoods: true);
        var castleNodes = Owned(game);
        Assert.IsTrue(game.PlaceFinishedBuilding(BuildingType.LargeCastle, HutX, HutY));
        Until(game, () => game.Buildings[1].Knights.Count == 3);
        ConstructionWorld.Run(game, 600);
        var extra = Owned(game)
            .Where(node => !castleNodes.Contains(node))
            .OrderBy(node => node.Y)
            .ThenBy(node => node.X);

        return ([.. extra], game);
    }

    static bool Flag(Game game, int x, int y)
    {
        ConstructionWorld.Do(game, CommandKind.PlaceFlag, x, y);

        return game.Map.At(x, y).FlagMark;
    }

    [TestMethod]
    public void AFlagARoadAndABuildingOnLostNodesAreTakenDownAndTheNodesThatAnotherClaimCoversStay()
    {
        var (extra, game) = WorldWithLargeCastle();
        var castleNodes = Owned(game).Where(node => !extra.Contains(node)).ToList();
        (int X, int Y)? start = null;
        var way = 0;
        foreach (var direction in new[] { 0, 1, 2 })
        {
            var (dx, dy) = Direction.Steps[direction];
            foreach (
                var node in extra.Where(node =>
                    extra.Contains((node.X + dx, node.Y + dy)) && extra.Contains((node.X + 2 * dx, node.Y + 2 * dy))
                )
            )
            {
                if (start is null && Flag(game, node.X, node.Y) && Flag(game, node.X + 2 * dx, node.Y + 2 * dy))
                {
                    ConstructionWorld.Do(game, CommandKind.BuildRoad, node.X, node.Y, [direction, direction]);
                    if (!game.Map.At(node.X + dx, node.Y + dy).Roads.IsEmpty)
                    {
                        (start, way) = (node, direction);
                    }
                }
            }
        }

        Assert.IsNotNull(
            start,
            $"a flag, a road, and a flag stand on the large castle's nodes ({extra.Count} extra, {extra.FirstOrDefault()})"
        );
        var (x, y) = start.Value;
        (int X, int Y)? site = null;
        foreach (var node in extra.Where(node => Math.Abs(node.Y - y) > 3 || Math.Abs(node.X - x) > 3))
        {
            if (Flag(game, node.X, node.Y) && TrySite(game, node.X - 1, node.Y - 1))
            {
                site = node;

                break;
            }
        }

        Assert.IsNotNull(site, "a building site stands on the large castle's nodes");

        Remove(game);

        var (stepX, stepY) = Direction.Steps[way];
        Assert.IsFalse(game.Map.At(x, y).FlagMark, "the first flag is taken down");
        Assert.IsFalse(game.Map.At(x + 2 * stepX, y + 2 * stepY).FlagMark, "the second flag is taken down");
        Assert.IsTrue(game.Map.At(x + stepX, y + stepY).Roads.IsEmpty, "the road is taken down");
        var (siteX, siteY) = site.Value;
        Assert.IsTrue(
            game.Buildings.Any(building =>
                building.IsDemolishing && building.X == siteX - 1 && building.Y == siteY - 1
            ),
            "the site is taken down"
        );
        Assert.IsFalse(game.Map.At(siteX, siteY).FlagMark, "the site's flag goes with it");
        Assert.IsTrue(extra.All(node => game.Map.At(node.X, node.Y).Owner.IsNobody), "the nodes are nobody's");
        CollectionAssert.AreEquivalent(castleNodes, Owned(game).ToList(), "the castle's nodes stay");
    }

    static bool TrySite(Game game, int x, int y)
    {
        var buildings = game.Buildings.Count(building => !building.IsFree);
        ConstructionWorld.Site(game, BuildingType.Woodcutter, x, y);

        return game.Buildings.Count(building => !building.IsFree) > buildings;
    }

    [TestMethod]
    public void NodesAnotherOccupiedBuildingStillClaimsStayThePlayersWhenABuildingGoesAndTheRestGo()
    {
        var both = ConstructionWorld.Create(handsOutGoods: true);
        Assert.IsTrue(both.PlaceFinishedBuilding(BuildingType.Watchtower, HutX, HutY));
        var second = new[] { (18, 3), (16, 2) }.First(spot =>
            both.PlaceFinishedBuilding(BuildingType.GuardHut, spot.Item1, spot.Item2)
        );
        Until(both, () => both.Buildings[1].Knights.Count == 2 && both.Buildings[2].Knights.Count == 1);
        ConstructionWorld.Run(both, 600);
        var alone = ConstructionWorld.Create(handsOutGoods: true);
        Assert.IsTrue(alone.PlaceFinishedBuilding(BuildingType.GuardHut, second.Item1, second.Item2));
        Until(alone, () => alone.Buildings[1].Knights.Count == 1);
        ConstructionWorld.Run(alone, 600);

        Remove(both);

        CollectionAssert.AreEquivalent(
            Owned(alone).ToList(),
            Owned(both).ToList(),
            "the castle's and the guard hut's nodes stay, the watchtower's alone go"
        );
    }

    [TestMethod]
    public void AfterTheShrinkAFlagARoadAndABuildingAreRefusedOnALostNode()
    {
        var (extra, game) = WorldWithLargeCastle();
        var reach = extra.First(node => node.Y == 6 && node.X > 18);
        var steps = Enumerable.Repeat(0, reach.X - 18).ToList();
        Assert.AreEqual(
            RoadStatus.Open,
            game.RoadPlanner.Check(18, 6, steps),
            "the road is still open while the large castle's nodes are the player's"
        );
        var spot = extra.Last(node => game.Map.At(node.X, node.Y).Object.Kind == MapObjectKind.None);

        Remove(game);

        Assert.AreEqual(
            RoadStatus.Refused,
            game.RoadPlanner.Check(18, 6, steps),
            "a road step on a lost node is refused"
        );
        Assert.IsFalse(Flag(game, spot.X, spot.Y), "a flag on a lost node is refused");
        Assert.IsFalse(TrySite(game, spot.X - 1, spot.Y - 1), "a building on a lost node is refused");
    }

    // A node with nothing standing on it or on any of the nodes round it: a settler's walk from there meets no obstacle.
    static bool Clear(Game game, (int X, int Y) node) =>
        Enumerable
            .Range(0, 6)
            .Select(direction => (node.X + Direction.Steps[direction].Dx, node.Y + Direction.Steps[direction].Dy))
            .Append(node)
            .All(near => game.Map.At(near.Item1, near.Item2) is { LakeMark: false, Object.Kind: MapObjectKind.None });

    [TestMethod]
    public void ASettlerOnALostNodeStillWalksHomeToTheCastle()
    {
        var (extra, game) = WorldWithLargeCastle();
        var node = extra.First(candidate => Clear(game, candidate));
        var woodcutter = ConstructionWorld.OfJob(game, new Woodcutter()).First();
        (woodcutter.X, woodcutter.Y) = node;
        woodcutter.Activity = new ClaimsHomeNode();

        Remove(game);
        ConstructionWorld.Run(game, 4000);

        Assert.IsInstanceOfType<WaitsInCastle>(
            woodcutter.Activity,
            $"from {node} at {woodcutter.X},{woodcutter.Y} in {woodcutter.Activity.GetType().Name}"
        );
    }

    // A watchtower at 14,8 on the flag 15,9 (a road of four steps from the castle's flag), and a guard hut at 14,14 on the flag 15,15, at the
    // end of a road of six steps south from 15,9, which the watchtower's claim lets the road reach (the castle's does not): the guard hut's
    // own claim then holds its node and its flag once the watchtower is gone. The geometry of guard-hut-chain in military-removals.txt.
    static Game WorldWithAGuardHutInAWatchtowersClaim()
    {
        var game = ConstructionWorld.Create(handsOutGoods: true);
        Assert.IsTrue(Flag(game, 15, 9));
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]);
        Assert.IsTrue(game.PlaceFinishedBuilding(BuildingType.Watchtower, 14, 8));
        Until(game, () => game.Buildings[1].Knights.Count == 2, 6000);
        ConstructionWorld.Run(game, 600);
        Assert.IsTrue(Flag(game, 15, 15), "the watchtower's claim reaches the guard hut's flag");
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 15, 9, [2, 2, 2, 2, 2, 2]);
        Assert.IsTrue(game.PlaceFinishedBuilding(BuildingType.GuardHut, 14, 14), "the guard hut has its site");
        Until(game, () => game.Buildings[2].Knights.Count == 1, 6000);
        ConstructionWorld.Run(game, 600);
        Assert.AreEqual(1, game.Buildings[2].Knights.Count, "the guard hut's knight is inside");

        return game;
    }

    [TestMethod]
    public void ABuildingWhoseOwnNodeAndFlagLoseTheirOwnerWhenItGoesIsTakenDownWithItsFlagAndSendsItsKnightHome()
    {
        var game = WorldWithAGuardHutInAWatchtowersClaim();
        var hut = (X: 14, Y: 14);
        var flag = (X: 15, Y: 15);
        var castleNodes = Owned(ConstructionWorld.Create(handsOutGoods: true));
        Remove(game, 14, 8);
        Assert.IsTrue(
            game.Map.At(hut.X, hut.Y).Owner == Owner.Player(0) && game.Map.At(flag.X, flag.Y).Owner == Owner.Player(0),
            "the guard hut's own claim keeps its node and its flag the player's once the watchtower is gone"
        );

        Remove(game, hut.X, hut.Y);

        Assert.IsTrue(game.Map.At(hut.X, hut.Y).Owner.IsNobody, "the hut's node loses its owner");
        Assert.IsTrue(game.Map.At(flag.X, flag.Y).Owner.IsNobody, "the hut's flag node loses its owner");
        Assert.IsFalse(game.Map.At(flag.X, flag.Y).FlagMark, "the flag is taken down with the nodes");
        Assert.IsTrue(game.Buildings[2].IsDemolishing);
        Assert.AreEqual(0, game.Buildings[2].Knights.Count);
        CollectionAssert.AreEquivalent(castleNodes.ToList(), Owned(game).ToList(), "only the castle's nodes stay");
        ConstructionWorld.Run(game, 4000);
        Assert.IsTrue(
            Knights(game).All(knight => knight.Activity is WaitsInCastle),
            string.Join(", ", Knights(game).Select(knight => knight.Activity.GetType().Name))
        );
        Assert.IsTrue(Gone(game, 2), "the burnt hut's slot is free");
    }

    [TestMethod]
    public void AGarrisonOfALayoutStaysInsideTheBuildingThatIsTakenDownAndTheBurnFreesItsSlotWithoutHarm()
    {
        var game = ConstructionWorld.Create(handsOutGoods: true);
        var castleNodes = Owned(game);
        Assert.IsTrue(game.PlaceFinishedBuilding(BuildingType.Watchtower, HutX, HutY));
        Assert.IsNull(game.StandKnightsInBuilding(HutX, HutY, [new Knight(0), new Knight(0)]));
        Assert.AreEqual(2, game.Buildings[1].Knights.Count, "the layout's knights stand inside");
        Assert.IsFalse(game.Buildings[1].WorkerInside, "a layout's garrison leaves no worker mark (status bit 6)");

        Remove(game);
        Until(game, () => Gone(game, 1));
        ConstructionWorld.Run(game, 3000);

        Assert.IsTrue(Gone(game, 1), "the burn frees the building's slot");
        CollectionAssert.AreEquivalent(castleNodes.ToList(), Owned(game).ToList(), "the territory goes");
        var knights = Knights(game).Where(knight => knight.Activity is not WaitsInCastle).ToArray();
        Assert.AreEqual(2, knights.Length);
        Assert.IsTrue(
            knights.All(knight => knight.Activity is KnightInside && (knight.X, knight.Y) == (HutX, HutY)),
            "the knights stay inside, on the node of the building that is gone: "
                + string.Join(", ", knights.Select(knight => knight.Activity.GetType().Name))
        );
    }
}
