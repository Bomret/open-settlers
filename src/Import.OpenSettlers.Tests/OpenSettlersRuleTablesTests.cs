using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using static OpenSettlers.Tests.BasicSet;

namespace OpenSettlers.Tests;

// The rule tables port of the basic content set: the checked-in rule files in content/basic/rules/ load into RuleTables with no
// install, every table of them reaches the tables, and a broken file is refused with its file and key.
[TestClass]
public sealed partial class OpenSettlersRuleTablesTests
{
    const string World = OpenSettlersRuleTables.WorldFile;
    const string Goods = OpenSettlersRuleTables.GoodsFile;
    const string Buildings = OpenSettlersRuleTables.BuildingsFile;
    const string Jobs = OpenSettlersRuleTables.JobsFile;

    // A copy of the checked-in rule files in the temp folder; a test edits one file's text and reads.
    sealed class RuleFolder : IDisposable
    {
        public RuleFolder()
        {
            Root = Path.Combine(Path.GetTempPath(), "open-settlers-rules-" + Guid.NewGuid().ToString("N"));
            foreach (var file in OpenSettlersRuleTables.Files)
            {
                var target = Path.Combine(Root, file);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(Path.Combine(BasicFolder(), file), target);
            }
        }

        public string Root { get; }

        public void Replace(string file, string find, string replacement)
        {
            var path = Path.Combine(Root, file);
            var text = File.ReadAllText(path);
            text.Should().Contain(find, because: $"the fixture edit {find} is not in {file}");
            File.WriteAllText(path, text.Replace(find, replacement));
        }

        public void ReplacePattern(string file, string pattern, string replacement)
        {
            var path = Path.Combine(Root, file);
            var text = File.ReadAllText(path);
            Regex.IsMatch(text, pattern).Should().BeTrue(because: $"the fixture edit {pattern} is not in {file}");
            File.WriteAllText(path, Regex.Replace(text, pattern, replacement));
        }

        public string Refusal()
        {
            var thrown = FluentActions
                .Invoking(() => new OpenSettlersRuleTables(Root).Read())
                .Should()
                .ThrowExactly<InvalidDataException>()
                .Which;

            return thrown.Message;
        }

        public void Dispose() => Directory.Delete(Root, true);
    }

    static void Refuses(string file, string find, string replacement, string key, string reason)
    {
        using var folder = new RuleFolder();
        folder.Replace(file, find, replacement);

        var message = folder.Refusal();

        message.Should().StartWith($"{file}: {key}: ");
        message.Should().Contain(reason);
    }

    [TestMethod]
    public void TheCheckedInRuleFilesLoadWithNoInstall()
    {
        // The port is built from the set's folder alone and names no install: it needs no SIEDLER_DIR.
        var tables = Checked();

        tables.ClassOf(MapObject.Flag).IsFlag.Should().BeTrue();
    }

    [TestMethod]
    public void EveryTableOfTheFilesReachesTheTablesAndNoneStaysAtTheConstructorsDefault()
    {
        var made = Checked();
        var empty = new RuleTables(
            new ObjectClass[RuleTables.ClassCount],
            [.. Enumerable.Range(0, 5).Select(_ => (IReadOnlyDictionary<Good, byte>)new Dictionary<Good, byte>())]
        );

        made.Classes.SequenceEqual(empty.Classes).Should().BeFalse(because: "object classes");
        made.StartStock.SelectMany(row => row.Values).All(count => count == 0).Should().BeFalse(because: "start stock");
        made.StepTimes.SequenceEqual(empty.StepTimes).Should().BeFalse(because: "step times");
        ((int)made.DoorSpeed(new Building(BuildingType.Castle, 0, 0, 0))).Should().NotBe(0, because: "door speeds");
        empty.Catalog.Buildings.Length.Should().Be(0, because: "no building types by default");
        made.ScanWindows.SequenceEqual(empty.ScanWindows).Should().BeFalse(because: "scan windows");
        made.Figures.FrameRows.SequenceEqual(empty.Figures.FrameRows).Should().BeFalse(because: "frame rows");
        empty.Catalog.Goods.Length.Should().Be(0, because: "no goods by default");
        made.Catalog.Goods.Length.Should().Be(26, because: "goods");
        made.Catalog.Goods.All(good => good.OriginalCode is null).Should().BeTrue(because: "no original codes");
        made.FillCounterOf(Good.Log).Should().Be(FillCounter.High, because: "good kinds");
        made.RoadCapacities.SequenceEqual(empty.RoadCapacities).Should().BeFalse(because: "road capacities");
        made.WalkRows.SequenceEqual(empty.WalkRows).Should().BeFalse(because: "walk rows");
        made.TransportPriority(Good.Log).Should().NotBe(0, because: "transport priorities");
        made.Catalog.Buildings.Length.Should().Be(25, because: "building types");
        made.Catalog.Buildings.All(type => type.OriginalCode is null)
            .Should()
            .BeTrue(because: "no original building codes");
        made.SizeOf(BuildingType.Sawmill).Should().Be(BuildingSize.Large, because: "building sizes");
        made.NeedsOf(BuildingType.Sawmill).Planks.Should().NotBe(0, because: "building needs");
        made.ClassOfGood(Good.Plank).Should().NotBeNull(because: "good classes");
        made.DistributionOrder(0).Length.Should().BeGreaterThan(0, because: "distribution orders");
        made.DistributionDefaults.Count.Should().Be(23, because: "a stand-in word for each distribution setting");
        made.WorkerOf(BuildingType.Woodcutter).Should().NotBeNull(because: "worker requests");
        made.StoneAt(BuildingType.Mill, 2).Should().BeTrue(because: "material order");
        ((int)made.BlowStep(BuildingType.Woodcutter, late: false)).Should().NotBe(0, because: "blow steps");
        made.Get<WorkerRequest>(new Builder()).Job.Should().Be(new Builder(), because: "job data");
    }

    // The table the application's CarrierBehaviorTests runs the busy-road rule under, in the test of the same name there.
    [TestMethod]
    public void TheBasicSetsRoadCapacitiesAreTheTableTheBusyRoadTestRuns()
    {
        var tables = Checked();

        Enumerable
            .Range(0, RuleTables.RoadCapacityCount)
            .Select(tables.RoadCapacity)
            .ToArray()
            .Should()
            .Equal([1, 1, 2, 2, 3, 3, 4, 4]);
    }

