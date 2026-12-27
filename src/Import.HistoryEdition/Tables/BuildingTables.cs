using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Import.HistoryEdition.Tables;

/// <summary>
/// The original's building types as the History Edition importer knows them (ADR 0020, INV-0008): the 24 types with their codes, the
/// stable names Open Settlers gives them with the evidence for each name (INV-0006), and the name-to-code map. The program's tables give
/// each type its size, needs, doors, worker, materials, and blows (<see cref="ProgramTablesImporter"/>); the two rules the program
/// holds as comparisons of the type's code, not as a table, are stated here, so that no code reaches the domain.
/// </summary>
static class BuildingTables
{
    /// <summary>The number of building types of the original that the catalog holds.</summary>
    public const int Count = 24;

    /// <summary>
    /// The number of types the size, needs, order, and blow tables cover: the types 0 to 0x17 (the tables at <c>0x42d307</c>,
    /// <c>0x449f18</c>, <c>0x43f0ba</c>, and <c>0x43f0fa</c> hold no entry of the castle, type 0x18).
    /// </summary>
    public const int TableTypes = 24;

    /// <summary>The number of door speeds the table at <c>0x43c92b</c> covers: each type twice, the second time with the constructing bit.</summary>
    public const int DoorSlots = 64;

    /// <summary>The bit the door table's index and the building table's type byte add while a building is built.</summary>
    public const int ConstructingBit = 0x20;

    /// <summary>
    /// The types whose builder takes the second figure: the mask tests the type's bit (<c>0x43ceb4</c> in <c>Builder_Start</c>,
    /// <c>docs/rules/construction.md</c>). The bit of the toolmaker, the type 0x13, is among them.
    /// </summary>
    const int SecondFigureMask = 0x4a0400;

    const int CastleCode = 0x18;
    const int StorehouseCode = 0xa;

    /// <summary>One building type of the original: its code, its stable name, and the evidence for the name.</summary>
    internal readonly struct Known(int code, string name, string evidence)
    {
        /// <summary>The type's code.</summary>
        public int Code { get; } = code;

        /// <summary>The type's stable name.</summary>
        public string Name { get; } = name;

        /// <summary>The evidence for the name (INV-0006).</summary>
        public string Evidence { get; } = evidence;
    }

