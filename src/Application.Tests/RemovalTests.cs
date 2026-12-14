using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The class the original's check 0x44b6e6 gives a click of the remove tool (docs/rules/roads.md, Removal.ClickClass), which the
// removal's command query folds: the classes 0 and 1 both ask for no command, so the query alone does not tell a flag the click refuses
// from a node with nothing to remove. The bench's game on its flat map and the removal's made-up tables: the castle at 15,5 with its flag
// at 16,6, a flag at 20,6 that a road east from the castle's flag reaches, a flag at 17,9 with no road, and a woodcutter's hut at 13,8
// with its flag at 14,9. The emulator's classes of every node of the install's games are in the class of the same name in
// src/Adapters.Tests, through the command query.
[TestClass]
public sealed class RemovalTests
{
    [TestMethod]
    public void TheClickClassTellsAFlagTheClickRefusesFromANodeWithNothingToRemove()
    {
        var game = GameBench.Create(MadeProgram.RemovalTables(), GameBench.Flat());
        GameBench.Do(game, CommandKind.PlaceCastle, 15, 5);
        GameBench.Do(game, CommandKind.PlaceFlag, 20, 6);
        GameBench.Do(game, CommandKind.BuildRoad, 16, 6, [0, 0, 0, 0]);
        GameBench.Do(game, CommandKind.PlaceFlag, 17, 9);
        Huts.PlaceAndTick(game, 13, 8).Should().BeTrue(because: "the hut stands");
        game.Map.At(12, 4).Owner.Should().Be(Owner.Player(0), because: "the empty node is the player's");

        game.Removal.ClickClass(12, 4).Should().Be(0, because: "a node of the player's that holds nothing");
        game.Removal.ClickClass(16, 6).Should().Be(1, because: "the castle's flag, with the castle at its north-west");
        game.Removal.ClickClass(20, 6).Should().Be(1, because: "a flag with one road");
        game.Removal.ClickClass(17, 9).Should().Be(2, because: "a flag with no road");
        game.Removal.ClickClass(13, 8).Should().Be(3, because: "a hut");
        game.Removal.ClickClass(18, 6).Should().Be(4, because: "a node of the road");
    }

    [TestMethod]
    public void TakingABuildingDownClearsAtWorkSecondOfPairAndTheMinerFlag()
    {
        var game = GameBench.Create(
            ConstructionTables.Tables(largeBuildingClass: 4),
            GameBench.Flat(),
            setup: Setups.WithSecondParty()
        );
        GameBench.Apply(game, CommandKind.PlaceCastle, 18, 20).Should().BeTrue();
        game.PlaceFinishedBuilding(BuildingType.GuardHut, 4, 4, player: 1).Should().BeTrue();
        var hut = game.Buildings.Last();
        hut.AtWork = true;
        hut.SecondOfPair = true;
        hut.MinerOut = true;

        game.Removal.TakeDownLostNode(4, 4);

        (hut.AtWork || hut.SecondOfPair || hut.MinerOut).Should().BeFalse();
    }

    // A second party has no castle, so no storage: the walk home of its knights finds no storage flag (WalkHomeBehavior.StorageFlag is -1)
    // and they keep searching. A second party has no click of the remove tool (no castle), so its building falls with its land
    // (Removal.TakeDownLostNode). What the original's search at 0x45d09b does for a player with no storage is not recovered, so this is a
    // stand-in (docs/rules/settlers.md, "Walking home"). The game keeps running and the knights enter no castle. No road joins them to
    // player 0's castle here, so that no fallback to it is pinned by WalkHomeBehaviorTests, not by this test.
    [TestMethod]
    public void ASecondPartysKnightsSentHomeEnterNoCastleAndTheGameKeepsRunning()
    {
        var game = GameBench.Create(
            ConstructionTables.Tables(largeBuildingClass: 4),
            GameBench.Flat(),
            setup: Setups.WithSecondParty()
        );
        GameBench.Apply(game, CommandKind.PlaceCastle, 18, 20).Should().BeTrue();
        game.PlaceFinishedBuilding(BuildingType.GuardHut, 4, 4, player: 1).Should().BeTrue();
        game.StandKnightsInBuilding(4, 4, [new Knight(0), new Knight(0)]).Should().BeNull();
        var hut = game.Buildings.Last();
        // The knights a setup stands in a building leave its worker flag as it was; a knight that walks in sets it.
        hut.WorkerInside = true;
        var knights = hut.Knights.ToArray();
        var waiting = game.Settlers.Count(settler => settler.Activity is WaitsInCastle);
        game.Removal.TakeDownLostNode(4, 4);
        hut.IsDemolishing.Should().BeTrue(because: "the hut fell with its land");
        var tick = game.TickCount;

        for (var pass = 0; pass < 3000; pass++)
        {
            game.Tick();
        }

        game.TickCount.Should().Be(tick + 3000);
        knights
            .Should()
            .AllSatisfy(slot =>
                game.Settlers[slot]
                    .Activity.Should()
                    .NotBeOfType<KnightInside>(because: "the knights left the building")
            );
        game.Settlers.Count(settler => settler.Activity is WaitsInCastle)
            .Should()
            .Be(waiting, because: "no knight of player 1 enters player 0's castle");
        knights
            .Should()
            .AllSatisfy(slot =>
                game.History.EventsOf(game.History.SettlerId(slot))
                    .Should()
                    .NotContain(e => e.Type == EventType.EnteredStorage)
            );
    }

    // A second party's building listed before the castle takes flag slot 0, so the flag in slot 0 is not the castle's. A walk to a storage
    // (ToStorage) names no flag, and taking down the flag in slot 0 leaves a settler walking home alone.
    [TestMethod]
    public void TakingDownTheFlagInSlotZeroThatIsNotTheCastlesLeavesASettlerWalkingHomeAlone()
    {
        var game = GameBench.Create(
            MadeProgram.MadeTables(buildingClass: 4),
            GameBench.Flat(),
            setup: Setups.WithSecondParty()
        );
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, 4, 4, player: 1).Should().BeTrue();
        GameBench.Apply(game, CommandKind.PlaceCastle, 18, 20).Should().BeTrue();
        GameBench.Apply(game, CommandKind.PlaceFlag, 16, 20).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, 19, 21, [3, 4, 3]).Should().BeTrue();
        Huts.PlaceAndTick(game, 15, 19).Should().BeTrue();
        var hut = game.Buildings.Last();
        for (var pass = 0; pass < 4000 && !hut.WorkerInside; pass++)
        {
            game.Tick();
        }

        hut.WorkerInside.Should().BeTrue(because: "the worker walked out to the hut");
        var worker = hut.Worker;
        game.Flags[0].Player.Should().Be(1, because: "the second party's flag is in slot 0");
        game.Removal.RemoveBuildingAt(15, 19).Should().BeTrue();
        for (var pass = 0; pass < 4000 && game.Settlers[worker].Activity is not Walks { Errand: ToStorage }; pass++)
        {
            game.Tick();
        }

        game.Settlers[worker].Activity.Should().BeOfType<Walks>(because: "the worker walks home");

        game.Removal.TakeFlagDown(game.Map.Index(game.Flags[0].X, game.Flags[0].Y));

        game.Settlers[worker].Activity.Should().BeOfType<Walks>().Which.Errand.Should().BeOfType<ToStorage>();
        game.History.EventsOf(game.History.SettlerId(worker))
            .Should()
            .NotContain(e => e.Type == EventType.TookFlagDown);
    }
}
