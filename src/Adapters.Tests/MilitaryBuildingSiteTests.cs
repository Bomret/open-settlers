using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The three military building types placed through the one placement every type takes (docs/rules/military-buildings.md), on made-up
// tables: the guard hut is small, the watchtower and the large castle are large, each with needs of its own. The values the original
// holds are read from the install in ProgramTablesTests. The map of the seed 1234,5678,9ABC has its castle at 15,5.
[TestClass]
public sealed class MilitaryBuildingSiteTests
{
    static readonly (BuildingType Type, int Planks, int Stones, bool Large)[] Military =
    [
        (BuildingType.GuardHut, 1, 1, false),
        (BuildingType.Watchtower, 2, 3, true),
        (BuildingType.LargeCastle, 5, 4, true),
    ];

    static RuleTables Made()
    {
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[1] = 3;
        // The classes of the building objects as the program's table holds them: the hut 4, the large hut 5, and the first castle's 6.
        classes[2] = 4;
        classes[3] = 5;
        classes[4] = 6;
        var sizes = new byte[TestCatalog.BuildingSlots];
        var needs = new byte[2 * TestCatalog.BuildingSlots];
        foreach (var (type, planks, stones, large) in Military)
        {
            var code = TestCatalog.CodeOf(type);
            sizes[code] = (byte)(large ? 2 : 1);
            needs[2 * code] = (byte)planks;
            needs[2 * code + 1] = (byte)stones;
        }

        return new RuleTables(
            classes,
            MadeProgram.MadeStartStock(),
            jobData: MadeProgram.MadeJobData(),
            catalog: TestCatalog.StandIn(
                TestCatalog.Buildings(sizes: sizes, needs: needs, workers: MadeProgram.MadeWorkers())
            )
        );
    }

    static Game World()
    {
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x9ABC,
            },
            MapSize.Offered[0]
        );
        var game = GameFactory.Create(Made(), map);
        Apply(game, CommandKind.PlaceCastle, 15, 5);

        return game;
    }

    static bool Apply(Game game, int kind, int x, int y, BuildingType? type = null)
    {
        var revision = game.Revision;
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = kind,
                X = x,
                Y = y,
                Building = type,
            }
        );
        game.Tick();

        return game.Revision != revision;
    }

    // The first free node of the castle's land that the evaluator gives the site value and the node state 7.
    static (int X, int Y) Find(Game game, SiteClass site)
    {
        for (var y = 0; y < game.Map.Size.Height - 1; y++)
        {
            for (var x = 0; x < game.Map.Size.Width - 1; x++)
            {
                var result = BuildSite.Evaluate(game.Tables, game.Map, x, y, 0, hasCastle: true);
                if (result.Node == NodeStanding.Free && result.Site == site)
                {
                    return (x, y);
                }
            }
        }

        throw new AssertFailedException($"the map holds no free node of the site {site}");
    }

    [TestMethod]
    public void EachMilitaryTypeIsOfferedByTheOnePlacementList()
    {
        foreach (var (type, _, _, _) in Military)
        {
            BuildingPlacement.Types.ToList().Should().Contain(type);
        }
    }

    [TestMethod]
    public void EachMilitaryTypeIsPlacedAsASiteOfItsSizeAndNeeds()
    {
        foreach (var (type, planks, stones, large) in Military)
        {
            var game = World();
            var (x, y) = Find(game, SiteClass.Large);

            Apply(game, CommandKind.PlaceBuilding, x, y, type).Should().BeTrue(because: type.Name);

            var placed = game.Buildings[1];
            placed.Type.Should().Be(type);
            placed.Constructing.Should().BeTrue(because: type.Name);
            (placed.Site?.Planks).Should().Be(planks, because: type.Name);
            (placed.Site?.Stones).Should().Be(stones, because: type.Name);
            ((int)placed.Progress)
                .Should()
                .Be(large ? 0 : 1, because: $"{type.Name}: only a large site waits for its digger");
            ((int)game.Map.At(x, y).Object.Code)
                .Should()
                .Be(large ? 3 : 2, because: $"{type.Name} takes the object of its size, never the castle's");
        }
    }

    [TestMethod]
    public void AGuardHutIsRefusedWhereOnlyAMineFitsAndAWatchtowerWhereOnlyASmallBuildingFits()
    {
        var mountain = World();
        var (mx, my) = Find(mountain, SiteClass.Mine);
        var small = World();
        var (sx, sy) = Find(small, SiteClass.Small);

        Apply(mountain, CommandKind.PlaceBuilding, mx, my, BuildingType.GuardHut)
            .Should()
            .BeFalse(because: "no guard hut in the mountains");
        Apply(small, CommandKind.PlaceBuilding, sx, sy, BuildingType.Watchtower).Should().BeFalse();
        Apply(small, CommandKind.PlaceBuilding, sx, sy, BuildingType.LargeCastle).Should().BeFalse();
        Apply(small, CommandKind.PlaceBuilding, sx, sy, BuildingType.GuardHut)
            .Should()
            .BeTrue(because: "a guard hut fits a site of 3");
    }

    [TestMethod]
    public void TheLargeCastleIsNoStorageAndIsTakenDownLikeAnyBuilding()
    {
        var game = World();
        var (x, y) = Find(game, SiteClass.Large);
        Apply(game, CommandKind.PlaceBuilding, x, y, BuildingType.LargeCastle).Should().BeTrue();

        game.Tables.IsStorage(BuildingType.LargeCastle).Should().BeFalse();
        game.Tables.IsStorage(BuildingType.Castle).Should().BeTrue();
        Apply(game, CommandKind.RemoveBuilding, x, y).Should().BeTrue();
        game.Buildings[1].IsDemolishing.Should().BeTrue();
        game.Buildings[0].Type.Should().Be(BuildingType.Castle, because: "the first castle is the one castle");
    }

    [TestMethod]
    public void AFinishedLargeCastleOfALayoutIsTakenDownByTheRemoveClickAndTheCastleStands()
    {
        var read = Layout.Read(
            LayoutText.Text(
                extra: """ "castle": {"x": 10, "y": 10}, "buildings": [{"type": "large-castle", "x": 13, "y": 10}] """
            ),
            "test.jsonc"
        );
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        var game = GameFactory.Create(Made(), read.Layout!.BuildMap());
        read.Layout.Apply(game).Should().BeNull();
        var finished = game.Buildings.Single(building => building.Type == BuildingType.LargeCastle);
        finished.Constructing.Should().BeFalse(because: "the layout's large castle stands finished");

        Apply(game, CommandKind.RemoveBuilding, 13, 10).Should().BeTrue();

        finished.IsDemolishing.Should().BeTrue();
        game.Buildings.Single(building => building.Type == BuildingType.Castle).IsDemolishing.Should().BeFalse();
    }
}
