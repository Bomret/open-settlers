using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Domain.Testing;

/// <summary>
/// Content catalogs of made-up facts for the tests that build <see cref="RuleTables"/>: 26 goods by stable name, each with the code its
/// position gives it. No fact restates the program's tables: a test gives the ranks, the requests, and the counters it needs, and the
/// defaults are the ones a test can do without.
/// </summary>
public static class TestCatalog
{
    // The most knights the window offers against a castle (0x443ec4).
    const int CastleOffer = 20;

    /// <summary>The length of an array of a fact by code: the codes 0 to 31, as the made-up class and kind tables hold them.</summary>
    public const int Slots = 32;

    // The building types of the made-up catalogs with the code each has there: the original's positions, so that an exporter writes what
    // it wrote before building types were entries. Declared before the catalogs that read it.
    static readonly (int Code, BuildingType Type)[] BuildingCodes =
    [
        (0x18, BuildingType.Castle),
        (2, BuildingType.Woodcutter),
        (4, BuildingType.Stonecutter),
        (9, BuildingType.Forester),
        (0x11, BuildingType.Sawmill),
        (1, BuildingType.Fisher),
        (0xc, BuildingType.Farm),
        (0xd, BuildingType.Butcher),
        (0xe, BuildingType.PigFarm),
        (0xf, BuildingType.Mill),
        (0x10, BuildingType.Baker),
        (0xa, BuildingType.Storehouse),
        (0xb, BuildingType.GuardHut),
        (0x15, BuildingType.Watchtower),
        (0x16, BuildingType.LargeCastle),
        (5, BuildingType.GraniteMine),
        (6, BuildingType.CoalMine),
        (7, BuildingType.IronMine),
        (8, BuildingType.GoldMine),
        (0x12, BuildingType.IronSmelter),
        (0x17, BuildingType.GoldSmelter),
        (0x13, BuildingType.Toolmaker),
        (3, BuildingType.BoatBuilder),
        (0x14, BuildingType.Weaponsmith),
    ];

    /// <summary>The names of the goods in the order of their codes, 1 to 26.</summary>
    public static readonly string[] Names =
    [
        "fish",
        "pig",
        "meat",
        "grain",
        "flour",
        "bread",
        "log",
        "plank",
        "boat",
        "stone",
        "iron-ore",
        "iron",
        "coal",
        "gold-ore",
        "gold",
        "shovel",
        "hammer",
        "fishing-rod",
        "butcher-knife",
        "scythe",
        "hatchet",
        "saw",
        "pickaxe",
        "pliers",
        "sword",
        "shield",
    ];

    /// <summary>The good of <see cref="Names"/> at the 1-based position <paramref name="code"/>; no good for any other number.</summary>
    public static Good GoodOf(int code) =>
        code >= 1 && code <= Names.Length ? new Good { Name = Names[code - 1] } : Good.None;

    /// <summary>The 1-based position of the good in <see cref="Names"/>, 0 for no good: the code the made-up catalogs give it.</summary>
    public static int CodeOf(Good good) => Array.IndexOf(Names, good.Name) + 1;

    /// <summary>
    /// A catalog of the 26 goods. <paramref name="ranks"/> gives the rank of each good by index good - 1 (the good's own code where
    /// null), and a good whose rank is 0 has no entry at all. <paramref name="classes"/> gives each good's request by its code (storage
    /// at once where null), and <paramref name="kinds"/> the counter of each good by its code: 0 low, 1 high, anything else none (low
    /// where null). The handover counts in the high byte for the log and the goods 9 on but coal, and goods 14 and 15 count against
    /// resource 1: made-up facts of the tests that deliver goods, chosen to read like a play.
    /// </summary>
    public static ContentCatalog Of(
        byte[]? ranks = null,
        GoodClass?[]? classes = null,
        byte[]? kinds = null,
        IEnumerable<BuildingEntry>? buildings = null
    ) =>
        new(
            Enumerable
                .Range(1, Names.Length)
                .Where(code => ranks is null || ranks[code - 1] != 0)
                .Select(code =>
                    Entry(
                        code,
                        ranks is null ? code : ranks[code - 1],
                        classes is not null && code < classes.Length ? classes[code] : null,
                        kinds is not null && code < kinds.Length ? kinds[code] : (byte)0
                    )
                ),
            buildings ?? Buildings(),
            Jobs()
        );

    /// <summary>The catalog of <see cref="Of"/> with its defaults: what an exporter reads a made-up game's goods from.</summary>
    public static readonly ContentCatalog Default = Of();

    /// <summary>
    /// The 26 goods with the facts a game read for a good its tables did not know before every good was an entry: storage at once, the
    /// low fill byte for the way and the handover, and no count against resource 1. The made-up tables of the emulated and golden
    /// scenarios (<see cref="MadeProgram.Made()"/>, <see cref="MadeProgram.MadeTables"/>) play on it, so their digests stay.
    /// </summary>
    public static ContentCatalog StandIn(IEnumerable<BuildingEntry>? buildings = null) =>
        new(
            Of()
                .Goods.Select(entry =>
                    entry with
                    {
                        HandoverCounter = FillCounter.Low,
                        CountsAgainstResource1 = false,
                    }
                ),
            buildings ?? Buildings(),
            Jobs()
        );