    /// <summary>The building types of the original.</summary>
    public static IReadOnlyList<Known> All { get; } =
    [
        new(
            CastleCode,
            "castle",
            "the type 0x18 of the building table: its type byte holds 0xe0 while the castle is built and 0x60 when it stands, and the door table reads it at 0x18 and 0x38 (0x43c92b); docs/rules/build-sites.md"
        ),
        new(
            2,
            "woodcutter-hut",
            "handler 0x42d945 asks for the job of the woodcutter, whose work cuts trees (docs/rules/woodcutting.md); sprite object 0xa8 (0x44e63b); size and needs 0x42d307, 0x449f18"
        ),
        new(
            4,
            "stonecutter-hut",
            "handler 0x42d987 asks for job 7 (tool stock word 0x2e, good 23), whose work puts the stone (good 10) on the flag (0x438182); size and needs 0x42d307, 0x449f18; docs/rules/build-sites.md, docs/rules/stonecutting.md"
        ),
        new(
            9,
            "forester-hut",
            "handler 0x42d9c9 asks for job 8 (no tool), whose work plants the saplings 0x67 and 0x68 (0x4389bf); size and needs 0x42d307, 0x449f18; docs/rules/build-sites.md, docs/rules/forestry.md"
        ),
        new(
            0x11,
            "sawmill",
            "handler 0x42da0b asks for job 6 (tool stock word 0x2c, good 22), whose work turns the logs it takes in into planks (good 8, 0x43c6aa); large, needs 3 planks and 2 stones (0x42d307, 0x449f18); docs/rules/build-sites.md, docs/rules/sawmilling.md"
        ),
        new(
            1,
            "fisher-hut",
            "handler 0x42e0b8 asks for job 11 (tool stock word 0x24, good 18), whose walk ends by the water with the put of fish (good 1, 0x43837f); small, needs 2 planks (0x42d307, 0x449f18); docs/rules/food-buildings.md"
        ),
        new(
            0xc,
            "farm",
            "handler 0x42e25e asks for job 14 (tool stock word 0x28, good 20), whose walk ends with the put of grain (good 4, 0x43847d); large, needs 4 planks and 1 stone (0x42d307, 0x449f18); docs/rules/food-buildings.md"
        ),
        new(
            0xd,
            "butcher",
            "handler 0x42e1b3 asks for job 13 (tool stock word 0x26, good 19, the butcher's knife of the install's manual), whose start asks for a pig (class 3, 0x43d249) and whose work puts meat (good 3, 0x4333a5); large, needs 2 planks and 1 stone (0x42d307, 0x449f18); docs/rules/food-buildings.md"
        ),
        new(
            0xe,
            "pig-farm",
            "handler 0x42e0fa asks for job 12 (no tool), whose start asks for grain (class 4, 0x43d1e1) and whose work puts a pig (good 2, 0x433577); large with the scaffold, size, needs, and order of the farm (0x42d307, 0x449f18, 0x44fcfe); docs/rules/food-buildings.md"
        ),
        new(
            0xf,
            "mill",
            "handler 0x42e2a0 asks for job 15 (no tool), whose start asks for grain (class 4, 0x43d3b0) and whose work puts flour (good 5, 0x433a1e); small, needs 3 planks and 1 stone (0x42d307, 0x449f18), drawn as a windmill (object 188, 0x44fd16); docs/rules/food-buildings.md"
        ),
        new(
            0x10,
            "baker",
            "handler 0x42e37e asks for job 16 (no tool), whose start asks for flour (class 5, 0x43d44c) and whose work puts bread (good 6, 0x43384f); large, needs 2 planks and 1 stone (0x42d307, 0x449f18); docs/rules/food-buildings.md"
        ),
        new(
            0xb,
            "guard-hut",
            "the manual's guard hut (PDF pages 40, 41, 53: 3 knights, none in the mountains); small, needs 1 plank and 1 stone (0x42d307, 0x449f18); the handler 0x42ef4c asks for no worker and holds a room of 3; docs/rules/military-buildings.md"
        ),
        new(
            0x15,
            "watchtower",
            "the manual's watch tower (PDF pages 40, 41: 6 knights); large, needs 2 planks and 3 stones (0x42d307, 0x449f18); the handler 0x42efd0 asks for no worker and holds a room of 6; docs/rules/military-buildings.md"
        ),
        new(
            0x16,
            "large-castle",
            "the manual's castle (PDF pages 40, 41: 12 knights), which is not the first castle, the type 0x18; large, needs 5 planks and 5 stones (0x42d307, 0x449f18); the handler 0x42f054 asks for no worker and holds a room of 12; docs/rules/military-buildings.md"
        ),
        new(
            5,
            "granite-mine",
            "handler 0x42dab6 asks for job 9 with the tool of the stock word 0x2e (good 23), as the handlers of the types 6 to 8 do; a mine (size 0 of 0x42d307), needs 4 planks and 1 stone (0x449f18), drawn with the finished object 163 (0x44fd16) and the scaffold object 185 (0x44fcfe); the order granite, coal, iron, gold follows the survey's leads and the manual's list (PDF page 50), the order is confirmed by the miner's digging bytes (0x43dc83, 0x434941) and the names stay inferred; docs/rules/mining-buildings.md"
        ),
        new(
            6,
            "coal-mine",
            "handler 0x42db94 asks for job 9 with the tool of the stock word 0x2e (good 23); a mine, needs 5 planks (0x42d307, 0x449f18), finished object 164, scaffold object 185; the second mine type, its name inferred in the order of the granite mine's (handler 0x42db94); docs/rules/mining-buildings.md"
        ),
        new(
            7,
            "iron-mine",
            "handler 0x42dc72 asks for job 9 with the tool of the stock word 0x2e (good 23); a mine, needs 5 planks (0x42d307, 0x449f18), finished object 165, scaffold object 185; the third mine type, its name inferred in the order of the granite mine's (handler 0x42dc72); docs/rules/mining-buildings.md"
        ),
        new(
            8,
            "gold-mine",
            "handler 0x42dd50 asks for job 9 with the tool of the stock word 0x2e (good 23); a mine, needs 5 planks (0x42d307, 0x449f18), finished object 166, scaffold object 185; the fourth mine type, its name inferred in the order of the granite mine's (handler 0x42dd50); docs/rules/mining-buildings.md"
        ),
        new(
            0x12,
            "iron-smelter",
            "handler 0x42de2e asks for job 10 with no tool, and the start of job 10 (0x43d035) writes the request classes of the building's flag; large, needs 3 planks and 2 stones (0x42d307, 0x449f18), finished object 161, scaffold object 182; the manual's iron foundry (PDF page 50); docs/rules/mining-buildings.md"
        ),
        new(
            0x17,
            "gold-smelter",
            "handler 0x42df73 asks for job 10 with no tool, as the handler of the type 0x12 does; large, needs 4 planks and 1 stone (0x42d307, 0x449f18), finished object 159, scaffold object 180; the manual's gold foundry (PDF page 50); docs/rules/mining-buildings.md"
        ),
        new(
            0x13,
            "toolmaker",
            "handler 0x42e522 asks for job 0x12 with the tools of the stock words 0x22 and 0x2c (goods 17 and 22, the hammer and the saw of the manual's iron worker, PDF page 58); large, needs 3 planks and 3 stones (0x42d307, 0x449f18), finished object 153, scaffold object 176, and its builder takes the second figure (the mask at 0x43ceb4); the manual's tool maker (PDF page 65); docs/rules/mining-buildings.md"
        ),
        new(
            0x14,
            "weaponsmith",
            "handler 0x42e68c asks for job 0x13 with the tools of the stock words 0x22 and 0x30 (goods 17 and 24, the hammer and the pliers of the manual's blacksmith, PDF page 58); large, needs 2 planks and 1 stone (0x42d307, 0x449f18), finished object 157, scaffold object 184; the manual's blacksmith who makes the weapons (PDF page 52); docs/rules/mining-buildings.md"
        ),
        new(
            3,
            "boat-builder",
            "handler 0x42e429 asks for job 0x11 with the tool of the stock word 0x22 (good 17, the hammer); small, needs 3 planks and no stone (0x42d307, 0x449f18), finished object 174 (0x44fd16), scaffold object 186 (0x44fcfe); the manual's boat builder (PDF page 56), an inferred name; docs/rules/boat-builder.md"
        ),
        new(
            StorehouseCode,
            "storehouse",
            "the storage types of the removal rules: the castle and the type 0xa; docs/rules/removal.md"
        ),
    ];

    /// <summary>The code of each stable name.</summary>
    public static IReadOnlyDictionary<string, int> CodeOfName { get; } =
        All.ToDictionary(type => type.Name, type => type.Code);

    /// <summary>The code of the building type <paramref name="type"/>; throws for a type the original lacks.</summary>
    public static int CodeOf(BuildingType type) => CodeOfName[type.Name];

    /// <summary>Whether the builder of a site of the type with this code takes the second figure (the mask <c>0x4a0400</c>, <c>0x43ceb4</c>).</summary>
    public static bool TakesSecondFigure(int code) => (SecondFigureMask >> code & 1) != 0;

    /// <summary>Whether the type with this code is a storage: the castle and the storehouse (<c>docs/rules/removal.md</c>).</summary>
    public static bool IsStorage(int code) => code is CastleCode or StorehouseCode;

    /// <summary>Whether the size, needs, order, and blow tables hold an entry of the type with this code.</summary>
    public static bool HasTableEntry(int code) => code < TableTypes;
}
