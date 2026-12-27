using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Domain.Testing;

// Tables of made-up values for the rules of the materials that reach a building site (docs/rules/construction-materials.md): the classes,
// the request words, the order a storage serves in, and the rank the planks start from are chosen so that they differ from the program's
// own and from one another. The program's own values are in ConstructionMaterialsTests and ProgramTablesTests.
public static class ConstructionTables
{
    // The made-up classes: the plank asks class 3 of the first word, the stone class 6 of the second, the log class 2 of the second;
    // every other good goes to storage at once.
    public static readonly GoodClass PlankClass = new() { Class = 3, Word = RequestWord.First };
    public static readonly GoodClass StoneClass = new() { Class = 6, Word = RequestWord.Second };
    public static readonly GoodClass LogClass = new() { Class = 2, Word = RequestWord.Second };

    // The made-up grain class: class 1 of the first word, which the mill's flag asks it in.
    public static readonly GoodClass GrainClass = new() { Class = 1, Word = RequestWord.First };

    // The made-up flour class: class 7 of the first word, which the bakery's flag asks it in.
    public static readonly GoodClass FlourClass = new() { Class = 7, Word = RequestWord.First };

    // The made-up pig class: class 5 of the first word, which the butcher's flag asks it in.
    public static readonly GoodClass PigClass = new() { Class = 5, Word = RequestWord.First };

    // The made-up coal class: class 4 of the first word, which the smelters' flags ask it in; the ores ask in the second word, the iron ore
    // class 0 and the gold ore class 5.
    public static readonly GoodClass CoalClass = new() { Class = 4, Word = RequestWord.First };
    public static readonly GoodClass IronOreClass = new() { Class = 0, Word = RequestWord.Second };
    public static readonly GoodClass GoldOreClass = new() { Class = 5, Word = RequestWord.Second };

    // The made-up iron class: class 3 of the second word, which the weaponsmith's and the toolmaker's flags ask it in (the toolmaker's
    // plank asks in the first word).
    public static readonly GoodClass IronClass = new() { Class = 3, Word = RequestWord.Second };

    public static GoodClass?[] Classes()
    {
        var table = new GoodClass?[TestCatalog.Slots];
        table[TestCatalog.CodeOf(Good.Plank)] = PlankClass;
        table[TestCatalog.CodeOf(Good.Stone)] = StoneClass;
        table[TestCatalog.CodeOf(Good.Log)] = LogClass;
        table[TestCatalog.CodeOf(Good.Grain)] = GrainClass;
        table[TestCatalog.CodeOf(Good.Flour)] = FlourClass;
        table[TestCatalog.CodeOf(Good.Pig)] = PigClass;
        table[TestCatalog.CodeOf(Good.Coal)] = CoalClass;
        table[TestCatalog.CodeOf(Good.IronOre)] = IronOreClass;
        table[TestCatalog.CodeOf(Good.GoldOre)] = GoldOreClass;
        table[TestCatalog.CodeOf(Good.Iron)] = IronClass;

        return table;
    }

    // The made-up order: planks first, then stones (the program's tables hold twelve steps; a storage that holds nothing else
    // serves these two alike).
    public static DistributionStep[] PlanksFirst() =>
        [new() { Class = PlankClass, Goods = [Good.Plank] }, new() { Class = StoneClass, Goods = [Good.Stone] }];

    public static DistributionStep[] StonesFirst() =>
        [new() { Class = StoneClass, Goods = [Good.Stone] }, new() { Class = PlankClass, Goods = [Good.Plank] }];

    // Every draw picks the first table below 0 and 1, so the draw 2 picks PlanksFirst, the draw 0 StonesFirst.
    public static DistributionStep[][] Orders() => [PlanksFirst(), StonesFirst(), PlanksFirst()];

    // The made-up order of a castle that hands out grain too: the order of PlanksFirst with the grain step last.
    public static DistributionStep[][] GrainOrders() =>
        [.. Orders().Select(order => order.Append(new() { Class = GrainClass, Goods = [Good.Grain] }).ToArray())];

    // The made-up order of a castle that hands out flour: the order of PlanksFirst with the flour step last.
    public static DistributionStep[][] FlourOrders() =>
        [.. Orders().Select(order => order.Append(new() { Class = FlourClass, Goods = [Good.Flour] }).ToArray())];

    // The made-up order of a castle that hands out pigs too: the order of PlanksFirst with the pig step last.
    public static DistributionStep[][] PigOrders() =>
        [.. Orders().Select(order => order.Append(new() { Class = PigClass, Goods = [Good.Pig] }).ToArray())];

