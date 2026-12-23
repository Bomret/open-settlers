using System.Collections.Immutable;

namespace OpenSettlers.Domain.Buildings;

/// <summary>
/// One building type of the <see cref="ContentCatalog"/> (ADR 0020): its stable name, its original code where it has one, and the facts
/// the rules read about it. A content set's source builds the entry; the rules read its facts through <see cref="RuleTables"/>.
/// </summary>
public sealed record BuildingEntry
{
    /// <summary>
    /// The stable name, the entry's identity: lowercase letters, digits, and hyphens (<c>woodcutter-hut</c>). The catalog orders its
    /// building types by it, and a layout names a building by it.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>The evidence for the name where the name stands for a type of the original (INV-0006); null for an entry of a set's own.</summary>
    public string? NameEvidence { get; init; }

    /// <summary>The number the original gives the type; null for an entry the original lacks. A source of the original's data sets it, the exporters read it, and the readout reads whether the entry has one.</summary>
    public int? OriginalCode { get; init; }

    /// <summary>
    /// The rank that breaks a tie between two building types, the lower first: two commands of one tick that differ only in the type they
    /// place come in its order. No other type of the catalog holds it. A source of the original's data gives a type its original code, the
    /// order of the original; a set of its own states it in its data.
    /// </summary>
    public required int TieRank { get; init; }

    /// <summary>How much room the type takes (the size table at <c>0x42d307</c>).</summary>
    public required BuildingSize Size { get; init; }

    /// <summary>The planks and stones a site of the type needs (<c>0x449f18</c>).</summary>
    public required BuildingNeeds Needs { get; init; }

    /// <summary>The speed of the door of the finished building, in 32nds of a step time (<c>0x43c92b</c>).</summary>
    public required byte StandingDoor { get; init; }

    /// <summary>The speed of the door of the site while the building is built, in 32nds of a step time (<c>0x43c92b</c>).</summary>
    public required byte ConstructingDoor { get; init; }

    /// <summary>What the finished building asks for as its worker (<c>0x42cd1d</c>); null for a type that asks for none.</summary>
    public WorkerRequest? Worker { get; init; }

    /// <summary>
    /// What the type digs (<c>docs/rules/mining.md</c>): the deposit its miner takes down and the good he brings out; null for a type that
    /// is no mine. A source of the original's data reads it from the program's tables (<c>0x43dc83</c>, <c>0x434941</c>); a set of its own
    /// states it in its data.
    /// </summary>
    public MineDigging? Digs { get; init; }

    /// <summary>
    /// What the type converts (ADR 0022): the goods its converter worker takes from the building's fill, the good he lays on its flag, and
    /// the stretches of the work; null for a type that is no converter of this kind. A type with a recipe has the converter worker as its
    /// worker and a converter worker works in no other type: the catalog refuses both mismatches. A set of its own states it in its data.
    /// </summary>
    public Recipe? Recipe { get; init; }

    /// <summary>The materials the builder takes in turn, true for a stone and false for a plank (<c>0x43f0ba</c>); a turn past the list takes a plank.</summary>
    public ImmutableArray<bool> Stones { get; init; } = [];

    /// <summary>What a blow of the builder adds to the progress word before the word reaches <c>0x8000</c> (<c>0x43f0fa</c>).</summary>
    public required ushort EarlyBlowStep { get; init; }

    /// <summary>What a blow of the builder adds to the progress word from <c>0x8000</c> on (<c>0x43f0fa</c>).</summary>
    public required ushort LateBlowStep { get; init; }

    /// <summary>Whether the site's builder takes a second figure (<c>0x43ceb4</c>).</summary>
    public required bool SecondFigure { get; init; }

    /// <summary>
    /// How many knights the building holds: 0 for a type that is no military building (CONTEXT.md, "Military building"). A source of the
    /// original's data reads it from the handler's table (<c>docs/rules/military-buildings.md</c>); a set of its own states it in its data.
    /// </summary>
    public int KnightRoom { get; init; }

    /// <summary>
    /// The room table: the knights the building asks for at each occupation step 0 to 4, each 1 to <see cref="KnightRoom"/> (the first
    /// five bytes of the handler's table, <c>docs/rules/military-buildings.md</c>, "The room for knights"); empty for a type that is no
    /// military building. The player's occupation setting picks the step (<see cref="MilitarySettings.OccupationOf"/>).
    /// </summary>
    public ImmutableArray<int> OccupationRoom { get; init; } = [];

    /// <summary>
    /// How much gold the building holds, 1 to 15: the military building asks for gold until the gold inside and on the way reach it, and its
    /// gold is counted in the player's morale (<c>docs/rules/military-gold.md</c>). 0 for a type that is no military building. A source of
    /// the original's data reads it from the handler (the immediate its handler loads after the room table, <c>0x42efb7</c>, <c>0x42f03b</c>,
    /// and <c>0x42f0bf</c>); a set of its own states it in its data.
    /// </summary>
    public int GoldRoom { get; init; }

    /// <summary>
    /// The weight the type adds to its player's weight counter once built and takes off when it is removed (<c>docs/rules/computer-executor.md</c>,
    /// "The weight counter"); 0 for a type with none. A source of the original's data reads the table from the program; a set of its own states it
    /// in its data.
    /// </summary>
    public int Weight { get; init; }

    /// <summary>
    /// What the type is as the target of an attack (<see cref="AttackRule"/>, <c>docs/rules/military-attack.md</c>); null for a type no
    /// attack aims at. A source of the original's data reads it from the program; a set of its own states it in its data and states none
    /// for a type that is no military building.
    /// </summary>
    public AttackRule? Attack { get; init; }

    /// <summary>The knights the building asks for at the occupation step; 0 for a type that is no military building.</summary>
    public int KnightsWantedAt(int step) => OccupationRoom.IsDefaultOrEmpty ? 0 : OccupationRoom[step];

    /// <summary>
    /// What the type claims of the territory (<c>docs/rules/territory.md</c>): null for a type that claims none. A military building claims
    /// only while a knight occupies it (<see cref="KnightRoom"/> above 0); a type that holds no knights, the castle, claims from its
    /// placement. A source of the original's data reads the weights from the program; a set of its own states them in its data.
    /// </summary>
    public TerritoryClaim? Claim { get; init; }

    /// <summary>Whether the type is a storage: a finished one counts no good on its way (<c>docs/rules/removal.md</c>).</summary>
    public required bool IsStorage { get; init; }
}