    /// <summary>
    /// The catalog with one building type more, as a content set adds one: the facts of <paramref name="like"/> under the name
    /// <paramref name="name"/>, with no original code and the tie rank after every other type's.
    /// </summary>
    public static ContentCatalog WithAdded(ContentCatalog catalog, BuildingType like, string name) =>
        new(
            catalog.Goods,
            [
                .. catalog.Buildings,
                catalog.Require(like) with
                {
                    Name = name,
                    NameEvidence = null,
                    OriginalCode = null,
                    TieRank = catalog.Buildings.Max(entry => entry.TieRank) + 1,
                },
            ],
            catalog.Jobs
        );

    /// <summary>
    /// The stand-in catalog of the tests that walk through doors: every door speeds 8, standing and constructing, as the made-up door
    /// tables did. The tables give <c>noBuildingDoor: 8</c> beside it, for the door of a place with no building.
    /// </summary>
    public static ContentCatalog WithDoors(WorkerRequest?[]? workers = null) =>
        StandIn(Buildings(door: 8, workers: workers));

    /// <summary>The length of an array of a fact by building code: the codes 0 to 0x17, as the made-up size and needs tables held them.</summary>
    public const int BuildingSlots = 24;

    /// <summary>The code the made-up catalogs give the building type: an index into an array of a fact by code.</summary>
    public static int CodeOf(BuildingType type) => BuildingCodes.Single(entry => entry.Type == type).Code;

    /// <summary>The building type of the made-up catalogs with this code.</summary>
    public static BuildingType BuildingOf(int code) => BuildingCodes.Single(entry => entry.Code == code).Type;

    // What each mine digs, as the original's tables have it (the digging bytes 4 to 1 for the types 5 to 8, 0x43dc83, and the goods 10, 13, 11,
    // and 14 they bring out, 0x434941).
    static MineDigging? DigOf(BuildingType type) =>
        type == BuildingType.GraniteMine ? new MineDigging { Deposit = 4, Yields = GoodOf(10) }
        : type == BuildingType.CoalMine ? new MineDigging { Deposit = 3, Yields = GoodOf(13) }
        : type == BuildingType.IronMine ? new MineDigging { Deposit = 2, Yields = GoodOf(11) }
        : type == BuildingType.GoldMine ? new MineDigging { Deposit = 1, Yields = GoodOf(14) }
        : null;

    /// <summary>
    /// The 23 building types with made-up facts, each given as an array by code (<see cref="BuildingSlots"/> long) where a test needs
    /// its own: <paramref name="sizes"/> (small for every type where null; 0 is a mine, a value other than 0, 1, or 2 none), <paramref name="needs"/>
    /// (planks then stones for each code), <paramref name="workers"/> (none where null), <paramref name="order"/> (the order word of
    /// materials, a set bit a stone), and <paramref name="blows"/> (two steps for each code). Every door speeds
    /// <paramref name="door"/>, standing and constructing. The sawmill, the large castle, and the storehouse take the second figure and the castle and the
    /// storehouse are storages, as the original has them.
    /// </summary>
    public static IEnumerable<BuildingEntry> Buildings(
        byte door = 0,
        byte[]? sizes = null,
        byte[]? needs = null,
        WorkerRequest?[]? workers = null,
        ushort[]? order = null,
        ushort[]? blows = null
    ) =>
        BuildingCodes.Select(entry =>
        {
            var tabled = entry.Code < BuildingSlots;
            var size = tabled && sizes is not null ? sizes[entry.Code] : (byte)(tabled ? 1 : 0);

            return new BuildingEntry
            {
                Name = entry.Type.Name,
                OriginalCode = entry.Code,
                TieRank = entry.Code,
                Size = tabled && size is 0 or 1 or 2 ? (BuildingSize)size : BuildingSize.None,
                Needs =
                    tabled && needs is not null
                        ? new BuildingNeeds { Planks = needs[2 * entry.Code], Stones = needs[2 * entry.Code + 1] }
                        : new BuildingNeeds { Planks = 0, Stones = 0 },
                StandingDoor = door,
                ConstructingDoor = door,
                Worker = tabled && workers is not null ? workers[entry.Code] : null,
                Stones =
                    tabled && order is not null
                        ? [.. Enumerable.Range(0, 16).Select(turn => (order[entry.Code] >> turn & 1) != 0)]
                        : [],
                EarlyBlowStep = tabled && blows is not null ? blows[2 * entry.Code] : (ushort)0,
                LateBlowStep = tabled && blows is not null ? blows[2 * entry.Code + 1] : (ushort)0,
                SecondFigure =
                    entry.Type == BuildingType.Sawmill
                    || entry.Type == BuildingType.Storehouse
                    || entry.Type == BuildingType.LargeCastle
                    || entry.Type == BuildingType.Toolmaker,
                IsStorage = entry.Type == BuildingType.Castle || entry.Type == BuildingType.Storehouse,
                KnightRoom = RoomOf(entry.Type),
                GoldRoom = GoldRoomOf(entry.Type),
                Weight = WeightOf(entry.Code),
                Attack =
                    entry.Type == BuildingType.Castle ? new AttackRule { Reach = 32, Offer = CastleOffer }
                    : RoomOf(entry.Type) is var room and > 0 ? new AttackRule { Reach = 32, Offer = room }
                    : null,
                OccupationRoom = RoomTableOf(entry.Type),
                Claim = ClaimOf(entry.Type),
                Digs = DigOf(entry.Type),
            };
        });