    [TestMethod]
    public void TheBasicSetsJobsAreNamedByStableNameAndHaveNoCodes()
    {
        var tables = Checked();

        tables
            .Catalog.Jobs.Select(entry => entry.Name)
            .ToArray()
            .Should()
            .Equal([.. Job.Ported.Select(job => job.Name).Order(StringComparer.Ordinal)]);
        tables.Catalog.Jobs.All(entry => entry.OriginalCode is null).Should().BeTrue();
        tables.Catalog.Require(new Woodcutter()).Name.Should().Be("woodcutter");
        tables.Catalog.Require(new Knight(3)).Name.Should().Be("knight-level-3");
    }

    // The order the History Edition's codes give the same types (fisher-hut 1, woodcutter-hut 2, boat-builder 3, ... sawmill 0x11, the mines 5 to 8, the military types 0xb, 0x15, and 0x16, the smelters 0x12 and 0x17, the toolmaker 0x13, the weaponsmith 0x14, castle 0x18).
    [TestMethod]
    public void TheBasicSetsTieRanksOrderItsBuildingTypesAsTheHistoryEditionOrdersThem()
    {
        var tables = Checked();

        tables
            .Catalog.Buildings.OrderBy(entry => entry.TieRank)
            .Select(entry => entry.Name)
            .ToArray()
            .Should()
            .Equal([
                "fisher-hut",
                "woodcutter-hut",
                "boat-builder",
                "stonecutter-hut",
                "granite-mine",
                "coal-mine",
                "iron-mine",
                "gold-mine",
                "forester-hut",
                "storehouse",
                "guard-hut",
                "farm",
                "butcher",
                "pig-farm",
                "mill",
                "baker",
                "sawmill",
                "iron-smelter",
                "toolmaker",
                "weaponsmith",
                "watchtower",
                "large-castle",
                "gold-smelter",
                "castle",
                "charcoal-burner",
            ]);
    }

    // The basic set's own values: the knight room is the project's own making, and the large castle is a building of its own that is no storage.
    [TestMethod]
    public void TheBasicSetsMilitaryTypesHaveASizeNeedsAndKnightRoomOfTheirOwnAndOnlyTheFirstCastleAndTheStorehouseAreStorages()
    {
        var catalog = Checked().Catalog;

        (BuildingType Type, BuildingSize Size, int Room)[] expected =
        [
            (BuildingType.GuardHut, BuildingSize.Small, 2),
            (BuildingType.Watchtower, BuildingSize.Large, 5),
            (BuildingType.LargeCastle, BuildingSize.Large, 10),
        ];
        foreach (var (type, size, room) in expected)
        {
            var entry = catalog.Require(type);
            entry.Size.Should().Be(size, because: type.Name);
            entry.KnightRoom.Should().Be(room, because: type.Name);
            entry.Worker.Should().BeNull(because: type.Name);
            entry.IsStorage.Should().BeFalse(because: type.Name);
            entry.OriginalCode.Should().BeNull(because: type.Name);
        }

        catalog.Require(BuildingType.Castle).IsStorage.Should().BeTrue();
        var storehouse = catalog.Require(BuildingType.Storehouse);
        storehouse.IsStorage.Should().BeTrue();
        storehouse.Size.Should().Be(BuildingSize.Large);
        storehouse.Worker.Should().BeNull(because: "its keeper is the carrier it asks for as a storage");
        catalog.Require(BuildingType.Castle).KnightRoom.Should().Be(0);
        catalog.Require(BuildingType.Baker).KnightRoom.Should().Be(0);
    }

    [TestMethod]
    public void TheBasicSetsMinesDigTheDepositAndTheGoodTheirDigsKeyNames()
    {
        var tables = Checked();

        // The deposit types of the map's generation: gold 1, iron ore 2, coal 3, stone 4.
        tables.DiggingOf(BuildingType.GraniteMine).Should().Be(new MineDigging { Deposit = 4, Yields = Good.Stone });
        tables.DiggingOf(BuildingType.CoalMine).Should().Be(new MineDigging { Deposit = 3, Yields = Good.Coal });
        tables.DiggingOf(BuildingType.IronMine).Should().Be(new MineDigging { Deposit = 2, Yields = Good.IronOre });
        tables.DiggingOf(BuildingType.GoldMine).Should().Be(new MineDigging { Deposit = 1, Yields = Good.GoldOre });
        tables.DiggingOf(BuildingType.Castle).Should().BeNull(because: "a building that is no mine digs nothing");
    }

    [TestMethod]
    public void TheBasicSetsCharcoalBurnerIsAConverterWorkedByTheConverterWorkerThatMakesCoalOfLogs()
    {
        var tables = Checked();

        var recipe = tables.RecipeOf(OpenSettlersSource.CharcoalBurner);

        recipe.Should().NotBeNull(because: "the charcoal burner has a recipe");
        recipe.Inputs.Should().ContainSingle().Which.Good.Should().Be(Good.Log);
        recipe.Output.Should().Be(Good.Coal);
        (tables.Catalog.Require(OpenSettlersSource.CharcoalBurner).Worker?.Job)
            .Should()
            .BeAssignableTo<ConverterWorker>();
        (tables.Catalog.Require(OpenSettlersSource.CharcoalBurner).Worker?.Tool).Should().Be(Good.None);
    }

    [TestMethod]
    public void TheCharcoalBurnersScaffoldIsAsLargeAsTheSizeTheBuildingsFileGivesIt()
    {
        var size = Checked().SizeOf(OpenSettlersSource.CharcoalBurner);

        OpenSettlersSource.ScaffoldIsLarge(OpenSettlersSource.CharcoalBurner).Should().Be(size == BuildingSize.Large);
    }

    [TestMethod]
    public void ARecipeWithNoStretchIsRefusedNamingTheFileAndTheBuilding() =>
        Refuses(
            Buildings,
            "\"stretches\": [{ \"time\": 4096, \"holdsNode\": true, \"atWork\": true }]",
            "\"stretches\": []",
            "buildings.charcoal-burner.recipe.stretches",
            "at least one stretch"
        );

    const string LogInput = "\"inputs\": [{ \"good\": \"log\", \"rank\": 255 }]";

    [TestMethod]
    public void ARecipeOutputThatIsNoGoodIsRefusedNamingTheFileAndTheBuilding() =>
        Refuses(
            Buildings,
            "\"output\": \"coal\"",
            "\"output\": \"cola\"",
            "buildings.charcoal-burner.recipe.output",
            "cola"
        );

