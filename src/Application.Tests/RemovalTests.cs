using Microsoft.VisualStudio.TestTools.UnitTesting;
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
}
