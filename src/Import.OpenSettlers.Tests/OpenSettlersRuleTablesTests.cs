using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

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

    static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "OpenSettlers.csproj")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("OpenSettlers.csproj not found above the test output");
    }

    static string BasicFolder() => Path.Combine(RepositoryRoot(), "content", "basic");

    static RuleTables Checked() => new OpenSettlersRuleTables(BasicFolder()).Read();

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
            Assert.Contains(find, text, $"the fixture edit {find} is not in {file}");
            File.WriteAllText(path, text.Replace(find, replacement));
        }

        public string Refusal()
        {
            var thrown = Assert.ThrowsExactly<InvalidDataException>(() => new OpenSettlersRuleTables(Root).Read());

            return thrown.Message;
        }

        public void Dispose() => Directory.Delete(Root, true);
    }

    static void Refuses(string file, string find, string replacement, string key, string reason)
    {
        using var folder = new RuleFolder();
        folder.Replace(file, find, replacement);

        var message = folder.Refusal();

        Assert.StartsWith($"{file}: {key}: ", message);
        Assert.Contains(reason, message);
    }

    [TestMethod]
    public void TheCheckedInRuleFilesLoadWithNoInstall()
    {
        // The port is built from the set's folder alone and names no install: it needs no SIEDLER_DIR.
        var tables = Checked();

        Assert.IsTrue(tables.ClassOf(MapObject.Flag).IsFlag);
    }

    [TestMethod]
    public void EveryTableOfTheFilesReachesTheTablesAndNoneStaysAtTheConstructorsDefault()
    {
        var made = Checked();
        var empty = new RuleTables(
            new ObjectClass[RuleTables.ClassCount],
            [.. Enumerable.Range(0, 5).Select(_ => (IReadOnlyDictionary<Good, byte>)new Dictionary<Good, byte>())]
        );

        Assert.IsFalse(made.Classes.SequenceEqual(empty.Classes), "object classes");
        Assert.IsFalse(made.StartStock.SelectMany(row => row.Values).All(count => count == 0), "start stock");
        Assert.IsFalse(made.StepTimes.SequenceEqual(empty.StepTimes), "step times");
        Assert.AreNotEqual(0, made.DoorSpeed(new Building(BuildingType.Castle, 0, 0, 0)), "door speeds");
        Assert.AreEqual(0, empty.Catalog.Buildings.Length, "no building types by default");
        Assert.IsFalse(made.ScanWindows.SequenceEqual(empty.ScanWindows), "scan windows");
        Assert.IsFalse(made.Figures.FrameRows.SequenceEqual(empty.Figures.FrameRows), "frame rows");
        Assert.AreEqual(0, empty.Catalog.Goods.Length, "no goods by default");
        Assert.AreEqual(26, made.Catalog.Goods.Length, "goods");
        Assert.IsTrue(made.Catalog.Goods.All(good => good.OriginalCode is null), "no original codes");
        Assert.AreEqual(FillCounter.High, made.FillCounterOf(Good.Log), "good kinds");
        Assert.IsFalse(made.RoadCapacities.SequenceEqual(empty.RoadCapacities), "road capacities");
        Assert.IsFalse(made.WalkRows.SequenceEqual(empty.WalkRows), "walk rows");
        Assert.AreNotEqual(0, made.TransportPriority(Good.Log), "transport priorities");
        Assert.AreEqual(23, made.Catalog.Buildings.Length, "building types");
        Assert.IsTrue(made.Catalog.Buildings.All(type => type.OriginalCode is null), "no original building codes");
        Assert.AreEqual(BuildingSize.Large, made.SizeOf(BuildingType.Sawmill), "building sizes");
        Assert.AreNotEqual(0, made.NeedsOf(BuildingType.Sawmill).Planks, "building needs");
        Assert.IsNotNull(made.ClassOfGood(Good.Plank), "good classes");
        Assert.IsGreaterThan(0, made.DistributionOrder(0).Length, "distribution orders");
        Assert.AreEqual(23, made.DistributionDefaults.Count, "a stand-in word for each distribution setting");
        Assert.IsNotNull(made.WorkerOf(BuildingType.Woodcutter), "worker requests");
        Assert.IsTrue(made.StoneAt(BuildingType.Mill, 2), "material order");
        Assert.AreNotEqual(0, made.BlowStep(BuildingType.Woodcutter, late: false), "blow steps");
        Assert.AreEqual(new Builder(), made.Get<WorkerRequest>(new Builder()).Job, "job data");
    }

    // The table the application's CarrierBehaviorTests runs the busy-road rule under, in the test of the same name there.
    [TestMethod]
    public void TheBasicSetsRoadCapacitiesAreTheTableTheBusyRoadTestRuns()
    {
        var tables = Checked();

        CollectionAssert.AreEqual(
            new byte[] { 1, 1, 2, 2, 3, 3, 4, 4 },
            Enumerable.Range(0, RuleTables.RoadCapacityCount).Select(tables.RoadCapacity).ToArray()
        );
    }

    [TestMethod]
    public void TheBasicSetsJobsAreNamedByStableNameAndHaveNoCodes()
    {
        var tables = Checked();

        CollectionAssert.AreEqual(
            Job.Ported.Select(job => job.Name).Order(StringComparer.Ordinal).ToArray(),
            tables.Catalog.Jobs.Select(entry => entry.Name).ToArray()
        );
        Assert.IsTrue(tables.Catalog.Jobs.All(entry => entry.OriginalCode is null));
        Assert.AreEqual("woodcutter", tables.Catalog.Require(new Woodcutter()).Name);
        Assert.AreEqual("knight-level-3", tables.Catalog.Require(new Knight(3)).Name);
    }

    // The order the History Edition's codes give the same types (fisher-hut 1, woodcutter-hut 2, ... sawmill 0x11, the mines 5 to 8, the military types 0xb, 0x15, and 0x16, the smelters 0x12 and 0x17, the toolmaker 0x13, the weaponsmith 0x14, castle 0x18).
    [TestMethod]
    public void TheBasicSetsTieRanksOrderItsBuildingTypesAsTheHistoryEditionOrdersThem()
    {
        var tables = Checked();

        CollectionAssert.AreEqual(
            new[]
            {
                "fisher-hut",
                "woodcutter-hut",
                "stonecutter-hut",
                "granite-mine",
                "coal-mine",
                "iron-mine",
                "gold-mine",
                "forester-hut",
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
            },
            tables.Catalog.Buildings.OrderBy(entry => entry.TieRank).Select(entry => entry.Name).ToArray()
        );
    }

    // The basic set's own values: the knight room is the project's own making, and the large castle is a building of its own that is no storage.
    [TestMethod]
    public void TheBasicSetsMilitaryTypesHaveASizeNeedsAndKnightRoomOfTheirOwnAndOnlyTheFirstCastleIsAStorage()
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
            Assert.AreEqual(size, entry.Size, type.Name);
            Assert.AreEqual(room, entry.KnightRoom, type.Name);
            Assert.IsNull(entry.Worker, type.Name);
            Assert.IsFalse(entry.IsStorage, type.Name);
            Assert.IsNull(entry.OriginalCode, type.Name);
        }

        Assert.IsTrue(catalog.Require(BuildingType.Castle).IsStorage);
        Assert.AreEqual(0, catalog.Require(BuildingType.Castle).KnightRoom);
        Assert.AreEqual(0, catalog.Require(BuildingType.Baker).KnightRoom);
    }

    [TestMethod]
    public void TheBasicSetsMinesDigTheDepositAndTheGoodTheirDigsKeyNames()
    {
        var tables = Checked();

        // The deposit types of the map's generation: gold 1, iron ore 2, coal 3, stone 4.
        Assert.AreEqual(
            new MineDigging { Deposit = 4, Yields = Good.Stone },
            tables.DiggingOf(BuildingType.GraniteMine)
        );
        Assert.AreEqual(new MineDigging { Deposit = 3, Yields = Good.Coal }, tables.DiggingOf(BuildingType.CoalMine));
        Assert.AreEqual(
            new MineDigging { Deposit = 2, Yields = Good.IronOre },
            tables.DiggingOf(BuildingType.IronMine)
        );
        Assert.AreEqual(
            new MineDigging { Deposit = 1, Yields = Good.GoldOre },
            tables.DiggingOf(BuildingType.GoldMine)
        );
        Assert.IsNull(tables.DiggingOf(BuildingType.Castle), "a building that is no mine digs nothing");
    }

    [TestMethod]
    public void TheBasicSetsCharcoalBurnerIsAConverterWorkedByTheConverterWorkerThatMakesCoalOfLogs()
    {
        var tables = Checked();

        var recipe = tables.RecipeOf(OpenSettlersSource.CharcoalBurner);

        Assert.IsNotNull(recipe, "the charcoal burner has a recipe");
        Assert.AreEqual(Good.Log, Assert.ContainsSingle(recipe.Inputs).Good);
        Assert.AreEqual(Good.Coal, recipe.Output);
        Assert.IsInstanceOfType<ConverterWorker>(tables.Catalog.Require(OpenSettlersSource.CharcoalBurner).Worker?.Job);
        Assert.AreEqual(Good.None, tables.Catalog.Require(OpenSettlersSource.CharcoalBurner).Worker?.Tool);
    }

    [TestMethod]
    public void TheCharcoalBurnersScaffoldIsAsLargeAsTheSizeTheBuildingsFileGivesIt()
    {
        var size = Checked().SizeOf(OpenSettlersSource.CharcoalBurner);

        Assert.AreEqual(
            size == BuildingSize.Large,
            OpenSettlersSource.ScaffoldIsLarge(OpenSettlersSource.CharcoalBurner)
        );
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

        Assert.Contains("charcoal-burner", message);
        Assert.Contains("log twice", message);
    }

    [TestMethod]
    public void OnlyTheCharcoalBurnerOfTheBasicSetHasARecipe()
    {
        var withRecipe = Checked()
            .Catalog.Buildings.Where(entry => entry.Recipe is not null)
            .Select(entry => entry.Name);

        CollectionAssert.AreEqual(new[] { "charcoal-burner" }, withRecipe.ToArray());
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
            Assert.AreNotEqual(
                tables.FillCounterOf(first),
                tables.FillCounterOf(second),
                $"the {building}'s {first.Name} and {second.Name}"
            );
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

        Assert.AreEqual(new MineDigging { Deposit = 1, Yields = Good.IronOre }, digging);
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

        var message = Assert
            .ThrowsExactly<InvalidDataException>(() => new OpenSettlersRuleTables(folder.Root).Read())
            .Message;

        StringAssert.StartsWith(message, $"{Buildings}: ");
        StringAssert.Contains(message, "knightRoom");
    }

    [TestMethod]
    public void AKnightsWantedOnABuildingWithoutKnightRoomIsRefusedNamingTheFile()
    {
        using var folder = new RuleFolder();
        folder.Replace(Buildings, "\"knightRoom\": 2,", "\"knightsWanted\": 1,");

        var message = Assert
            .ThrowsExactly<InvalidDataException>(() => new OpenSettlersRuleTables(folder.Root).Read())
            .Message;

        StringAssert.StartsWith(message, $"{Buildings}: ");
        StringAssert.Contains(message, "knightsWanted");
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

    [TestMethod]
    public void AJobNameThatIsNoJobOfTheEngineIsRefusedWithTheNamesItKnows()
    {
        using var folder = new RuleFolder();
        folder.Replace(Jobs, "\"baker\",", "\"chef\",");

        var message = folder.Refusal();

        Assert.StartsWith($"{Jobs}: names[0]: 'chef' is no stable name of a job, use baker, builder", message);
    }

    [TestMethod]
    public void AJobOfTheEngineThatTheListLeavesOutIsRefusedNamingIt()
    {
        using var folder = new RuleFolder();
        folder.Replace(Jobs, "\"baker\",", "");

        var message = folder.Refusal();

        Assert.StartsWith($"{Jobs}: names: the list leaves out baker", message);
    }

    [TestMethod]
    public void TheBasicSetsBuildingTypesAreNamedByStableNameHaveNoCodesAndStateTheSecondFigure()
    {
        var tables = Checked();

        CollectionAssert.AreEqual(
            new[]
            {
                "baker",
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
                "toolmaker",
                "watchtower",
                "weaponsmith",
                "woodcutter-hut",
            },
            tables.Catalog.Buildings.Select(entry => entry.Name).ToArray()
        );
        Assert.IsTrue(tables.Catalog.Buildings.All(entry => entry.OriginalCode is null));
        Assert.IsTrue(tables.TakesSecondFigure(BuildingType.Sawmill));
        Assert.IsFalse(tables.TakesSecondFigure(BuildingType.Farm));
        Assert.IsTrue(tables.IsStorage(BuildingType.Castle));
        Assert.IsFalse(tables.IsStorage(BuildingType.Woodcutter));
        Assert.AreEqual(0, tables.NoBuildingDoor);
    }

    [TestMethod]
    public void ABuildingKeyThatIsABuildPanelNameIsRefusedNamingTheKey()
    {
        using var folder = new RuleFolder();
        folder.Replace(OpenSettlersRuleTables.BuildingsFile, "\"woodcutter-hut\": {", "\"woodcutter\": {");

        var refusal = Assert.ThrowsExactly<InvalidDataException>(() => new OpenSettlersRuleTables(folder.Root).Read());

        StringAssert.Contains(refusal.Message, "woodcutter-hut");
    }

    [TestMethod]
    public void TheValuesOfTheFilesAreEncodedAsTheTablesHoldThem()
    {
        var tables = Checked();

        Assert.IsTrue(tables.ClassOf(new MapObject { Code = 4 }).IsCastle);
        Assert.IsTrue(tables.ClassOf(new MapObject { Code = 72 }).IsStone);
        Assert.AreEqual(64, tables.StepTime(4), "a flat step, shape 4 + 9 * 0");
        Assert.AreEqual(124, tables.StepTime(4 + 9 * 5 + 4), "a steep climb in the sixth direction");
        Assert.AreEqual(
            20,
            tables.DoorSpeed(new Building(BuildingType.Castle, 0, 0, 0, constructing: true)),
            "the castle's door while it is built"
        );
        Assert.AreEqual(16, tables.ScanWindow(3), "the map size value 3 is 64 by 64");
        Assert.AreEqual(-1, tables.Figures.FrameRow(81));
        Assert.AreEqual(3, tables.RoadCapacity(5));
        Assert.AreEqual(0, tables.WalkDirection(0, 0), "row 0 starts east");
        Assert.AreEqual(5, tables.WalkDirection(12, 0), "row 12 starts north");
        Assert.AreEqual(26, tables.TransportPriority(Good.Plank));
        Assert.AreEqual(FillCounter.High, tables.FillCounterOf(Good.Log));
        Assert.AreEqual(FillCounter.Low, tables.FillCounterOf(Good.Plank));
        Assert.AreEqual(RequestWord.Second, tables.ClassOfGood(Good.Stone)!.Value.Word);
        Assert.AreEqual(Good.Stone, tables.DistributionOrder(0)[0].Goods.Single(), "the draw 0 takes the second list");
        Assert.AreEqual(Good.Log, tables.DistributionOrder(1)[0].Goods.Single(), "the draw 1 takes the third list");
        Assert.AreEqual(
            Good.Plank,
            tables.DistributionOrder(2)[0].Goods.Single(),
            "any other draw takes the first list"
        );
        Assert.AreEqual((ushort)61440, tables.DistributionDefaults[DistributionSetting.ConstructionPlanks], "rank 240");
        Assert.AreEqual((ushort)51200, tables.DistributionDefaults[DistributionSetting.MillGrain], "rank 200");
        Assert.AreEqual((ushort)46080, tables.DistributionDefaults[DistributionSetting.PigFarmGrain], "rank 180");
        Assert.AreEqual(BuildingSize.Large, tables.SizeOf(BuildingType.Sawmill));
        Assert.AreEqual(2, tables.NeedsOf(BuildingType.Sawmill).Stones);
        Assert.AreEqual("hatchet", tables.WorkerOf(BuildingType.Woodcutter)!.Tool.Name, "the hatchet");
        Assert.AreEqual(4096, tables.BlowStep(BuildingType.Woodcutter, late: false), "32768 over eight blows");
        Assert.AreEqual(12, tables.StartStock[0][Good.Plank], "the plank of the first start stock level");
        Assert.AreEqual(58982, tables.Get<PigFarmRates>(new PigFarmer()).Growth[0], "90 percent of the 16-bit draw");
    }

    [TestMethod]
    public void TheCountsOfEveryGoodAgreeWithItsHandoverCounter()
    {
        var tables = Checked();

        foreach (var entry in tables.Catalog.Goods)
        {
            var good = new Good { Name = entry.Name };

            Assert.AreEqual(entry.HandoverCounter, tables.FillCounterOf(good), $"the counts of {entry.Name}");
        }
    }

    // The handover counter and resource-1 counting the basic set plays with, as the file states them; the values are the ones the
    // domain derived from the good's number before the file stated them.
    [TestMethod]
    public void TheFileStatesTheHandoverCounterAndResource1CountingOfEveryGood()
    {
        var tables = Checked();
        var low = new[] { "fish", "pig", "meat", "grain", "flour", "bread", "plank", "coal" };

        Assert.AreEqual(26, tables.Catalog.Goods.Length);
        foreach (var entry in tables.Catalog.Goods)
        {
            var good = new Good { Name = entry.Name };

            Assert.AreEqual(
                low.Contains(entry.Name) ? FillCounter.Low : FillCounter.High,
                tables.HandoverCounterOf(good),
                $"the handover of {entry.Name}"
            );
            Assert.AreEqual(
                entry.Name is "gold-ore" or "gold",
                tables.CountsAgainstResource1(good),
                $"resource 1 counting of {entry.Name}"
            );
        }
    }

    [TestMethod]
    public void TheCatalogOfTheFilesHoldsGoodsWithNoOriginalCodeInOrdinalOrderOfTheirNames()
    {
        var names = Checked().Catalog.Goods.Select(entry => entry.Name).ToArray();

        CollectionAssert.AreEqual(names.Order(StringComparer.Ordinal).ToArray(), names);
        Assert.IsTrue(Checked().Catalog.Goods.All(entry => entry.OriginalCode is null));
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
            Assert.AreEqual(
                AnyGenericGet().Count(text),
                JobDataRead().Count(text),
                $"{file} reads job data in a form the scan does not resolve: write Get<Data>(new Job())"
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

        Assert.IsNotEmpty(reads, "no read of a job's data found: the scan is broken");
        foreach (var (data, job) in reads)
        {
            var dataType = types.Single(type => type.Name == data);
            var jobInstance = Activator.CreateInstance(types.Single(type => type.Name == job));
            try
            {
                Assert.IsNotNull(get.MakeGenericMethod(dataType).Invoke(tables, [jobInstance]));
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

        Assert.StartsWith($"{World}: line ", message);
        Assert.Contains("not valid JSONC", message);
    }

    [TestMethod]
    public void AMissingFileIsRefusedWithItsNameAndTheRootKey()
    {
        using var folder = new RuleFolder();
        File.Delete(Path.Combine(folder.Root, Jobs));

        Assert.StartsWith($"{Jobs}: $: missing", folder.Refusal());
    }

    [TestMethod]
    public void AFrameKeyThatIsNotInCanonicalSpellingIsRefused()
    {
        Refuses(World, "\"81\": -1,", "\"081\": -1,", "frameRows.frames.081", "not a frame number");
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

        Assert.IsEmpty(lacking, $"value lines without a reason: {string.Join(", ", lacking)}");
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