    [TestMethod]
    public void ARecipeWithNoInputOrThreeIsRefusedNamingTheFileAndTheBuilding()
    {
        Refuses(Buildings, LogInput, "\"inputs\": []", "buildings.charcoal-burner.recipe.inputs", "one or two inputs");
        Refuses(
            Buildings,
            LogInput,
            "\"inputs\": [{ \"good\": \"log\" }, { \"good\": \"plank\" }, { \"good\": \"fish\" }]",
            "buildings.charcoal-burner.recipe.inputs",
            "3 entries"
        );
    }

    [TestMethod]
    public void ARecipeKeyTheFileDoesNotKnowIsRefusedNamingTheFileAndTheBuilding() =>
        Refuses(
            Buildings,
            "\"output\": \"coal\"",
            "\"speed\": 2, \"output\": \"coal\"",
            "buildings.charcoal-burner.recipe.speed",
            "unknown key"
        );

    [TestMethod]
    public void ARecipeTheCatalogRefusesReachesThePersonAsTheSetsLoadFailureNamingTheBuilding()
    {
        using var folder = new RuleFolder();
        folder.Replace(Buildings, LogInput, "\"inputs\": [{ \"good\": \"log\" }, { \"good\": \"log\" }]");

        var message = folder.Refusal();

        message.Should().Contain("charcoal-burner");
        message.Should().Contain("log twice");
    }

    [TestMethod]
    public void OnlyTheCharcoalBurnerOfTheBasicSetHasARecipe()
    {
        var withRecipe = Checked()
            .Catalog.Buildings.Where(entry => entry.Recipe is not null)
            .Select(entry => entry.Name);

        withRecipe.ToArray().Should().Equal(["charcoal-burner"]);
    }

    // TwoInputRequest keeps the two inputs of a smelter, the toolmaker, and the weaponsmith apart only where they count in different fill bytes.
    [TestMethod]
    public void TheBasicSetsTwoInputBuildingsCountTheirInputsInDifferentFillBytes()
    {
        var tables = Checked();

        foreach (
            var (building, first, second) in new[]
            {
                ("iron smelter", Good.Coal, Good.IronOre),
                ("gold smelter", Good.Coal, Good.GoldOre),
                ("toolmaker", Good.Plank, Good.Iron),
                ("weaponsmith", Good.Coal, Good.Iron),
            }
        )
        {
            tables
                .FillCounterOf(second)
                .Should()
                .NotBe(tables.FillCounterOf(first), because: $"the {building}'s {first.Name} and {second.Name}");
        }
    }

    [TestMethod]
    public void ADigsKeyIsReadFromTheFileAndNotFromTheTypesName()
    {
        using var folder = new RuleFolder();
        folder.Replace(
            Buildings,
            "\"digs\": { \"deposit\": \"stone\", \"yields\": \"stone\" }",
            "\"digs\": { \"deposit\": \"gold\", \"yields\": \"iron-ore\" }"
        );

        var digging = new OpenSettlersRuleTables(folder.Root).Read().DiggingOf(BuildingType.GraniteMine);

        digging.Should().Be(new MineDigging { Deposit = 1, Yields = Good.IronOre });
    }

    [TestMethod]
    public void ADigsDepositThatIsNoDepositTypeIsRefusedNamingTheKey() =>
        Refuses(
            Buildings,
            "\"digs\": { \"deposit\": \"stone\"",
            "\"digs\": { \"deposit\": \"lava\"",
            "buildings.granite-mine.digs.deposit",
            "lava"
        );

    [TestMethod]
    public void AKnightRoomOutsideOneToFifteenIsRefusedNamingTheFile()
    {
        using var folder = new RuleFolder();
        folder.Replace(Buildings, "\"knightRoom\": 2,", "\"knightRoom\": 0,");

        var message = FluentActions
            .Invoking(() => new OpenSettlersRuleTables(folder.Root).Read())
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which.Message;

        message.Should().StartWith($"{Buildings}: ");
        message.Should().Contain("knightRoom");
    }

    [TestMethod]
    public void AnOccupationRoomOnABuildingWithoutKnightRoomIsRefusedNamingTheFile()
    {
        using var folder = new RuleFolder();
        folder.Replace(Buildings, "\"knightRoom\": 2,", "");
        folder.Replace(Buildings, "\"goldRoom\": 1,", "");
        folder.Replace(Buildings, "\"claim\": { \"fullUpTo\": 1, \"weights\": [20, 12, 6, 3, 1] },", "");

        var message = FluentActions
            .Invoking(() => new OpenSettlersRuleTables(folder.Root).Read())
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which.Message;

        message.Should().StartWith($"{Buildings}: ");
        message.Should().Contain("occupationRoom");
    }

    [TestMethod]
    public void AnOccupationRoomOfTheWrongLengthOrAboveTheRoomIsRefusedNamingTheFile()
    {
        foreach (var table in new[] { "[1, 1, 1, 2]", "[1, 1, 1, 2, 3]" })
        {
            using var folder = new RuleFolder();
            folder.Replace(Buildings, "[1, 1, 1, 2, 2]", table);

            var message = FluentActions
                .Invoking(() => new OpenSettlersRuleTables(folder.Root).Read())
                .Should()
                .ThrowExactly<InvalidDataException>()
                .Which.Message;

            message.Should().StartWith($"{Buildings}: ");
            message.Should().Contain("occupationRoom");
        }
    }

    [TestMethod]
    public void TheBasicSetStatesItsMilitarySettingsAndItsRoomTables()
    {
        using var folder = new RuleFolder();
        var tables = new OpenSettlersRuleTables(folder.Root).Read();

        tables.MilitaryDefaults[MilitarySetting.CastleDefenders].Should().Be(3);
        tables.MilitaryDefaults[MilitarySetting.Occupation(3)].Should().Be(4);
        tables.MilitaryDefaults[MilitarySetting.Kept(3)].Should().Be(3);
        tables.MilitaryDefaults[MilitarySetting.Attackers].Should().Be(0);
        tables.Catalog.Require(BuildingType.GuardHut).OccupationRoom.Should().Equal(1, 1, 1, 2, 2);
        tables.Catalog.Require(BuildingType.Castle).OccupationRoom.Should().BeEmpty();
    }

