using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Buildings;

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
        game.PlaceFinishedBuilding(type, HutX, HutY).Should().BeTrue(because: "the building stands");
        Until(game, () => game.Buildings[1].Knights.Count == knights);
        ConstructionWorld.Run(game, 600);
        game.Buildings[1].Knights.Count.Should().Be(knights, because: "the knights are inside");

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
        game.PlaceFinishedBuilding(type, HutX, HutY).Should().BeTrue();
        Until(game, () => game.Buildings[1].Knights.Count == knights);
        ConstructionWorld.Run(game, 600);

        Remove(game);

        Owned(game)
            .ToList()
            .Should()
            .BeEquivalentTo(castleNodes.ToList(), because: "the castle's nodes stay the player's, the building's go");
        game.OwnedNodes(0).Should().Be(castleNodes.Count, because: "the count follows");
        game.Buildings[1].Occupied.Should().BeFalse();
        ConstructionWorld.Run(game, 3000);
        Knights(game).Length.Should().Be(3);
        Knights(game)
            .All(knight => knight.Activity is WaitsInCastle)
            .Should()
            .BeTrue(because: string.Join(", ", Knights(game).Select(knight => knight.Activity.GetType().Name)));
    }

    [TestMethod]
    public void RemovingABuildingBeforeItsFirstKnightArrivesSendsTheKnightHomeAndLeavesTheTerritory()
    {
        var game = ConstructionWorld.Create(handsOutGoods: true);
        var castleNodes = Owned(game);
        game.PlaceFinishedBuilding(BuildingType.Watchtower, HutX, HutY).Should().BeTrue();
        Until(game, () => game.Buildings[1].KnightsComing > 0, 200);
        game.Buildings[1].Occupied.Should().BeFalse(because: "no knight has arrived");

        Remove(game);

        game.Buildings[1].KnightsComing.Should().Be(0);
        ConstructionWorld.Run(game, 3000);
        Owned(game).ToList().Should().BeEquivalentTo(castleNodes.ToList(), because: "no owner changed");
        Knights(game).All(knight => knight.Activity is WaitsInCastle).Should().BeTrue();
    }

    // The nodes of the large castle's claim past the castle's own, where a flag, a road, and a building can stand once the knights are in.
    // The other flags are in the flag table after the world's own, off the map, so every flag placed later takes a slot after them.
    static (List<(int X, int Y)> Extra, Game Game) WorldWithLargeCastle(int otherFlags = 0)
    {
        var game = ConstructionWorld.Create(handsOutGoods: true);
        for (var other = 0; other < otherFlags; other++)
        {
            game.Flags.Add(game.Map.Size.Width + other, 0);
        }

        var castleNodes = Owned(game);
        game.PlaceFinishedBuilding(BuildingType.LargeCastle, HutX, HutY).Should().BeTrue();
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
    [DataRow(0)]
    [DataRow(1100)]
    public void AFlagARoadAndABuildingOnLostNodesAreTakenDownAndTheNodesThatAnotherClaimCoversStay(int otherFlags)
    {
        var (extra, game) = WorldWithLargeCastle(otherFlags);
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

        start
            .Should()
            .NotBeNull(
                because: $"a flag, a road, and a flag stand on the large castle's nodes ({extra.Count} extra, {extra.FirstOrDefault()})"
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

        site.Should().NotBeNull(because: "a building site stands on the large castle's nodes");

        Remove(game);

        var (stepX, stepY) = Direction.Steps[way];
        game.Map.At(x, y).FlagMark.Should().BeFalse(because: "the first flag is taken down");
        game.Map.At(x + 2 * stepX, y + 2 * stepY).FlagMark.Should().BeFalse(because: "the second flag is taken down");
        game.Map.At(x + stepX, y + stepY).Roads.IsEmpty.Should().BeTrue(because: "the road is taken down");
        var (siteX, siteY) = site.Value;
        game.Buildings.Any(building => building.IsDemolishing && building.X == siteX - 1 && building.Y == siteY - 1)
            .Should()
            .BeTrue(because: "the site is taken down");
        game.Map.At(siteX, siteY).FlagMark.Should().BeFalse(because: "the site's flag goes with it");
        extra
            .All(node => game.Map.At(node.X, node.Y).Owner.IsNobody)
            .Should()
            .BeTrue(because: "the nodes are nobody's");
        Owned(game).ToList().Should().BeEquivalentTo(castleNodes, because: "the castle's nodes stay");
    }

    // A road of one step has no node between its flags, so the take-down of the nodes around a lost flag can leave it (docs/rules/removal.md, "The
    // take-down of a lost node"): the flag goes with one such road, with two, which it joins, and with three.
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void AFlagOnALostNodeGoesWithItsRoadsOfOneStep(int roads)
    {
        var game = WorldWithALargeCastleSouthOfTheCastle();
        (int X, int Y) lost = (14, 14);
        // The far flags in the order in which the build-site evaluator takes a flag beside the others.
        (int X, int Y, int Direction)[] far = [(15, 14, 0), (14, 15, 2), (15, 15, 1)];
        Flag(game, lost.X, lost.Y).Should().BeTrue();
        foreach (var (x, y, direction) in far.Take(roads))
        {
            Flag(game, x, y).Should().BeTrue(because: "a flag stands next to another");
            ConstructionWorld.Do(game, CommandKind.BuildRoad, lost.X, lost.Y, [direction]);
        }

        var others = game.Network.Roads.Count - roads;
        game.Network.Roads.Count(road => road.Directions.Count == 1).Should().Be(roads);

        Remove(game, 14, 8);

        game.Network.Roads.Count.Should().Be(others, because: "no road of the flag is left");
        foreach (var (x, y) in far.Take(roads).Select(each => (each.X, each.Y)).Append(lost))
        {
            game.Map.At(x, y).FlagMark.Should().BeFalse();
            game.Map.At(x, y).Roads.IsEmpty.Should().BeTrue();
        }
    }

    // 15,13 is the castle's and stays. With a second road there both go (Road_TakeDown, 0x462e1d); with no other road the one road goes with
    // the lost flag at 15,14. The engine takes each road out of the kept flag's item too ("In the engine" of removal.md).
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFlagThatStaysLosesItsRoadOfOneStepToALostFlagAndTheGoodThatWaitsForIt(bool secondRoad)
    {
        var game = WorldWithALargeCastleSouthOfTheCastle();
        Flag(game, 15, 13).Should().BeTrue();
        Flag(game, 15, 14).Should().BeTrue(because: "a flag stands next to another");
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 15, 13, [2]);
        if (secondRoad)
        {
            Flag(game, 15, 11).Should().BeTrue();
            ConstructionWorld.Do(game, CommandKind.BuildRoad, 15, 13, [5, 5]);
        }

        var kept = game.Map.At(15, 13).LinkedSlot;
        game.LayGood(kept, 0, Good.Log, destination: game.Map.At(15, 14).LinkedSlot, way: 2);

        Remove(game, 14, 8);

        game.Map.At(15, 13).FlagMark.Should().BeTrue(because: "the node is the castle's");
        game.Map.At(15, 13).Roads.IsEmpty.Should().BeTrue();
        game.Flags[kept].Places[0].Way.Should().BeNull(because: "the log waits for no road that is gone");
        ConstructionWorld.Run(game, 600);
        game.Network.Roads.Should().NotContain(road => road.FromSlot == kept || road.ToSlot == kept);
    }

    // A large castle in place of the guard hut at 14,8 of the emulated games in one-step-roads.txt, whose claim the made-up tables give a smaller radius:
    // its claim alone holds the nodes from 14,14 on south.
    static Game WorldWithALargeCastleSouthOfTheCastle()
    {
        var game = ConstructionWorld.Create(handsOutGoods: true);
        Flag(game, 15, 9).Should().BeTrue();
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]);
        game.PlaceFinishedBuilding(BuildingType.LargeCastle, 14, 8).Should().BeTrue();
        Until(game, () => game.Buildings[1].Knights.Count == 3, 6000);
        ConstructionWorld.Run(game, 600);

        return game;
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
        both.PlaceFinishedBuilding(BuildingType.Watchtower, HutX, HutY).Should().BeTrue();
        var second = new[] { (18, 3), (16, 2) }.First(spot =>
            both.PlaceFinishedBuilding(BuildingType.GuardHut, spot.Item1, spot.Item2)
        );
        Until(both, () => both.Buildings[1].Knights.Count == 2 && both.Buildings[2].Knights.Count == 1);
        ConstructionWorld.Run(both, 600);
        var alone = ConstructionWorld.Create(handsOutGoods: true);
        alone.PlaceFinishedBuilding(BuildingType.GuardHut, second.Item1, second.Item2).Should().BeTrue();
        Until(alone, () => alone.Buildings[1].Knights.Count == 1);
        ConstructionWorld.Run(alone, 600);

        Remove(both);

        Owned(both)
            .ToList()
            .Should()
            .BeEquivalentTo(
                Owned(alone).ToList(),
                because: "the castle's and the guard hut's nodes stay, the watchtower's alone go"
            );
    }

    [TestMethod]
    public void AfterTheShrinkAFlagARoadAndABuildingAreRefusedOnALostNode()
    {
        var (extra, game) = WorldWithLargeCastle();
        var reach = extra.First(node => node.Y == 6 && node.X > 18);
        var steps = Enumerable.Repeat(0, reach.X - 18).ToList();
        game.RoadPlanner.Check(18, 6, steps)
            .Should()
            .Be(RoadStatus.Open, because: "the road is still open while the large castle's nodes are the player's");
        var spot = extra.Last(node => game.Map.At(node.X, node.Y).Object.Kind == MapObjectKind.None);

        Remove(game);

        game.RoadPlanner.Check(18, 6, steps)
            .Should()
            .Be(RoadStatus.Refused, because: "a road step on a lost node is refused");
        Flag(game, spot.X, spot.Y).Should().BeFalse(because: "a flag on a lost node is refused");
        TrySite(game, spot.X - 1, spot.Y - 1).Should().BeFalse(because: "a building on a lost node is refused");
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

        woodcutter
            .Activity.Should()
            .BeAssignableTo<WaitsInCastle>(
                because: $"from {node} at {woodcutter.X},{woodcutter.Y} in {woodcutter.Activity.GetType().Name}"
            );
    }

    // A watchtower at 14,8 on the flag 15,9 (a road of four steps from the castle's flag), and a guard hut at 14,14 on the flag 15,15, at the
    // end of a road of six steps south from 15,9, which the watchtower's claim lets the road reach (the castle's does not): the guard hut's
    // own claim then holds its node and its flag once the watchtower is gone. The geometry of guard-hut-chain in military-removals.txt.
    static Game WorldWithAGuardHutInAWatchtowersClaim()
    {
        var game = ConstructionWorld.Create(handsOutGoods: true);
        Flag(game, 15, 9).Should().BeTrue();
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]);
        game.PlaceFinishedBuilding(BuildingType.Watchtower, 14, 8).Should().BeTrue();
        Until(game, () => game.Buildings[1].Knights.Count == 2, 6000);
        ConstructionWorld.Run(game, 600);
        Flag(game, 15, 15).Should().BeTrue(because: "the watchtower's claim reaches the guard hut's flag");
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 15, 9, [2, 2, 2, 2, 2, 2]);
        game.PlaceFinishedBuilding(BuildingType.GuardHut, 14, 14)
            .Should()
            .BeTrue(because: "the guard hut has its site");
        Until(game, () => game.Buildings[2].Knights.Count == 1, 6000);
        ConstructionWorld.Run(game, 600);
        game.Buildings[2].Knights.Count.Should().Be(1, because: "the guard hut's knight is inside");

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
        (game.Map.At(hut.X, hut.Y).Owner == Owner.Player(0) && game.Map.At(flag.X, flag.Y).Owner == Owner.Player(0))
            .Should()
            .BeTrue(
                because: "the guard hut's own claim keeps its node and its flag the player's once the watchtower is gone"
            );

        Remove(game, hut.X, hut.Y);

        game.Map.At(hut.X, hut.Y).Owner.IsNobody.Should().BeTrue(because: "the hut's node loses its owner");
        game.Map.At(flag.X, flag.Y).Owner.IsNobody.Should().BeTrue(because: "the hut's flag node loses its owner");
        game.Map.At(flag.X, flag.Y).FlagMark.Should().BeFalse(because: "the flag is taken down with the nodes");
        game.Buildings[2].IsDemolishing.Should().BeTrue();
        game.Buildings[2].Knights.Count.Should().Be(0);
        Owned(game).ToList().Should().BeEquivalentTo(castleNodes.ToList(), because: "only the castle's nodes stay");
        ConstructionWorld.Run(game, 4000);
        Knights(game)
            .All(knight => knight.Activity is WaitsInCastle)
            .Should()
            .BeTrue(because: string.Join(", ", Knights(game).Select(knight => knight.Activity.GetType().Name)));
        Gone(game, 2).Should().BeTrue(because: "the burnt hut's slot is free");
    }

    [TestMethod]
    public void AGarrisonOfALayoutStaysInsideTheBuildingThatIsTakenDownAndTheBurnFreesItsSlotWithoutHarm()
    {
        var game = ConstructionWorld.Create(handsOutGoods: true);
        var castleNodes = Owned(game);
        game.PlaceFinishedBuilding(BuildingType.Watchtower, HutX, HutY).Should().BeTrue();
        game.StandKnightsInBuilding(HutX, HutY, [new Knight(0), new Knight(0)]).Should().BeNull();
        game.Buildings[1].Knights.Count.Should().Be(2, because: "the layout's knights stand inside");
        game.Buildings[1]
            .WorkerInside.Should()
            .BeFalse(because: "a layout's garrison leaves no worker mark (status bit 6)");

        Remove(game);
        Until(game, () => Gone(game, 1));
        ConstructionWorld.Run(game, 3000);

        Gone(game, 1).Should().BeTrue(because: "the burn frees the building's slot");
        Owned(game).ToList().Should().BeEquivalentTo(castleNodes.ToList(), because: "the territory goes");
        var knights = Knights(game).Where(knight => knight.Activity is not WaitsInCastle).ToArray();
        knights.Length.Should().Be(2);
        knights
            .All(knight => knight.Activity is KnightInside && (knight.X, knight.Y) == (HutX, HutY))
            .Should()
            .BeTrue(
                because: "the knights stay inside, on the node of the building that is gone: "
                    + string.Join(", ", knights.Select(knight => knight.Activity.GetType().Name))
            );
    }
}
