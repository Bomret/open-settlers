using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The game's setup (0x42055e): the players in the game and the second party, which is not in the game and which the setup marks and no
// runtime state does. The map is flat grass with player 0's castle at 10,10; a guard hut of the second party stands at 24,12
// (the mission start, 0x41eeeb).
[TestClass]
public sealed class GameStartTests
{
    const string Hut = """{"type": "guard-hut", "x": 24, "y": 12, "player": 1}""";

    static Layout LayoutOf(string buildings) =>
        Layout
            .Read(
                LayoutText.Text(extra: "\n\"castle\": {\"x\": 10, \"y\": 10}, \"buildings\": [" + buildings + "]"),
                "t"
            )
            .Layout!;

    static Game GameOf(Layout layout, GameStart? setup) =>
        GameFactory.Create(MadeProgram.MadeTables(buildingClass: 4), layout.BuildMap(), setup: setup);

    [TestMethod]
    public void ALayoutWithBuildingsOfPlayer1AndNoCastleOfItNamesASecondParty()
    {
        var setup = LayoutOf(Hut).Setup;

        setup.Players.Select(entry => (entry.Player, entry.SecondParty)).Should().Equal((0, false), (1, true));
    }

    [TestMethod]
    public void ALayoutWithBuildingsOfPlayer0AloneNamesPlayer0AsTheOnlyPlayer()
    {
        var setup = LayoutOf("""{"type": "woodcutter", "x": 13, "y": 10}""").Setup;

        setup.Players.Select(entry => (entry.Player, entry.SecondParty)).Should().Equal((0, false));
    }

    [TestMethod]
    public void ASecondPartyBuildingFillsWithKnightsAtTheStartAndGetsNoMoreLater()
    {
        var layout = LayoutOf(Hut);
        var game = GameOf(layout, layout.Setup);
        layout.Apply(game).Should().BeNull();
        var hut = game.Buildings.Single(b => b.Player == 1);
        var knights = hut.Knights.Count;

        for (var tick = 0; tick < 400; tick++)
        {
            game.Tick();
        }

        knights.Should().BeGreaterThan(0);
        hut.Knights.Count.Should().Be(knights);
        game.Players.IsSecondParty(1).Should().BeTrue();
        game.Players.HasCastle(1).Should().BeFalse();
    }

    [TestMethod]
    public void AKnightOfAnotherPlayerWaitingInTheCastleIsNeitherTakenNorCounted()
    {
        var layout = LayoutOf(Hut);
        var game = GameOf(layout, layout.Setup);
        layout.Apply(game).Should().BeNull();
        game.PlaceFinishedBuilding(BuildingType.GuardHut, 14, 10).Should().BeTrue();
        // The game hands out its settler table as a list: the test puts the other player's knight into the table itself.
        var foreign = ((SettlerTable)game.Settlers).Add(new Settler(new Knight(3), 1, 10, 10, 0, new WaitsInCastle()));

        var problem = game.StandKnightsInBuilding(14, 10, [new Knight(3)]);

        problem.Should().EndWith("are more than the 0 that the castle holds");
        game.Settlers[foreign].Activity.Should().BeOfType<WaitsInCastle>();
    }

    [TestMethod]
    public void ASecondPartysBuildingEntryIsRefusedInAGameWhoseSetupNamesNoSecondParty()
    {
        var layout = LayoutOf(Hut);
        var game = GameOf(layout, null);

        layout.Apply(game).Should().Contain("no second party");
    }

    [TestMethod]
    public void AFinishedBuildingOfAPlayerNotInTheGameIsRefused()
    {
        var game = GameOf(LayoutOf(Hut), null);

        game.PlaceFinishedBuilding(BuildingType.GuardHut, 24, 12, player: 1).Should().BeFalse();
    }

    [TestMethod]
    public void Player0sStorageHoldsItsCastleOnceItIsPlacedAndTheSecondPartysHoldsNone()
    {
        var layout = LayoutOf(Hut);
        var game = GameOf(layout, layout.Setup);
        game.Players.HasCastle(0).Should().BeFalse();

        layout.Apply(game).Should().BeNull();

        game.Players.HasCastle(0).Should().BeTrue();
        game.Players.HasCastle(1).Should().BeFalse();
    }

    [TestMethod]
    public void ASecondPartyAcceptsNoCommandOfAnyKind()
    {
        var layout = LayoutOf(Hut);
        var game = GameOf(layout, layout.Setup);
        layout.Apply(game).Should().BeNull();
        var revision = game.Revision;

        foreach (var kind in CommandKind.All)
        {
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 1,
                    Kind = kind,
                    X = 24,
                    Y = 12,
                }
            );
            game.ApplyCommands();
        }

        game.Revision.Should().Be(revision);
    }

    [TestMethod]
    public void TheDigestOfAGameWithASecondPartyLeavesOutItsSettings()
    {
        var layout = LayoutOf(Hut);
        var game = GameOf(layout, layout.Setup);
        layout.Apply(game).Should().BeNull();
        var digest = new GameDigest().Of(game);

        game.SettingsOf(1).TrySet(DistributionSetting.ConstructionPlanks, 1).Should().BeTrue();

        new GameDigest().Of(game).Should().Be(digest);
    }

    [TestMethod]
    public void APlayerNotInTheGameAcceptsNoCommand()
    {
        var layout = LayoutOf(Hut);
        var game = GameOf(layout, layout.Setup);
        layout.Apply(game).Should().BeNull();
        var revision = game.Revision;

        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 2,
                Kind = CommandKind.PlaceFlag,
                X = 16,
                Y = 10,
            }
        );
        game.ApplyCommands();

        game.Revision.Should().Be(revision);
    }
}
