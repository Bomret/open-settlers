using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The building types of the content catalog (ADR 0020): the catalog's refusals, order, and lookups, what the exporters write for a
// type with no original code, the order of commands, the layout's names, and the readout, with made-up entries.
[TestClass]
public sealed class BuildingCatalogTests
{
    // The tie rank is the code, or the hash of the name for a type with none, where the test gives no rank.
    static BuildingEntry Entry(string name, int? code = null, int? rank = null) =>
        new()
        {
            Name = name,
            OriginalCode = code,
            TieRank = rank ?? code ?? (int)Fnv1a.Of(name),
            Size = BuildingSize.Small,
            Needs = new BuildingNeeds { Planks = 1, Stones = 0 },
            StandingDoor = 8,
            ConstructingDoor = 8,
            EarlyBlowStep = 0x1000,
            LateBlowStep = 0x1000,
            SecondFigure = false,
            IsStorage = false,
        };

    [TestMethod]
    public void TheCatalogOrdersItsBuildingTypesByStableNameWhateverOrderTheSourceGives()
    {
        var forward = new ContentCatalog([], [Entry("woodcutter-hut"), Entry("baker"), Entry("castle")]);
        var backward = new ContentCatalog([], [Entry("castle"), Entry("baker"), Entry("woodcutter-hut")]);

        forward.Buildings.Select(entry => entry.Name).ToArray().Should().Equal(["baker", "castle", "woodcutter-hut"]);
        backward
            .Buildings.Select(entry => entry.Name)
            .ToArray()
            .Should()
            .Equal([.. forward.Buildings.Select(entry => entry.Name)]);
    }

    [TestMethod]
    public void TheCatalogRefusesADuplicateNameADuplicateCodeAndABadNameNamingTheEntry()
    {
        var name = FluentActions
            .Invoking(() => new ContentCatalog([], [Entry("farm"), Entry("farm")]))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;
        var code = FluentActions
            .Invoking(() => new ContentCatalog([], [Entry("farm", 5), Entry("mill", 5)]))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;
        var bad = FluentActions
            .Invoking(() => new ContentCatalog([], [Entry("Pig Farm")]))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;

        name.Message.Should().Contain("farm");
        code.Message.Should().Contain("mill");
        code.Message.Should().Contain("original code");
        bad.Message.Should().Contain("Pig Farm");
    }

    [TestMethod]
    public void TheCatalogRefusesTwoTypesWithOneTieRankNamingBoth()
    {
        var error = FluentActions
            .Invoking(() => new ContentCatalog([], [Entry("smithy", rank: 3), Entry("mint", rank: 3)]))
            .Should()
            .ThrowExactly<ArgumentException>()
            .Which;

        error.Message.Should().Be("The building type 'smithy' is refused: mint has this tie rank, 3.");
    }

    [TestMethod]
    public void NoBuildingIsNeverAnEntryAndATypeTheCatalogLacksIsAnErrorNamingIt()
    {
        var catalog = new ContentCatalog([], [Entry("farm")]);

        catalog.EntryOf(BuildingType.None).Should().BeNull();
        catalog.EntryOf(BuildingType.Mill).Should().BeNull();
        catalog.Require(BuildingType.Farm).Name.Should().Be("farm");
        var error = FluentActions
            .Invoking(() => catalog.Require(BuildingType.Mill))
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which;
        error.Message.Should().Contain("mill");
        error.Message.Should().Contain("farm");
    }

    [TestMethod]
    public void AnOriginalTypeWritesItsCodeAndATypeWithNoCodeTheWordOfItsNameWithTheLowByteClear()
    {
        var catalog = new ContentCatalog([], [Entry("farm", 0xc), Entry("smithy"), Entry("woodcutter-hut", 2)]);
        var smithy = new BuildingType { Name = "smithy" };

        BuildingWords.Of(catalog, BuildingType.Farm).Should().Be(0xc);
        BuildingWords.Of(catalog, BuildingType.None).Should().Be(BuildingWords.NoBuilding);
        var word = BuildingWords.Of(catalog, smithy);
        (word & 0xff).Should().Be(0, because: "no constructing bit and no original code");
        word.Should().BeGreaterThan(0, because: "it never reads as no building");
        word.Should().Be((int)(Fnv1a.Of("smithy") & 0x7fffff00));
        BuildingWords.HasCode(catalog, smithy).Should().BeFalse();
        BuildingWords.HasCode(catalog, BuildingType.Farm).Should().BeTrue();
    }

    [TestMethod]
    public void TheTypeIndexOfABuildingUnderConstructionAddsTheConstructingBitToTheWordOfNoCodeToo()
    {
        var catalog = new ContentCatalog([], [Entry("farm", 0xc), Entry("smithy")]);
        var smithy = new BuildingType { Name = "smithy" };

        BuildingEncoder.TypeIndex(new Building(BuildingType.Farm, 1, 1, 0, true), catalog).Should().Be(0xc | 0x20);
        BuildingEncoder
            .TypeIndex(new Building(smithy, 1, 1, 0, true), catalog)
            .Should()
            .Be(BuildingWords.Of(catalog, smithy) | 0x20);
        BuildingEncoder.TypeIndex(Building.Free(), catalog).Should().Be(-1, because: "a free slot keeps -1");
    }