    [TestMethod]
    public void AKeptMinimumAboveItsOccupationIsRefusedNamingTheFile()
    {
        using var folder = new RuleFolder();
        folder.Replace(
            Buildings,
            "\"hinterland\": { \"occupation\": 1, \"kept\": 0 }",
            "\"hinterland\": { \"occupation\": 1, \"kept\": 2 }"
        );

        var message = FluentActions
            .Invoking(() => new OpenSettlersRuleTables(folder.Root).Read())
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which.Message;

        message.Should().StartWith($"{Buildings}: ");
        message.Should().Contain("kept");
    }

    // Only a building that knights occupy claims territory, so a claim on a type other than the castle without a knightRoom would
    // claim from its placement as the castle does.
    [TestMethod]
    public void AClaimOnABuildingWithoutKnightRoomIsRefusedNamingTheFile() =>
        Refuses(Buildings, "\"knightRoom\": 2,", "", "buildings.guard-hut.claim", "claim needs knightRoom");

    // A military building without a claim would be occupied and never claim a node.
    [TestMethod]
    public void AKnightRoomOnABuildingWithoutClaimIsRefusedNamingTheFile() =>
        Refuses(
            Buildings,
            "\"claim\": { \"fullUpTo\": 1, \"weights\": [20, 12, 6, 3, 1] },",
            "",
            "buildings.guard-hut.knightRoom",
            "knightRoom needs claim"
        );

    // The gold a military building holds is its own fact of the set: a stand-in the project made up, since the basic set invents its values.
    [TestMethod]
    public void TheBasicSetsMilitaryTypesStateTheGoldTheyHold()
    {
        var catalog = Checked().Catalog;

        catalog.Require(BuildingType.GuardHut).GoldRoom.Should().Be(1);
        catalog
            .Require(BuildingType.GuardHut)
            .Weight.Should()
            .Be(2, because: "a military building weighs the knights it holds");
        catalog
            .Require(BuildingType.Castle)
            .Weight.Should()
            .Be(12, because: "the castle's stand-in weight lies in StandInRules");
        catalog.Require(BuildingType.Watchtower).GoldRoom.Should().Be(3);
        catalog.Require(BuildingType.LargeCastle).GoldRoom.Should().Be(5);
        catalog.Require(BuildingType.Castle).GoldRoom.Should().Be(0);
        catalog.Require(BuildingType.Baker).GoldRoom.Should().Be(0);
    }

    [TestMethod]
    public void AGoldRoomOnABuildingWithoutKnightRoomIsRefusedNamingTheFile() =>
        Refuses(
            Buildings,
            "\"worker\": { \"job\": \"baker\", \"tool\": \"none\" },",
            "\"worker\": { \"job\": \"baker\", \"tool\": \"none\" }, \"goldRoom\": 2,",
            "buildings.baker.goldRoom",
            "goldRoom needs knightRoom"
        );

    [TestMethod]
    public void AKnightRoomOnABuildingWithoutGoldRoomIsRefusedNamingTheFile() =>
        Refuses(Buildings, "\"goldRoom\": 1,", "", "buildings.guard-hut.knightRoom", "knightRoom needs goldRoom");

    [TestMethod]
    public void AGoldRoomOutsideOneToFifteenIsRefusedNamingTheFile() =>
        Refuses(Buildings, "\"goldRoom\": 1,", "\"goldRoom\": 16,", "buildings.guard-hut.goldRoom", "goldRoom");

    // The attack of a military building is its own fact of the set (INV-0014): the rings an attack window counts knights in, and the most
    // knights it offers against the type. The values are stand-ins the project made up.
    [TestMethod]
    public void TheBasicSetsMilitaryTypesStateTheirAttack()
    {
        var catalog = Checked().Catalog;

        catalog.Require(BuildingType.GuardHut).Attack.Should().Be(new AttackRule { Reach = 16, Offer = 2 });
        catalog.Require(BuildingType.Watchtower).Attack.Should().Be(new AttackRule { Reach = 16, Offer = 5 });
        catalog.Require(BuildingType.LargeCastle).Attack.Should().Be(new AttackRule { Reach = 16, Offer = 10 });
        catalog.Require(BuildingType.Castle).Attack.Should().Be(new AttackRule { Reach = 9, Offer = 12 });
        catalog.Require(BuildingType.Baker).Attack.Should().BeNull();
    }

    // The castle takes an optional attack the same way: with it the castle's entry states an attack, without it none.
    [TestMethod]
    public void ACastleEntryWithAnAttackStatesItAndOneWithoutStatesNone()
    {
        using var folder = new RuleFolder();
        folder.Replace(
            Buildings,
            "\"attack\": { \"reach\": 9, \"offer\": 12 },",
            "\"attack\": { \"reach\": 7, \"offer\": 4 },"
        );
        var with = new OpenSettlersRuleTables(folder.Root).Read().Catalog.Require(BuildingType.Castle).Attack;
        folder.Replace(Buildings, "\"attack\": { \"reach\": 7, \"offer\": 4 },", "");
        var without = new OpenSettlersRuleTables(folder.Root).Read().Catalog.Require(BuildingType.Castle).Attack;

        with.Should().Be(new AttackRule { Reach = 7, Offer = 4 });
        without.Should().BeNull();
    }

    [TestMethod]
    public void ACastleAttackOfferOutsideOneToFifteenIsRefusedNamingTheFile() =>
        Refuses(
            Buildings,
            "\"attack\": { \"reach\": 9, \"offer\": 12 },",
            "\"attack\": { \"reach\": 7, \"offer\": 16 },",
            "buildings.castle.attack.offer",
            "offer"
        );

    [TestMethod]
    public void AnAttackOnABuildingWithoutKnightRoomIsRefusedNamingTheFile() =>
        Refuses(
            Buildings,
            "\"worker\": { \"job\": \"baker\", \"tool\": \"none\" },",
            "\"worker\": { \"job\": \"baker\", \"tool\": \"none\" }, \"attack\": { \"reach\": 12, \"offer\": 2 },",
            "buildings.baker.attack",
            "attack needs knightRoom"
        );

    [TestMethod]
    public void AnAttackReachOutsideOneToThirtyTwoIsRefusedNamingTheFile() =>
        Refuses(
            Buildings,
            "\"attack\": { \"reach\": 16, \"offer\": 2 }",
            "\"attack\": { \"reach\": 33, \"offer\": 2 }",
            "buildings.guard-hut.attack.reach",
            "reach"
        );