    // The made-up order of a castle that hands out the smelters' goods: the order of PlanksFirst with the coal, iron ore, and gold ore steps last.
    public static DistributionStep[][] MetalOrders() =>
        [
            .. Orders()
                .Select(order =>
                    order
                        .Append(new() { Class = CoalClass, Goods = [Good.Coal] })
                        .Append(new() { Class = IronOreClass, Goods = [Good.IronOre] })
                        .Append(new() { Class = GoldOreClass, Goods = [Good.GoldOre] })
                        .ToArray()
                ),
        ];

    // The made-up order of a castle that hands out iron too, as the weaponsmith and the toolmaker ask for it: the order of MetalOrders with the iron step last.
    public static DistributionStep[][] WeaponOrders() =>
        [.. MetalOrders().Select(order => order.Append(new() { Class = IronClass, Goods = [Good.Iron] }).ToArray())];

    // The made-up ranks the weaponsmith's requests for coal and for iron start from, which differ from the program's own (0xcc and 0xff).
    public const byte WeaponCoalRankBase = 0x5f;
    public const byte WeaponIronRankBase = 0x2f;

    // The made-up ranks the smelters' requests for coal start from, which differ from the program's own (0x7f and 0xff) and from each other.
    public const byte IronCoalRankBase = 0x7f;
    public const byte GoldCoalRankBase = 0x3f;

    // The made-up ranks the toolmaker's requests for planks and iron start from, which differ from the program's own (0x4c and 0xb3) and from each other.
    public const byte ToolmakerPlanksRankBase = 0x5f;
    public const byte ToolmakerIronRankBase = 0x2f;

    // The made-up rank the mill's request for grain starts from, which differs from the program's own (0x7f).
    public const byte MillRankBase = 0x3f;

    // The made-up facts of the mining types (docs/rules/mining-buildings.md): the four mines are mines, the two smelters, the toolmaker, and the
    // weaponsmith are large. A mine needs two planks, a large one two planks and a stone.
    public static readonly BuildingType[] Mines =
    [
        BuildingType.GraniteMine,
        BuildingType.CoalMine,
        BuildingType.IronMine,
        BuildingType.GoldMine,
    ];

    public static readonly BuildingType[] MiningTypes =
    [
        .. Mines,
        BuildingType.IronSmelter,
        BuildingType.GoldSmelter,
        BuildingType.Toolmaker,
        BuildingType.Weaponsmith,
    ];

    // The made-up tools of the mining workers: the miner's pickaxe, the toolmaker's two tools, and the weaponsmith's two.
    public static readonly Good MinerTool = TestCatalog.GoodOf(21);
    public static readonly Good ToolmakerTool = TestCatalog.GoodOf(22);
    public static readonly Good ToolmakerSecondTool = TestCatalog.GoodOf(23);
    public static readonly Good WeaponsmithTool = TestCatalog.GoodOf(24);
    public static readonly Good WeaponsmithSecondTool = TestCatalog.GoodOf(25);

    // The sizes of the types: the sawmill (0x11), the butcher's shop (0xd), the pig farm, and the storehouse (0xa) are
    // large. The mines are mines, the other mining types are large, and the rest are small.
    public static byte[] Sizes()
    {
        var sizes = Enumerable.Repeat((byte)1, TestCatalog.BuildingSlots).ToArray();
        sizes[TestCatalog.CodeOf(BuildingType.Sawmill)] = 2;
        sizes[TestCatalog.CodeOf(BuildingType.Butcher)] = 2;
        sizes[TestCatalog.CodeOf(BuildingType.PigFarm)] = 2;
        sizes[TestCatalog.CodeOf(BuildingType.Storehouse)] = 2;
        foreach (var type in MiningTypes)
        {
            sizes[TestCatalog.CodeOf(type)] = (byte)(Mines.Contains(type) ? 0 : 2);
        }

        return sizes;
    }

    // The made-up rank the pig farm's request for grain starts from. A request whose rank has bit 0 clear falls to 0 when it serves a good
    // (docs/rules/goods.md), so the made-up base keeps bit 0 set through every shift below 8, as the program's 0xff does.
    public const byte PigRankBase = 0xff;

    // The made-up growth table of the pigs a pig farm holds: no pig grows where none is held, and each pause of the work makes one more
    // where the draw is below 0x8000, which the first word of a draw is half of the time.
    public static PigFarmRates PigRates(ushort draw = 0x8000) =>
        new() { Growth = [0, draw, draw, draw, draw, draw, draw, draw] };