    // Made-up room and claim of the military types and the castle, which no test restates from the program: the castle and the large
    // castle hold the node and its neighbors outright and weigh 9 less 1 for each step out to 8, the watchtower and the guard hut reach
    // 7 and 6 steps with lighter weights.
    static System.Collections.Immutable.ImmutableArray<int> RoomTableOf(BuildingType type) =>
        type == BuildingType.GuardHut ? [1, 1, 2, 2, 3]
        : type == BuildingType.Watchtower ? [1, 2, 3, 4, 6]
        : type == BuildingType.LargeCastle ? [1, 3, 6, 9, 12]
        : [];

    // The weight of each building type, the table at 0x41e615 (docs/rules/computer-executor.md, "The weight counter"), by original code.
    static int WeightOf(int code) =>
        code < HistoryEditionBuildingWeights.ByCode.Length ? HistoryEditionBuildingWeights.ByCode[code] : 0;

    // The gold the military types hold, the values of the original's handlers (docs/rules/military-gold.md).
    static int GoldRoomOf(BuildingType type) =>
        type == BuildingType.GuardHut ? 2
        : type == BuildingType.Watchtower ? 4
        : type == BuildingType.LargeCastle ? 8
        : 0;

    static int RoomOf(BuildingType type) =>
        type == BuildingType.GuardHut ? 3
        : type == BuildingType.Watchtower ? 6
        : type == BuildingType.LargeCastle ? 12
        : 0;

    static TerritoryClaim? ClaimOf(BuildingType type) =>
        type == BuildingType.Castle || type == BuildingType.LargeCastle ? Claim(8, 9)
        : type == BuildingType.Watchtower ? Claim(7, 6)
        : type == BuildingType.GuardHut ? Claim(6, 3)
        : null;

    static TerritoryClaim Claim(int radius, int top) =>
        new()
        {
            Weights =
            [
                TerritoryClaim.Full,
                TerritoryClaim.Full,
                .. Enumerable.Range(2, radius - 1).Select(distance => Math.Max(1, top * (radius + 1 - distance) / 2)),
            ],
        };

    /// <summary>
    /// The jobs of the engine as catalog entries, each with the number of its type as its original code, as the History Edition has them:
    /// what an exporter reads a made-up game's jobs from. <paramref name="codes"/> false gives entries with no code, as a set of its own has.
    /// </summary>
    public static IEnumerable<JobEntry> Jobs(bool codes = true) =>
        Job.Ported.Select(job => new JobEntry
        {
            Name = job.Name,
            NameEvidence = codes ? job.NameEvidence : null,
            OriginalCode = codes ? job.OriginalCode : null,
        });

    /// <summary>A good that only a made-up catalog data entry gives: it has no original code.</summary>
    public static readonly Good AiToken = new() { Name = "ai-token" };

    /// <summary>The 26 goods and <see cref="AiToken"/>, which has no original code.</summary>
    public static ContentCatalog WithAiToken(byte door = 0) =>
        new(
            [
                .. Of().Goods,
                new GoodEntry
                {
                    Name = AiToken.Name,
                    Counter = FillCounter.Low,
                    HandoverCounter = FillCounter.Low,
                    CountsAgainstResource1 = false,
                    TransportRank = 100,
                    PushOutResidue = 0,
                },
            ],
            Buildings(door),
            Jobs()
        );

    /// <summary>One good of <see cref="Names"/> with its code and the given facts.</summary>
    public static GoodEntry Entry(int code, int rank, GoodClass? request = null, byte kind = 0) =>
        new()
        {
            Name = Names[code - 1],
            OriginalCode = code,
            Request = request,
            Counter = KindCounter(kind),
            HandoverCounter = code == 7 || (code >= 9 && code != 13) ? FillCounter.High : FillCounter.Low,
            CountsAgainstResource1 = code is 14 or 15,
            TransportRank = rank,
            EvacuationRank = rank,
            PushOutResidue = 0,
        };

    static FillCounter KindCounter(byte kind) =>
        kind switch
        {
            0 => FillCounter.Low,
            1 => FillCounter.High,
            _ => FillCounter.None,
        };
}