    [TestMethod]
    public void AJobNameThatIsNoJobOfTheEngineIsRefusedWithTheNamesItKnows()
    {
        using var folder = new RuleFolder();
        folder.Replace(Jobs, "\"baker\",", "\"chef\",");

        var message = folder.Refusal();

        message.Should().StartWith($"{Jobs}: names[0]: 'chef' is no stable name of a job, use baker, boat-builder");
    }

    [TestMethod]
    public void AJobOfTheEngineThatTheListLeavesOutIsRefusedNamingIt()
    {
        using var folder = new RuleFolder();
        folder.Replace(Jobs, "\"baker\",", "");

        var message = folder.Refusal();

        message.Should().StartWith($"{Jobs}: names: the list leaves out baker");
    }

    [TestMethod]
    public void TheBasicSetsBuildingTypesAreNamedByStableNameHaveNoCodesAndStateTheSecondFigure()
    {
        var tables = Checked();

        tables
            .Catalog.Buildings.Select(entry => entry.Name)
            .ToArray()
            .Should()
            .Equal([
                "baker",
                "boat-builder",
                "butcher",
                "castle",
                "charcoal-burner",
                "coal-mine",
                "farm",
                "fisher-hut",
                "forester-hut",
                "gold-mine",
                "gold-smelter",
                "granite-mine",
                "guard-hut",
                "iron-mine",
                "iron-smelter",
                "large-castle",
                "mill",
                "pig-farm",
                "sawmill",
                "stonecutter-hut",
                "storehouse",
                "toolmaker",
                "watchtower",
                "weaponsmith",
                "woodcutter-hut",
            ]);
        tables.Catalog.Buildings.All(entry => entry.OriginalCode is null).Should().BeTrue();
        tables.TakesSecondFigure(BuildingType.Sawmill).Should().BeTrue();
        tables.TakesSecondFigure(BuildingType.Farm).Should().BeFalse();
        tables.IsStorage(BuildingType.Castle).Should().BeTrue();
        tables.IsStorage(BuildingType.Storehouse).Should().BeTrue();
        tables.IsStorage(BuildingType.Woodcutter).Should().BeFalse();
        ((int)tables.NoBuildingDoor).Should().Be(0);
    }

    [TestMethod]
    public void ABuildingKeyThatIsABuildPanelNameIsRefusedNamingTheKey()
    {
        using var folder = new RuleFolder();
        folder.Replace(OpenSettlersRuleTables.BuildingsFile, "\"woodcutter-hut\": {", "\"woodcutter\": {");

        var refusal = FluentActions
            .Invoking(() => new OpenSettlersRuleTables(folder.Root).Read())
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        refusal.Message.Should().Contain("woodcutter-hut");
    }

    // The windows are the basic set's stand-ins: they double with every second size, as each map side does.
    [TestMethod]
    public void TheBasicSetNamesTheScanWindowOfEveryMapSize()
    {
        ScanWindows(Checked()).Should().Equal([8, 12, 16, 24, 32, 48, 64, 96]);
    }

    [TestMethod]
    [DataRow(new int[0], new[] { 8, 12, 16, 16, 16, 16, 16, 16 })]
    [DataRow(new[] { 5 }, new[] { 8, 12, 16, 32, 32, 32, 32, 32 })]
    public void ALargeMapSizeTheFileLeavesOutTakesTheScanWindowOfTheLargestSizeItNames(int[] named, int[] windows)
    {
        using var folder = new RuleFolder();
        foreach (var size in MapSize.Offered.Where(size => size.Value > 3 && !named.Contains(size.Value)))
        {
            folder.ReplacePattern(World, $"\"{size.Width}x{size.Height}\": [0-9]+,", "");
        }

        ScanWindows(new OpenSettlersRuleTables(folder.Root).Read()).Should().Equal(windows);
    }

    [TestMethod]
    public void ARuleFileWithoutTheScanWindowOfSize3IsRefused()
    {
        Refuses(World, "\"64x64\": 16,", "", "scanWindows.64x64", "missing");
    }

    static int[] ScanWindows(RuleTables tables) =>
        [.. MapSize.Offered.Select(size => (int)tables.ScanWindow(size.Value))];

    [TestMethod]
    public void TheValuesOfTheFilesAreEncodedAsTheTablesHoldThem()
    {
        var tables = Checked();

        tables.ClassOf(new MapObject { Code = 4 }).IsCastle.Should().BeTrue();
        tables.ClassOf(new MapObject { Code = 72 }).IsStone.Should().BeTrue();
        ((int)tables.StepTime(4)).Should().Be(64, because: "a flat step, shape 4 + 9 * 0");
        ((int)tables.StepTime(4 + 9 * 5 + 4)).Should().Be(124, because: "a steep climb in the sixth direction");
        ((int)tables.DoorSpeed(new Building(BuildingType.Castle, 0, 0, 0, constructing: true)))
            .Should()
            .Be(20, because: "the castle's door while it is built");
        ((int)tables.ScanWindow(3)).Should().Be(16, because: "the map size value 3 is 64 by 64");
        tables.Figures.FrameRow(81).Should().Be(-1);
        ((int)tables.RoadCapacity(5)).Should().Be(3);
        tables.WalkDirection(0, 0).Should().Be(0, because: "row 0 starts east");
        tables.WalkDirection(12, 0).Should().Be(5, because: "row 12 starts north");
        tables.TransportPriority(Good.Plank).Should().Be(26);
        tables.FillCounterOf(Good.Log).Should().Be(FillCounter.High);
        tables.FillCounterOf(Good.Plank).Should().Be(FillCounter.Low);
        tables.ClassOfGood(Good.Stone)!.Value.Word.Should().Be(RequestWord.Second);
        tables
            .DistributionOrder(0)[0]
            .Goods.Single()
            .Should()
            .Be(Good.Stone, because: "the draw 0 takes the second list");
        tables.DistributionOrder(1)[0].Goods.Single().Should().Be(Good.Log, because: "the draw 1 takes the third list");
        tables
            .DistributionOrder(2)[0]
            .Goods.Single()
            .Should()
            .Be(Good.Plank, because: "any other draw takes the first list");
        tables
            .DistributionDefaults[DistributionSetting.ConstructionPlanks]
            .Should()
            .Be((ushort)61440, because: "rank 240");
        tables.DistributionDefaults[DistributionSetting.MillGrain].Should().Be((ushort)51200, because: "rank 200");
        tables.DistributionDefaults[DistributionSetting.PigFarmGrain].Should().Be((ushort)46080, because: "rank 180");
        tables.SizeOf(BuildingType.Sawmill).Should().Be(BuildingSize.Large);
        tables.NeedsOf(BuildingType.Sawmill).Stones.Should().Be(2);
        tables.WorkerOf(BuildingType.Woodcutter)!.Tool.Name.Should().Be("hatchet", because: "the hatchet");
        ((int)tables.BlowStep(BuildingType.Woodcutter, late: false))
            .Should()
            .Be(4096, because: "32768 over eight blows");
        ((int)tables.StartStock[0][Good.Plank]).Should().Be(12, because: "the plank of the first start stock level");
        ((int)tables.Get<PigFarmRates>(new PigFarmer()).Growth[0])
            .Should()
            .Be(58982, because: "90 percent of the 16-bit draw");
    }

