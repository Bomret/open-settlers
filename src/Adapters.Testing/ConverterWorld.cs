using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Adapters.Testing;

/// <summary>
/// A finished converter of a set's own on made-up tables (no install), in the world of <see cref="SawmillWorld"/>: the converter
/// (<see cref="ConverterTables.Played"/>, whose recipe takes a log and makes a stone) at 14,8 with its flag at 15,9 (slot 4), which a road
/// joins to the castle's flag at 16,6 (slot 0), and the flags 18,6 (slot 1), 19,4, and 17,3 with their roads. The castle holds no converter
/// worker: a jobless settler takes up the job. The game leaves out the miller's rules module, which the entry's name would call.
/// </summary>
public static class ConverterWorld
{
    /// <summary>The column of the converter.</summary>
    public const int ConverterX = SawmillWorld.SawmillX;

    /// <summary>The row of the converter.</summary>
    public const int ConverterY = SawmillWorld.SawmillY;

    /// <summary>The slot of the castle's flag.</summary>
    public const int CastleFlag = SawmillWorld.CastleFlag;

    /// <summary>The slot of the converter's flag.</summary>
    public const int ConverterFlag = SawmillWorld.SawmillFlag;

    /// <summary>The game with the converter standing and its flag joined to the castle's by a road.</summary>
    public static (Game Game, Building Converter) World(RuleTables? tables = null)
    {
        var game = ConstructionWorld.Create(tables ?? ConverterTables.Tables(), withoutModulesOf: [typeof(Miller)]);
        ConstructionWorld.Do(game, CommandKind.PlaceFlag, 15, 9);
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]);
        Huts.PlaceAndTick(game, ConverterX, ConverterY, ConverterTables.Played)
            .Should()
            .BeTrue(because: "the converter stands");
        var converter = game.Buildings.Single(building => building.Type == ConverterTables.Played);
        converter.Flag.Should().Be(ConverterFlag, because: "the converter's flag is the flag at 15,9");

        return (game, converter);
    }

    /// <summary>Runs until the converter worker waits inside, with the flag asking for the input.</summary>
    public static Settler WorkerInside(Game game)
    {
        ConstructionWorld.Run(game, 1500);

        return ConstructionWorld.OfJob(game, new ConverterWorker()).Single();
    }
}
