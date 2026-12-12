using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The first-site bookkeeping of the emergency program (0x449a63, 0x462ad5, 0x442704) on the state of one player.
[TestClass]
public sealed class EmergencyStateTests
{
    [TestMethod]
    public void TheFirstWoodcutterSawmillAndStonecutterPlacedTakeTheirSlotsAndNoLaterOneDoes()
    {
        var state = new EmergencyState();
        state.Arm(7, 2);

        state.NotePlaced(BuildingType.Woodcutter, 3);
        state.NotePlaced(BuildingType.Woodcutter, 4);
        state.NotePlaced(BuildingType.Sawmill, 5);
        state.NotePlaced(BuildingType.Stonecutter, 6);
        state.NotePlaced(BuildingType.Farm, 7);

        (state.FirstWoodcutter, state.FirstSawmill, state.FirstStonecutter).Should().Be((3, 5, 6));
        state.IsFirst(4).Should().BeFalse();
        state.IsFirst(5).Should().BeTrue();
    }

    [TestMethod]
    public void AProgramThatIsOverNotesNoFirstSite()
    {
        var state = new EmergencyState();

        state.NotePlaced(BuildingType.Woodcutter, 3);

        state.FirstWoodcutter.Should().Be(0);
    }

    [TestMethod]
    public void ABuildingTakenDownIsForgottenAsAFirstSiteAndTheNextOfItsKindTakesTheSlot()
    {
        var state = new EmergencyState();
        state.Arm(7, 2);
        state.NotePlaced(BuildingType.Woodcutter, 3);

        state.Forget(3);
        state.NotePlaced(BuildingType.Woodcutter, 4);

        state.FirstWoodcutter.Should().Be(4);
    }

    static Game NewGame() => GameBench.Create(ConstructionTables.Tables(), GameBench.Flat());

    // 0x442704: the castle's command starts the program of its player with the 7 planks and 2 stones the placement takes off the start stock.
    [TestMethod]
    public void ThePlacementOfTheCastleStartsTheProgramWithTheGoodsItSetAside()
    {
        var game = NewGame();
        var state = game.Players.Emergency(0);
        state.Over.Should().BeTrue(because: "the program has not started before the castle");

        GameBench.Do(game, CommandKind.PlaceCastle, 15, 5);

        (state.Over, state.PlankShortage, state.Timer, state.OwedPlanks, state.OwedStones)
            .Should()
            .Be((false, false, 0, 7, 2));
    }

    // 0x42abed returns at once for a player whose byte 2 bit 6 is clear, and the verbs that run without the settler supply leave it clear:
    // a world that leaves its player out of the game still takes the player's castle command, and the placement starts no program.
    [TestMethod]
    public void ThePlacementOfTheCastleOfAPlayerOutOfTheGameStartsNoProgram()
    {
        var game = GameBench.Create(ConstructionTables.Tables(), GameBench.Flat(), setup: GameStart.Replay);

        GameBench.Do(game, CommandKind.PlaceCastle, 15, 5);

        game.Buildings.Count.Should().Be(1, because: "the player still gives commands");
        game.Players.Emergency(0).Over.Should().BeTrue();
    }

    [TestMethod]
    public void ThePlayerCheckLeavesAnArmedProgramOfAPlayerOutOfTheGameUntouched()
    {
        var players = new PlayerBlocks(new Dictionary<MilitarySetting, int>(), GameStart.Replay);
        var storages = new StorageTable(TestCatalog.Default);
        storages
            .Of(0)
            .Place(
                new Castle
                {
                    X = 3,
                    Y = 3,
                    Height = 1,
                },
                new Dictionary<Good, int>()
            );
        players.Emergency(0).Arm(7, 2);

        var buildings = new BuildingTable();
        new EmergencyCheck(players, storages, buildings).Run();

        players
            .Emergency(0)
            .PlankShortage.Should()
            .BeFalse(because: "the castle holds no plank and the check returns for the player");
    }

    // **Engine rule:** a castle command that names its own stock takes nothing off a start stock, so it sets nothing aside (the original always
    // places the castle from the start stock). docs/rules/emergency-program.md states it as the engine's.
    [TestMethod]
    public void ACastleCommandThatNamesItsStockSetsNothingAside()
    {
        var game = NewGame();
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 15,
                Y = 5,
                Stock = new Dictionary<Good, int> { [Good.Plank] = 4 },
            }
        );
        game.Tick();

        var state = game.Players.Emergency(0);
        (state.Over, state.OwedPlanks, state.OwedStones).Should().Be((false, 0, 0));
    }

    // 0x449a63 and 0x462ad5 through the game: the placement of a woodcutter's site after the castle notes its slot, and its take-down forgets it.
    [TestMethod]
    public void APlacedWoodcuttersSiteIsTheFirstWoodcutterUntilItIsTakenDown()
    {
        var game = NewGame();
        GameBench.Do(game, CommandKind.PlaceCastle, 15, 5);
        GameBench.Do(game, CommandKind.PlaceFlag, 18, 6);
        GameBench.Do(game, CommandKind.BuildRoad, 16, 6, [0, 0]);
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceBuilding,
                X = 17,
                Y = 5,
                Building = BuildingType.Woodcutter,
            }
        );
        game.Tick();

        game.Players.Emergency(0).FirstWoodcutter.Should().Be(1, because: "the castle holds slot 0, the site the next");

        GameBench.Do(game, CommandKind.RemoveBuilding, 17, 5);

        game.Players.Emergency(0).FirstWoodcutter.Should().Be(0);
    }
}
