using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The placement and the drawing take the building types a content set adds (ADR 0022): after the original's types, in the order of
// their stable names, told by name and never by an original code, which no entry of a set's own has (INV-0014). The tables are
// made-up; the map of the seed 1234,5678,9ABC has its castle at 15,5.
[TestClass]
public sealed class AddedBuildingPlacementTests
{
    static readonly BuildingType Charcoal = new() { Name = "charcoal-burner" };
    static readonly BuildingType Alchemist = new() { Name = "alchemist" };

    static BuildingEntry Added(string name, int tieRank) =>
        new()
        {
            Name = name,
            TieRank = tieRank,
            Size = BuildingSize.Small,
            Needs = new BuildingNeeds { Planks = 1, Stones = 1 },
            StandingDoor = 8,
            ConstructingDoor = 8,
            EarlyBlowStep = 0,
            LateBlowStep = 0,
            SecondFigure = false,
            IsStorage = false,
        };

    static ContentCatalog Catalog(params BuildingEntry[] added) =>
        TestCatalog.StandIn([.. TestCatalog.Buildings(), .. added]);

    static RuleTables Made(ContentCatalog catalog)
    {
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[1] = 3;
        classes[2] = 4;
        classes[3] = 5;
        classes[4] = 6;

        return new RuleTables(
            classes,
            MadeProgram.MadeStartStock(),
            jobData: MadeProgram.MadeJobData(),
            catalog: catalog
        );
    }

    static Game World(ContentCatalog catalog)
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
        var game = GameFactory.Create(Made(catalog), map);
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

    // The first free node of the castle's land that holds a small building's site with its flag's node free.
    static (int X, int Y) Find(Game game)
    {
        for (var y = 0; y < game.Map.Size.Height - 1; y++)
        {
            for (var x = 0; x < game.Map.Size.Width - 1; x++)
            {
                var result = BuildSite.Evaluate(game.Tables, game.Map, x, y, 0, hasCastle: true);
                if (result.Node == NodeStanding.Free && result.Site == SiteClass.Small)
                {
                    return (x, y);
                }
            }
        }

        throw new AssertFailedException("the map holds no free node of the site 3");
    }

    [TestMethod]
    public void TheAddedTypesComeAfterTheOriginalsInTheOrderOfTheirNames()
    {
        // The entries are given out of order, and neither has an original code.
        var placeable = BuildingPlacement.PlaceableOf(Catalog(Added("charcoal-burner", 100), Added("alchemist", 101)));

        placeable.ToList().Should().Equal(BuildingPlacement.Types.Concat([Alchemist, Charcoal]).ToList());
    }

    [TestMethod]
    public void TheCastleAndTheStorehouseAreNeverPlaceable()
    {
        var placeable = BuildingPlacement.PlaceableOf(Catalog(Added("charcoal-burner", 100)));

        placeable.ToList().Should().NotContain(BuildingType.Castle);
        placeable.ToList().Should().NotContain(BuildingType.Storehouse);
    }

    [TestMethod]
    public void TheOriginalsOfACatalogWithNoAddedTypeAreThe21InTheirOrder()
    {
        BuildingPlacement.PlaceableOf(Catalog()).ToList().Should().Equal(BuildingPlacement.Types.ToList());
        BuildingPlacement.Types.Count.Should().Be(21);
    }

    [TestMethod]
    public void AnAddedTypeIsPlacedAsASiteAndDrawn()
    {
        var catalog = Catalog(Added("charcoal-burner", 100));
        var game = World(catalog);
        var (x, y) = Find(game);

        Apply(game, CommandKind.PlaceBuilding, x, y, Charcoal).Should().BeTrue();

        game.Buildings[1].Type.Should().Be(Charcoal);
        ObjectDraws
            .Of(game.Map, game.Players.CastleOf(0), game.Buildings, catalog: catalog)
            .OfType<BuildingDraw>()
            .Single(draw => draw.Type != BuildingType.Castle)
            .Type.Should()
            .Be(Charcoal);
    }

    [TestMethod]
    public void ATypeTheCatalogAddsIsRefusedWithNoChangeInAGameWhoseCatalogLacksIt()
    {
        var game = World(Catalog());
        var (x, y) = Find(game);
        var events = game.History.Events.Count;

        Apply(game, CommandKind.PlaceBuilding, x, y, Charcoal).Should().BeFalse();

        game.Buildings.Count.Should().Be(1, because: "only the castle");
        game.History.Events.Count.Should().Be(events);
    }

    [TestMethod]
    public void TheCastleAndTheStorehouseAreRefusedWithNoChangeAndNoEvent()
    {
        var game = World(Catalog(Added("charcoal-burner", 100)));
        var (x, y) = Find(game);
        var events = game.History.Events.Count;

        foreach (var type in new[] { BuildingType.Castle, BuildingType.Storehouse })
        {
            Apply(game, CommandKind.PlaceBuilding, x, y, type).Should().BeFalse(because: type.Name);
            game.PlaceFinishedBuilding(type, x, y).Should().BeFalse(because: type.Name);
        }

        game.Buildings.Count.Should().Be(1, because: "only the castle");
        game.History.Events.Count.Should().Be(events);
    }

    // The game view's play state over the game: its things and the game, whose catalog names the building types.
    static PlayState StateOf(Game game) =>
        new()
        {
            CameraX = 0,
            CameraY = 0,
            Zoom = 1f,
            Seed = "1",
            Size = 1,
            Ticks = game.TickCount,
            Things = Thing.Of(game, null),
            Game = game,
        };

    [TestMethod]
    public void AnExpectAtNamesAnAddedTypeByItsStableName()
    {
        var game = World(Catalog(Added("charcoal-burner", 100)));
        var (x, y) = Find(game);
        Apply(game, CommandKind.PlaceBuilding, x, y, Charcoal);
        var script = PlayScript.Parse($"expect-at {x} {y} charcoal-burner", "play/t.play");

        script.Problems.Should().BeEmpty();
        StateOf(game).Check((ExpectAtStep)script.Steps.Single()).Should().BeNull();
    }

    [TestMethod]
    public void AnExpectCountOfANameNeitherTheEngineNorTheCatalogHoldsIsAnUnknownName()
    {
        var game = World(Catalog(Added("charcoal-burner", 100)));
        var step = (ExpectCountStep)PlayScript.Parse("expect-count alchemist = 0", "play/t.play").Steps.Single();

        StateOf(game).Check(step).Should().Contain("unknown name 'alchemist'");
    }

    [TestMethod]
    public void AFastForwardUntilACountOfAnUnknownNameFailsNamingItWithoutRunningATick()
    {
        var game = World(Catalog(Added("charcoal-burner", 100)));
        var ticks = game.TickCount;
        var step = (FastForwardStep)
            PlayScript.Parse("fast-forward until count alchemist >= 1 max 100", "play/t.play").Steps.Single();

        var problem = step.Run(game, _ => StateOf(game));

        problem.Should().Contain("unknown name 'alchemist'");
        game.TickCount.Should().Be(ticks, because: "no tick ran");
    }

    [TestMethod]
    public void AnAddedBuildingIsNotDrawnWithNoCatalogGiven()
    {
        var game = World(Catalog(Added("charcoal-burner", 100)));
        var (x, y) = Find(game);
        Apply(game, CommandKind.PlaceBuilding, x, y, Charcoal);

        ObjectDraws
            .Of(game.Map, game.Players.CastleOf(0), game.Buildings)
            .OfType<BuildingDraw>()
            .Count(draw => draw.Type == Charcoal)
            .Should()
            .Be(0);
    }
}
