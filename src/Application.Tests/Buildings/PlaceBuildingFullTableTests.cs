using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;

namespace OpenSettlers.Tests.Buildings;

// A building's placement on a full flag table (docs/rules/flags.md, "The limit"): it needs a slot only where its flag does not stand yet.
[TestClass]
public sealed class PlaceBuildingFullTableTests
{
    // A castle at 15,5 and a flag at 19,9, and every other slot of the flag table taken by a flag off the map.
    static Game WithFullTable()
    {
        var game = GameBench.Create(ConstructionTables.Tables(), GameBench.Flat());
        GameBench.Apply(game, CommandKind.PlaceCastle, 15, 5).Should().BeTrue();
        GameBench.Apply(game, CommandKind.PlaceFlag, 19, 9).Should().BeTrue();
        while (!game.Flags.IsFull)
        {
            game.Flags.Add(game.Map.Size.Width + game.Flags.Count, 0);
        }

        return game;
    }

    static void PlaceHut(Game game, int x, int y)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceBuilding,
                X = x,
                Y = y,
                Building = BuildingType.Woodcutter,
            }
        );
        game.ApplyCommands();
    }

    [TestMethod]
    public void ABuildingThatNeedsANewFlagIsRefusedAndStandsOnceAFlagIsGone()
    {
        var game = WithFullTable();
        var before = game.State();

        PlaceHut(game, 15, 8);

        GameStates.Difference(before, game.State()).Should().BeNull(because: "the refused building changes no state");

        game.Flags.Free(7);
        PlaceHut(game, 15, 8);

        game.Buildings[1].Flag.Should().Be(7, because: "the building's flag takes the free slot");
    }

    [TestMethod]
    public void ABuildingAtAStandingFlagIsPlaced()
    {
        var game = WithFullTable();

        PlaceHut(game, 18, 8);

        game.Buildings[1]
            .Flag.Should()
            .Be(game.Flags.SlotAt(19, 9), because: "the building takes the flag that stands");
    }
}