    [TestMethod]
    public void TheCountsOfEveryGoodAgreeWithItsHandoverCounter()
    {
        var tables = Checked();

        foreach (var entry in tables.Catalog.Goods)
        {
            var good = new Good { Name = entry.Name };

            tables.FillCounterOf(good).Should().Be(entry.HandoverCounter, because: $"the counts of {entry.Name}");
        }
    }

    // The handover counter and resource-1 counting the basic set plays with, as the file states them; the values are the ones the
    // domain derived from the good's number before the file stated them.
    [TestMethod]
    public void TheFileStatesTheHandoverCounterAndResource1CountingOfEveryGood()
    {
        var tables = Checked();
        var low = new[] { "fish", "pig", "meat", "grain", "flour", "bread", "plank", "coal" };

        tables.Catalog.Goods.Length.Should().Be(26);
        foreach (var entry in tables.Catalog.Goods)
        {
            var good = new Good { Name = entry.Name };

            tables
                .HandoverCounterOf(good)
                .Should()
                .Be(
                    low.Contains(entry.Name) ? FillCounter.Low : FillCounter.High,
                    because: $"the handover of {entry.Name}"
                );
            tables
                .CountsAgainstResource1(good)
                .Should()
                .Be(entry.Name is "gold-ore" or "gold", because: $"resource 1 counting of {entry.Name}");
        }
    }

    [TestMethod]
    public void TheCatalogOfTheFilesHoldsGoodsWithNoOriginalCodeInOrdinalOrderOfTheirNames()
    {
        var names = Checked().Catalog.Goods.Select(entry => entry.Name).ToArray();

        names.Should().Equal([.. names.Order(StringComparer.Ordinal)]);
        Checked().Catalog.Goods.All(entry => entry.OriginalCode is null).Should().BeTrue();
    }

    [GeneratedRegex(@"\.Get<(\w+)>\(new (\w+)\(\)\)")]
    private static partial Regex JobDataRead();

    [GeneratedRegex(@"\.Get<\w+>\(")]
    private static partial Regex AnyGenericGet();

    // The simulation, the adapters, and the views read a job's data through RuleTables.Get<T>(new Job()). The History Edition
    // source's own looks read the install's figure adds and are no simulation; the content set's source reads none.
    [TestMethod]
    public void EveryJobDataTheSimulationReadsIsSuppliedByTheFiles()
    {
        var source = Path.Combine(RepositoryRoot(), "src");
        var texts = Directory
            .EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(file =>
            {
                // The test and helper projects read job data to test it and are no simulation.
                var folder = Path.GetRelativePath(source, file).Split(Path.DirectorySeparatorChar)[0];

                return folder is not ("Import.HistoryEdition" or "Import.OpenSettlers" or "Testing")
                    && !folder.EndsWith(".Tests", StringComparison.Ordinal)
                    && !folder.EndsWith(".Testing", StringComparison.Ordinal);
            })
            .Select(file => (File: file, Text: File.ReadAllText(file)))
            .ToList();
        foreach (var (file, text) in texts)
        {
            JobDataRead()
                .Count(text)
                .Should()
                .Be(
                    AnyGenericGet().Count(text),
                    because: $"{file} reads job data in a form the scan does not resolve: write Get<Data>(new Job())"
                );
        }

        var reads = texts
            .SelectMany(entry =>
                JobDataRead()
                    .Matches(entry.Text)
                    .Select(match => (Data: match.Groups[1].Value, Job: match.Groups[2].Value))
            )
            .Distinct()
            .ToList();
        var tables = Checked();
        var types = typeof(RuleTables).Assembly.GetTypes();
        var get = typeof(RuleTables).GetMethod(nameof(RuleTables.Get))!;

        reads.Should().NotBeEmpty(because: "no read of a job's data found: the scan is broken");
        foreach (var (data, job) in reads)
        {
            var dataType = types.Single(type => type.Name == data);
            var jobInstance = Activator.CreateInstance(types.Single(type => type.Name == job));
            try
            {
                get.MakeGenericMethod(dataType).Invoke(tables, [jobInstance]).Should().NotBeNull();
            }
            catch (TargetInvocationException e)
            {
                Assert.Fail(
                    $"the simulation reads {data} of {job}, which the basic files do not supply: {e.InnerException?.Message}"
                );
            }
        }
    }

    [TestMethod]
    public void AMalformedFileIsRefusedWithItsNameAndTheLine()
    {
        using var folder = new RuleFolder();
        folder.Replace(World, "\"objectClasses\": {", "\"objectClasses\": {{");

        var message = folder.Refusal();

        message.Should().StartWith($"{World}: line ");
        message.Should().Contain("not valid JSONC");
    }

    [TestMethod]
    public void AMissingFileIsRefusedWithItsNameAndTheRootKey()
    {
        using var folder = new RuleFolder();
        File.Delete(Path.Combine(folder.Root, Jobs));

        folder.Refusal().Should().StartWith($"{Jobs}: $: missing");
    }

    [TestMethod]
    public void AFrameKeyThatIsNotInCanonicalSpellingIsRefused()
    {
        Refuses(World, "\"81\": -1,", "\"081\": -1,", "frameRows.frames.081", "not a frame number");
    }

    [TestMethod]
    public void TheBasicSetStatesItsOwnSixCharacterWordsForEachOfTheElevenCharacters()
    {
        var characters = Checked().Characters!;

        characters.Of(new Character { Value = 1 }).Should().Equal(5, 9000, 14000, 2, 3000, 60300);
        characters.Of(new Character { Value = 11 }).Should().Equal(15, 19000, 34000, 22, 33000, 63300);
        Enumerable
            .Range(Character.First, Character.Last)
            .Select(value => string.Join(',', characters.Of(new Character { Value = value })))
            .Distinct()
            .Count()
            .Should()
            .Be(Character.Last, because: "no two characters share a row");
    }