    [TestMethod]
    public void TwoCommandsOfOneTickThatDifferOnlyByBuildingComeInTheOrderOfTheirTieRanks()
    {
        // The woodcutter's hut ranks 2 and the baker 0x10, as their codes in the original: the woodcutter's hut comes first, though the
        // baker's stable name comes first.
        Command Place(BuildingType? type) =>
            new()
            {
                Tick = 1,
                Player = 0,
                Kind = CommandKind.PlaceBuilding,
                X = 4,
                Y = 4,
                Building = type,
            };
        var queue = new CommandQueue(TestCatalog.Default);
        queue.Add(Place(BuildingType.Woodcutter), 0);
        queue.Add(Place(BuildingType.Baker), 0);
        queue.Add(Place(null), 0);

        var taken = new System.Collections.Generic.List<BuildingType?>();
        while (queue.TryTakeDue(1, out var command))
        {
            taken.Add(command.Building);
        }

        taken.Should().Equal([null, BuildingType.Woodcutter, BuildingType.Baker]);
    }

    // A game on the made-up tables with a layout that stands a finished woodcutter's hut. With codeless, no building type of the catalog
    // has an original code, as under the basic set; a type named in omit is left out of the catalog.
    static Game Started(bool codeless, string? omit, out string? problem)
    {
        var layout = Layout
            .Read(
                LayoutText.Text(
                    extra: """
                    "castle": {"x": 10, "y": 10},
                    "flags": [{"x": 14, "y": 11}],
                    "roads": [{"x": 11, "y": 11, "directions": [0, 0, 0]}],
                    "buildings": [{"type": "woodcutter-hut", "x": 13, "y": 10}]
                    """
                ),
                "test.jsonc"
            )
            .Layout!;
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[MapObject.Flag.Code] = 3;
        var buildings = TestCatalog
            .Buildings(door: 8)
            .Where(entry => entry.Name != omit)
            .Select(entry => codeless ? entry with { OriginalCode = null } : entry);
        var game = GameFactory.Create(
            new RuleTables(classes, MadeProgram.MadeStartStock(), catalog: TestCatalog.StandIn(buildings)),
            layout.BuildMap()
        );
        problem = layout.Apply(game);

        return game;
    }

    [TestMethod]
    public void ATypeWithNoCodeStandsExportsItsWordAndShowsItsNameWithNoRawValueBesideIt()
    {
        var game = Started(codeless: true, omit: null, out var problem);

        problem.Should().BeNull();
        var hut = game.Buildings.Single(building => building.Type == BuildingType.Woodcutter);
        var catalog = game.Tables.Catalog;
        var word = BuildingWords.Of(catalog, hut.Type);
        game.History.Events.Of(game.History.BuildingId(game.Buildings.ToList().IndexOf(hut)))
            .Last()
            .State.Fields.Single(field => field.Field == "type")
            .Value.Should()
            .Be(word);
        var line = Thing.Of(hut, catalog).Line();
        line.Should().Contain("woodcutter-hut");
        line.Contains("type=").Should().BeFalse(because: "a type with no code shows its name alone");
        var farm = Thing.Of(new Building(BuildingType.Farm, 1, 1, 0), TestCatalog.Default).Line();
        farm.Should().Contain("type=0x0c");
    }

    [TestMethod]
    public void TheDigestOfATypeWithNoCodeIsTheSameOnEveryRunAndDiffersFromTheOneOfItsOriginalCode()
    {
        var first = Started(codeless: true, omit: null, out _).Digest();
        var again = Started(codeless: true, omit: null, out _).Digest();
        var coded = Started(codeless: false, omit: null, out _).Digest();

        again.Should().Be(first);
        coded.Should().NotBe(first);
    }

    [TestMethod]
    public void ARuleThatMeetsABuildingTypeTheCatalogLacksStopsWithAnErrorNamingIt()
    {
        var game = Started(codeless: false, omit: "sawmill", out _);
        var sawmill = new Building(BuildingType.Sawmill, 1, 1, 0);

        var error = FluentActions
            .Invoking(() => game.Tables.DoorSpeed(sawmill))
            .Should()
            .ThrowExactly<InvalidOperationException>()
            .Which;

        error.Message.Should().Contain("sawmill");
    }

    [TestMethod]
    public void ALayoutNamingATypeTheCatalogLacksIsRefusedWithTheNamesItKnows()
    {
        var game = Started(codeless: false, omit: "woodcutter-hut", out var problem);

        problem.Should().StartWith("test.jsonc: buildings[0]: the building type \"woodcutter-hut\" is no stable name");
        problem.Should().Contain("use baker, butcher, coal-mine, farm, fisher-hut");
        problem!.Contains("woodcutter-hut,").Should().BeFalse();
        game.Buildings.Any(building => building.Type == BuildingType.Woodcutter).Should().BeFalse();
    }

    [TestMethod]
    public void AScriptSelectorNamesABuildingTypeByItsStableName()
    {
        foreach (
            var name in new[]
            {
                "castle",
                "woodcutter-hut",
                "fisher-hut",
                "sawmill",
                "storehouse",
                "pig-farm",
                "guard-hut",
                "watchtower",
                "large-castle",
            }
        )
        {
            var (selector, problem) = ThingSelector.Parse(name);

            selector.Should().NotBeNull(because: $"{name}: {problem}");
        }
    }

    [TestMethod]
    public void TheReadoutNamesEachMilitaryTypeByItsNameAndItsOriginalCode()
    {
        foreach (
            var (type, code) in new[]
            {
                (BuildingType.GuardHut, 0x0b),
                (BuildingType.Watchtower, 0x15),
                (BuildingType.LargeCastle, 0x16),
            }
        )
        {
            var line = Thing.Of(new Building(type, 1, 1, 0), TestCatalog.Default).Line();

            line.Should().Contain(type.Name);
            line.Should().Contain($"type=0x{code:x2}");
        }
    }
}