    // The made-up job data of a game with a pig farm: the table above for the pig farmer's job.
    public static (Job Job, object Data)[] PigData(ushort draw = 0x8000) => [(new PigFarmer(), PigRates(draw))];

    // The made-up planks the forester's site needs.
    public const int ForesterPlanks = 2;

    // The made-up needs, a planks byte and a stones byte for each type. The forester needs two planks and the boat
    // builder three. A mining type needs two planks, and a large one also one stone. No other type needs any.
    public static byte[] Needs()
    {
        var needs = new byte[2 * TestCatalog.BuildingSlots];
        needs[2 * TestCatalog.CodeOf(BuildingType.Forester)] = ForesterPlanks;
        needs[2 * TestCatalog.CodeOf(BuildingType.BoatBuilder)] = BoatBuilderPlanks;
        foreach (var type in MiningTypes)
        {
            needs[2 * TestCatalog.CodeOf(type)] = (byte)2;
            needs[2 * TestCatalog.CodeOf(type) + 1] = (byte)(Mines.Contains(type) ? 0 : 1);
        }

        return needs;
    }

    // The made-up planks the boat builder's site needs, and his worker's tool.
    public const int BoatBuilderPlanks = 3;
    public static readonly Good BoatBuilderTool = TestCatalog.GoodOf(16);

    // The made-up tool goods: the forester's worker needs the good 17 from the stock, the builder the good 18.
    public static readonly Good ForesterTool = TestCatalog.GoodOf(17);
    public static readonly Good BuilderTool = TestCatalog.GoodOf(18);

    // The made-up digger's tool: the good 19.
    public static readonly Good DiggerTool = TestCatalog.GoodOf(19);

    // The made-up sawmiller's tool: the good 20.
    public static readonly Good SawTool = TestCatalog.GoodOf(20);

    // The made-up workers of the buildings. The woodcutter, miller, baker, butcher, pig farmer, and smelter workers
    // need no tool. The others need their made-up tools.
    public static WorkerRequest?[] Workers()
    {
        var workers = new WorkerRequest?[TestCatalog.BuildingSlots];
        void Ask(BuildingType type, WorkerRequest request) => workers[TestCatalog.CodeOf(type)] = request;

        Ask(BuildingType.Woodcutter, new WorkerRequest { Job = new Woodcutter(), Tool = Good.None });
        Ask(BuildingType.BoatBuilder, new WorkerRequest { Job = new BoatBuilder(), Tool = BoatBuilderTool });
        Ask(BuildingType.Forester, new WorkerRequest { Job = Job.Of(8), Tool = ForesterTool });
        Ask(BuildingType.Sawmill, new WorkerRequest { Job = new Sawmiller(), Tool = SawTool });
        Ask(BuildingType.Mill, new WorkerRequest { Job = new Miller(), Tool = Good.None });
        Ask(BuildingType.Baker, new WorkerRequest { Job = new Baker(), Tool = Good.None });
        Ask(BuildingType.Butcher, new WorkerRequest { Job = new Butcher(), Tool = Good.None });
        Ask(BuildingType.PigFarm, new WorkerRequest { Job = new PigFarmer(), Tool = Good.None });
        foreach (var mine in Mines)
        {
            Ask(mine, new WorkerRequest { Job = new Miner(), Tool = MinerTool });
        }

        Ask(BuildingType.IronSmelter, new WorkerRequest { Job = new SmelterWorker(), Tool = Good.None });
        Ask(BuildingType.GoldSmelter, new WorkerRequest { Job = new SmelterWorker(), Tool = Good.None });
        Ask(
            BuildingType.Toolmaker,
            new WorkerRequest
            {
                Job = new Toolmaker(),
                Tool = ToolmakerTool,
                SecondTool = ToolmakerSecondTool,
            }
        );
        Ask(
            BuildingType.Weaponsmith,
            new WorkerRequest
            {
                Job = new Weaponsmith(),
                Tool = WeaponsmithTool,
                SecondTool = WeaponsmithSecondTool,
            }
        );

        return workers;
    }

    // The made-up order of materials: every type takes planks only, except that the sawmill takes a stone third.
    public static ushort[] MaterialOrder()
    {
        var order = new ushort[TestCatalog.BuildingSlots];
        order[TestCatalog.CodeOf(BuildingType.Sawmill)] = 0b100;

        return order;
    }