    [TestMethod]
    public void ASetThatLeavesOutTheCharactersIsRefusedAtLoad()
    {
        Refuses(World, "\"characters\": [", "\"charactersTypo\": [", "characters", "missing");
    }

    [TestMethod]
    public void ACharacterRowOfAnotherLengthOrAWordOutOfARangeIsRefused()
    {
        Refuses(World, "[5, 9000, 14000, 2, 3000, 60300],", "[5, 9000, 14000, 2, 3000],", "characters[0]", "holds 5");
        Refuses(
            World,
            "[5, 9000, 14000, 2, 3000, 60300],",
            "[5, 9000, 14000, 2, 3000, 70000],",
            "characters[0][5]",
            "70000"
        );
    }

    [TestMethod]
    public void TheBasicSetStatesItsOwnAvoidanceShapesForTheRoadSearch()
    {
        var shapes = Checked().RoadAvoidance!;

        shapes.Farm.Should().HaveCount(RoadAvoidance.FarmSide * RoadAvoidance.FarmSide);
        shapes.Forester.Should().HaveCount(RoadAvoidance.ForesterSide * RoadAvoidance.ForesterSide);
        shapes
            .Farm[3 * RoadAvoidance.FarmSide + 3]
            .Should()
            .Be(3, because: "the costs rise to 3 at the farm's own node");
        shapes.Forester[6 * RoadAvoidance.ForesterSide + 6].Should().Be(4);
    }

    [TestMethod]
    public void ASetThatLeavesOutTheAvoidanceShapesIsRefusedAtLoad()
    {
        Refuses(World, "\"avoidance\": {", "\"avoidanceTypo\": {", "avoidance", "missing");
    }

    [TestMethod]
    public void AnAvoidanceShapeOfAnotherSizeOrACostOutOfRangeIsRefused()
    {
        Refuses(World, "[1, 1, 1, 1, 1, 1, 1],", "[1, 1, 1, 1, 1, 1],", "avoidance.farm[0]", "holds 6");
        Refuses(World, "[1, 2, 3, 3, 3, 2, 1],", "[1, 2, 64, 3, 3, 2, 1],", "avoidance.farm[2][2]", "64");
    }

    [TestMethod]
    public void TheBasicSetStatesItsOwnAttackChanceTable()
    {
        var table = Checked().AttackChances!;

        table.Words.Should().HaveCount(AttackChanceTable.Count);
        table.Words[0].Should().Be(450);
        table.Words[16].Should().Be(13250);
        table.Words.Should().BeInAscendingOrder(because: "the chance grows with the level");
        table
            .Words.Intersect(MadeProgram.MadeAttackChances().Words)
            .Should()
            .BeEmpty(because: "no word is the original's");
    }

    [TestMethod]
    public void ASetThatLeavesOutTheAttackChancesIsRefusedAtLoad()
    {
        Refuses(World, "\"attackChances\": [", "\"attackChancesTypo\": [", "attackChances", "missing");
    }

    [TestMethod]
    public void AnAttackChanceTableOfAnotherLengthIsRefused()
    {
        Refuses(World, "[450, 1250, 2050, ", "[450, ", "attackChances", "holds");
    }

    [TestMethod]
    public void TheBasicSetStatesItsOwnObjectCounterTable()
    {
        var table = Checked().ObjectCounters!;

        table[1].Should().Be(0x54, because: "the flag, at the offset the opponent reads for flags");
        table[3].Should().Be(ObjectCounterTable.Building, because: "a large building");
        table[127].Should().Be(0);
    }

    // The opponent's goals read the offset 0xa + 2 * n as the counter of building type n (1 to 24), so no object counts there.
    [TestMethod]
    public void TheBasicSetCountsNoObjectOnTheCounterOfABuildingType()
    {
        var table = Checked().ObjectCounters!;
        var buildingOffsets = Enumerable.Range(1, 24).Select(type => 0xa + (2 * type)).ToHashSet();

        Enumerable
            .Range(0, 128)
            .Where(code => buildingOffsets.Contains(table[code]))
            .Should()
            .BeEmpty(because: "a counter slot of a building type holds only buildings");
    }

    // The scorers of the computer opponent's goals 2 and 4 read the trees at the offset 0x3c and the stone heaps at 0x40
    // (docs/rules/computer-survey.md, "The counters"); the offsets 0x30 and 0x34 are the counters of building types.
    [TestMethod]
    public void TheBasicSetCountsEveryTreeAtTheOffsetTheTreeGoalReadsAndEveryStoneHeapAtTheStoneGoalsOffset()
    {
        var table = Checked().ObjectCounters!;

        Enumerable
            .Range(MapObject.FirstTreeCode, MapObject.EndTreeCode - MapObject.FirstTreeCode)
            .Select(code => (int)table[code])
            .Should()
            .AllBeEquivalentTo(0x3c, because: "the trees");
        Enumerable
            .Range(MapObject.FirstHeapCode, MapObject.LastHeapCode - MapObject.FirstHeapCode + 1)
            .Select(code => (int)table[code])
            .Should()
            .AllBeEquivalentTo(0x40, because: "the stone heaps");
    }

    [TestMethod]
    public void ASetThatLeavesOutTheObjectCountersIsRefusedAtLoad()
    {
        Refuses(World, "\"objectCounters\": [", "\"objectCountersTypo\": [", "objectCounters", "missing");
    }

    [TestMethod]
    public void AnObjectCounterRowOfAnotherLengthIsRefused()
    {
        Refuses(
            World,
            "[0, 84, 128, 128, 128, 0, 0, 0, 60, 60, 60, 60, 60, 60, 60, 60],",
            "[0, 84, 128],",
            "objectCounters[0]",
            "holds 3"
        );
    }

    [TestMethod]
    public void AMissingTableIsRefusedWithItsKey()
    {
        Refuses(World, "\"stepTimes\": {", "\"stepTimesTypo\": {", "stepTimes", "missing");
    }

    [TestMethod]
    public void AMissingJobsDataIsRefusedWithItsKey()
    {
        Refuses(Jobs, "\"digger\": {", "\"diggerTypo\": {", "jobs.digger", "missing");
    }

    [TestMethod]
    public void AKeyTheFileDoesNotKnowIsRefusedWithItsKey()
    {
        Refuses(Jobs, "\"builder\": {", "\"extra\": 1, \"builder\": {", "jobs.extra", "unknown key");
    }

