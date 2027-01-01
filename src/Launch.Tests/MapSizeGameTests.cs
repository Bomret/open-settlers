using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// A seeded game on each of the eight map sizes (docs/rules/map-form.md, "Map sizes") under both content sets: a castle near the
// map's last row, a woodcutter's hut three steps from it, and the road between their flags. The hut stands with its worker inside
// only once a carrier has taken the castle's planks over that road and a builder has built with them. Each place is a castle site of
// the seed's map under both sets.
[TestClass]
public sealed class MapSizeGameTests
{
    const string SeedText = "1234567812345634";

    // The basic set needs up to 484 ticks and the install's rules up to 2649.
    const int Bound = 4000;

    [TestMethod]
    [DataRow(1, 31, 26, 0)]
    [DataRow(2, 53, 31, 2)]
    [DataRow(3, 63, 59, 0)]
    [DataRow(4, 124, 63, 2)]
    [DataRow(5, 118, 127, 0)]
    [DataRow(6, 246, 127, 0)]
    [DataRow(7, 247, 255, 0)]
    [DataRow(8, 500, 255, 0)]
    public void ACarrierSuppliesAHutOnEveryMapSizeOfTheBasicSet(int size, int x, int y, int direction)
    {
        BuildsAHut(new OpenSettlersRuleTables(PythonTool.InRepo("content", "basic")).Read(), size, x, y, direction);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    [DataRow(1, 31, 26, 0)]
    [DataRow(2, 53, 31, 2)]
    [DataRow(3, 63, 59, 0)]
    [DataRow(4, 124, 63, 2)]
    [DataRow(5, 118, 127, 0)]
    [DataRow(6, 246, 127, 0)]
    [DataRow(7, 247, 255, 0)]
    [DataRow(8, 500, 255, 0)]
    public void ACarrierSuppliesAHutOnEveryMapSizeOfTheInstall(int size, int x, int y, int direction)
    {
        BuildsAHut(TestProgram.Tables(), size, x, y, direction);
    }

    // The flag limit (docs/rules/item-tables.md, "The slot limits"): the slots around 255, the slots from 1024 on, which the phase 0 serves
    // after the slots from 0 on, and the table's last two slots.
    [TestMethod]
    [DataRow(255)]
    [DataRow(1030)]
    [DataRow(16388)]
    public void ACarrierSuppliesAHutWhoseFlagTakesALateSlot(int otherFlags)
    {
        BuildsAHut(
            new OpenSettlersRuleTables(PythonTool.InRepo("content", "basic")).Read(),
            1,
            31,
            26,
            0,
            otherFlags: otherFlags
        );
    }

    // Plays from the castle at x, y until the hut three steps from it in the direction stands with its woodcutter inside. The other flags
    // are in the flag table before the castle's, off the map, so the castle's flag and the hut's take the slots after them.
    internal static void BuildsAHut(RuleTables tables, int sizeValue, int x, int y, int direction, int otherFlags = 0)
    {
        Seed.TryParse(SeedText, out var seed, out var problem).Should().BeTrue(because: problem);
        MapGenerator
            .TryGenerate(tables, seed.ToMapSeed(), sizeValue, null, out var map, out problem)
            .Should()
            .BeTrue(because: problem);
        var game = GameFactory.Create(tables, map!, everyPassTurns: true, handsOutGoods: true);
        var (dx, dy) = Direction.Steps[direction];
        for (var other = 0; other < otherFlags; other++)
        {
            game.Flags.Add(map!.Size.Width + other, 0);
        }

        Do(CommandKind.PlaceCastle, x, y);
        Do(CommandKind.PlaceBuilding, x + 3 * dx, y + 3 * dy, building: BuildingType.Woodcutter);
        Do(CommandKind.BuildRoad, x + 1, y + 1, [direction, direction, direction]);
        game.Buildings.Should().HaveCount(2, because: "the castle and the hut's site stand");
        var hut = game.Buildings[1];
        while (game.TickCount < Bound && (hut.Constructing || !hut.WorkerInside))
        {
            game.Tick();
        }

        hut.Constructing.Should().BeFalse();
        hut.WorkerInside.Should().BeTrue();
        game.Settlers.Should().Contain(settler => settler.Job is Carrier);
        hut.Flag.Should().Be(otherFlags + 1, because: "the castle's flag and the hut's follow the other flags");

        void Do(int kind, int column, int row, int[]? directions = null, BuildingType? building = null)
        {
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = kind,
                    X = column & (map!.Size.Width - 1),
                    Y = row & (map.Size.Height - 1),
                    Directions = directions,
                    Building = building,
                }
            );
            game.Tick();
        }
    }
}