    // The made-up steps of a blow: 0x1000 for the woodcutter and the forester before the progress word's top bit and after it, so
    // that sixteen blows build them; the sawmill's and the storehouse's are 0x800 and 0x556.
    public static ushort[] BlowSteps()
    {
        var steps = new ushort[2 * TestCatalog.BuildingSlots];
        foreach (var type in new[] { BuildingType.Woodcutter, BuildingType.Forester, BuildingType.BoatBuilder })
        {
            steps[2 * TestCatalog.CodeOf(type)] = 0x1000;
            steps[2 * TestCatalog.CodeOf(type) + 1] = 0x1000;
        }

        steps[2 * TestCatalog.CodeOf(BuildingType.Sawmill)] = 0x800;
        steps[2 * TestCatalog.CodeOf(BuildingType.Sawmill) + 1] = 0x556;
        steps[2 * TestCatalog.CodeOf(BuildingType.Storehouse)] = 0x800;
        steps[2 * TestCatalog.CodeOf(BuildingType.Storehouse) + 1] = 0x556;
        foreach (var type in MiningTypes)
        {
            steps[2 * TestCatalog.CodeOf(type)] = (ushort)(Mines.Contains(type) ? 0x1000 : 0x800);
            steps[2 * TestCatalog.CodeOf(type) + 1] = (ushort)(Mines.Contains(type) ? 0x1000 : 0x556);
        }

        return steps;
    }

    public static RuleTables Tables(
        byte plankRankBase = 0xff,
        ushort stepTime = 100,
        byte[]? needs = null,
        ushort[]? materialOrder = null,
        byte[]? sizes = null,
        WorkerRequest?[]? workers = null,
        ushort[]? blowSteps = null,
        DistributionStep[][]? distribution = null,
        byte[]? goodKinds = null,
        IEnumerable<(Job Job, object Data)>? jobData = null,
        byte largeBuildingClass = 0,
        ObjectCounterTable? objectCounters = null,
        byte[]? objectSizes = null
    ) =>
        MadeProgram.MadeTables(
            objectCounters: objectCounters,
            objectSizes: objectSizes,
            stepTime: stepTime,
            workers: workers ?? Workers(),
            builderRequest: new WorkerRequest { Job = new Builder(), Tool = BuilderTool },
            materialOrder: materialOrder ?? MaterialOrder(),
            blowSteps: blowSteps ?? BlowSteps(),
            buildingClass: 4,
            largeBuildingClass: largeBuildingClass,
            // A made-up transport priority for each good (the good's own number): a carrier takes a waiting good only where its
            // priority is above 0.
            transportPriorities: [.. Enumerable.Range(1, TestCatalog.Names.Length).Select(good => (byte)good)],
            buildingSizes: sizes ?? Sizes(),
            buildingNeeds: needs ?? Needs(),
            goodKinds: goodKinds,
            goodClasses: Classes(),
            distribution: distribution ?? Orders(),
            distributionDefaults: new Dictionary<DistributionSetting, ushort>(
                MadeProgram.RankDefaults(plankRankBase, MillRankBase, PigRankBase)
            )
            {
                [DistributionSetting.IronSmelterCoal] = IronCoalRankBase << 8,
                [DistributionSetting.GoldSmelterCoal] = GoldCoalRankBase << 8,
                [DistributionSetting.ToolmakerPlanks] = ToolmakerPlanksRankBase << 8,
                [DistributionSetting.ToolmakerIron] = ToolmakerIronRankBase << 8,
                [DistributionSetting.WeaponsmithCoal] = WeaponCoalRankBase << 8,
                [DistributionSetting.WeaponsmithIron] = WeaponIronRankBase << 8,
            },
            diggerRequest: new WorkerRequest { Job = new Digger(), Tool = DiggerTool },
            geologistRequest: new WorkerRequest { Job = new Geologist(), Tool = BuilderTool },
            jobData: jobData,
            // Made-up carriers a road holds by length class: with none, a busy road would ask for carriers while the castle has any.
            roadCapacities: [1, 2, 2, 3, 3, 4, 4, 4]
        );

    /// <summary>A military building type a content set adds: the guard hut's facts under the name "outpost", with no original code.</summary>
    public static readonly BuildingType Outpost = new() { Name = "outpost" };

    /// <summary><paramref name="tables"/> with <see cref="Outpost"/> added to the catalog.</summary>
    public static RuleTables WithOutpost(RuleTables tables) =>
        tables.WithCatalog(TestCatalog.WithAdded(tables.Catalog, BuildingType.GuardHut, Outpost.Name));
}