    [TestMethod]
    public void ARoadTableOfTheWrongCountIsRefused()
    {
        Refuses(
            World,
            "    4, // Every longer road: four carriers, the most the road tables allow for.\n",
            "",
            "roadCapacities",
            "8"
        );
    }

    [TestMethod]
    public void AWalkRowOfTheWrongCountIsRefused()
    {
        Refuses(
            World,
            "[\"east\", \"south-east\", \"north\", \"south\", \"north-west\", \"west\"], // Last stepped east: on",
            "[\"east\"], // Last stepped east: on",
            "walkRows[0]",
            "6"
        );
    }

    [TestMethod]
    public void ADuplicateKeyIsRefusedWithItsKey()
    {
        Refuses(World, "\"flag\": [1],", "\"flag\": [1], \"flag\": [2],", "objectClasses.flag", "duplicate key");
    }

    [TestMethod]
    public void AnUnknownDirectionIsRefused()
    {
        Refuses(
            World,
            "[\"east\", \"south-east\", \"north\", \"south\", \"north-west\", \"west\"], // Last stepped east: on",
            "[\"east\", \"up\", \"north\", \"south\", \"north-west\", \"west\"], // Last stepped east: on",
            "walkRows[0][1]",
            "up"
        );
    }

    [TestMethod]
    public void AnUnknownSizeIsRefused()
    {
        Refuses(
            Buildings,
            "\"size\": \"small\", // A hut beside the trees.",
            "\"size\": \"huge\",",
            "buildings.woodcutter-hut.size",
            "huge"
        );
    }

    [TestMethod]
    public void AnUnknownMaterialIsRefused()
    {
        Refuses(
            Buildings,
            "\"materials\": [\"plank\", \"plank\"], // Two planks, in turn.\n      \"blows\": { \"firstHalf\": 8, \"secondHalf\": 8 }, // Eight blows a material, two materials, split evenly.\n      \"secondFigure\": \"one-figure\", // A small hut is built by one builder's figure.\n      \"worker\": { \"job\": \"woodcutter\"",
            "\"materials\": [\"plank\", \"brick\"],\n      \"blows\": { \"firstHalf\": 8, \"secondHalf\": 8 },\n      \"secondFigure\": \"one-figure\", // A small hut is built by one builder's figure.\n      \"worker\": { \"job\": \"woodcutter\"",
            "buildings.woodcutter-hut.materials[1]",
            "brick"
        );
    }

    [TestMethod]
    public void ADoorSpeedOutOfItsRangeIsRefused()
    {
        Refuses(
            Buildings,
            "\"door\": { \"standing\": 20,",
            "\"door\": { \"standing\": 32,",
            "buildings.castle.door.standing",
            "0 to 31"
        );
    }

    [TestMethod]
    public void TransportPrioritiesThatAreNotEachRankOnceAreRefused()
    {
        Refuses(Goods, "\"priority\": 26,", "\"priority\": 25,", "goods.stone.priority", "rank 25");
    }

    [TestMethod]
    public void AHandoverCounterOtherThanLowOrHighIsRefused()
    {
        Refuses(
            Goods,
            "\"fish\": { \"counts\": \"low\", \"handover\": \"low\",",
            "\"fish\": { \"counts\": \"low\", \"handover\": \"none\",",
            "goods.fish.handover",
            "handover counter"
        );
    }

    [TestMethod]
    public void AResource1CountingOtherThanCountsOrNoneIsRefused()
    {
        Refuses(
            Goods,
            "\"fish\": { \"counts\": \"low\", \"handover\": \"low\", \"resource1\": \"none\",",
            "\"fish\": { \"counts\": \"low\", \"handover\": \"low\", \"resource1\": \"yes\",",
            "goods.fish.resource1",
            "resource 1 counting"
        );
    }

    [TestMethod]
    public void AGoodWithNoHandoverKeyIsRefused()
    {
        Refuses(
            Goods,
            "\"fish\": { \"counts\": \"low\", \"handover\": \"low\", ",
            "\"fish\": { \"counts\": \"low\", ",
            "goods.fish.handover",
            "missing"
        );
    }

    [TestMethod]
    public void PigGrowthOfNotExactlyEightStepsIsRefused()
    {
        Refuses(
            Jobs,
            "        20, // Seven pigs held: the pens are crowded, so growth slows.\n",
            "",
            "jobs.pig-farmer.growth",
            "8"
        );
    }

    [TestMethod]
    public void ADistributionOrderCountOtherThanThreeIsRefused()
    {
        Refuses(Goods, "// Last stones.\n    ],\n", "// Last stones.\n    ],\n    [],\n", "distribution", "3");
    }

    [TestMethod]
    public void AStartStockRowOfTheWrongCountIsRefused()
    {
        Refuses(Goods, "\"fish\": [0, 0, 1, 2, 4],", "\"fish\": [0, 0, 1, 2],", "startStock.fish", "5");
    }

    // Every value of a rule file states its reason: a line that holds a value ends in a comment or sits under a comment line.
    [TestMethod]
    public void EveryValueLineOfTheRuleFilesCarriesAComment()
    {
        var lacking = new List<string>();
        foreach (var file in OpenSettlersRuleTables.Files)
        {
            var lines = File.ReadAllLines(Path.Combine(BasicFolder(), file));
            for (var at = 0; at < lines.Length; at++)
            {
                var code = CodeOf(lines[at]).Trim().TrimEnd(',');
                var structural =
                    code.Length == 0 || code is "{" or "}" or "[" or "]" || code.EndsWith('{') || code.EndsWith('[');
                var commented =
                    lines[at].Contains("//") && !lines[at].TrimStart().StartsWith("//")
                    || at > 0 && lines[at - 1].TrimStart().StartsWith("//");
                if (!structural && !commented)
                {
                    lacking.Add($"{file}:{at + 1}");
                }
            }
        }

        lacking.Should().BeEmpty(because: $"value lines without a reason: {string.Join(", ", lacking)}");
    }

    // The line without its trailing comment: a // inside a string is no comment.
    static string CodeOf(string line)
    {
        var quoted = false;
        for (var at = 0; at < line.Length - 1; at++)
        {
            quoted ^= line[at] == '"';
            if (!quoted && line[at] == '/' && line[at + 1] == '/')
            {
                return line[..at];
            }
        }

        return line;
    }
}
