using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Domain;

/// <summary>
/// The tables that the rules read, as typed values: the object classes, the start stock, the step times, and the others below.
/// A content set's source builds them from the data of the set. No source code restates the original's values (INV-0001).
/// A test builds its own tables from made-up values. The rules read the typed accessors (<see cref="ClassOf"/>, <see cref="StepTime"/>,
/// <see cref="DoorSpeed(Building?)"/>, and the others). The raw tables and the <see cref="Figures"/> the map view draws from are
/// read-only values: no member hands out the stored data for change, and the constructor copies the arrays it is given. The tests of a
/// source of the original's data check the raw tables against the original.
/// </summary>
public sealed class RuleTables
{
    /// <summary>The number of object codes, and the size of the class table.</summary>
    public const int ClassCount = 128;

    /// <summary>The number of rows of the start stock table (the levels 0, 10, 20, 30, and 40).</summary>
    public const int StartStockRows = 5;

    /// <summary>
    /// The first index of <see cref="StepTimes"/> the table holds: a step into a node much lower than its start
    /// reads the program bytes before the table, as the original does.
    /// </summary>
    public const int StepTimeFirst = -32;

    /// <summary>The number of words of <see cref="StepTimes"/> (the indices <see cref="StepTimeFirst"/> to 127).</summary>
    public const int StepTimeCount = 160;

    /// <summary>The number of words of the scan window table: one for each map size value, 1 to 8, after a first word no size reads.</summary>
    public const int ScanWindowCount = 9;

    /// <summary>The number of rows of the figure bases (the figure word's high byte, 0 to 0x88).</summary>
    public const int FigureBaseRowCount = 137;

    /// <summary>The number of goods the carried figure table covers, good 0 included.</summary>
    public const int CarriedFigureCount = 27;

    /// <summary>The number of frames the frame row table covers.</summary>
    public const int FrameRowCount = 181;

    /// <summary>The number of phases of the waiting carriers.</summary>
    public const int IdlePhaseCount = 16;

    /// <summary>The number of figure words of the waiting carriers.</summary>
    public const int IdleFigureCount = 128;

    /// <summary>The number of offsets of the waiting carriers.</summary>
    public const int IdleOffsetCount = 128;

    /// <summary>The number of length classes of a road.</summary>
    public const int RoadCapacityCount = 8;

    /// <summary>The number of rows of the free walk's direction choice.</summary>
    public const int WalkRowCount = 24;

    /// <summary>The number of candidates of a row of the free walk's direction choice, and its width in the program.</summary>
    public const int WalkRowSize = 8;

    readonly ImmutableArray<ObjectClass> _classes;
    readonly ImmutableArray<byte> _roadCapacities;
    readonly ImmutableArray<byte> _walkRows;
    readonly ImmutableArray<ushort> _scanWindows;
    readonly ImmutableArray<ImmutableArray<DistributionStep>> _distribution;

    /// <summary>
    /// Creates tables from their contents. The tables of the settlers' walk (<paramref name="stepTimes"/>,
    /// <paramref name="scanWindows"/>) are empty where a test needs none; the walk then reads them as zeros. The facts of the building
    /// types are those of their entries in <paramref name="catalog"/>.
    /// </summary>
    public RuleTables(
        ObjectClass[] classes,
        IReadOnlyDictionary<Good, byte>[] startStock,
        ushort[]? stepTimes = null,
        ushort[]? scanWindows = null,
        short[]? figureBases = null,
        short[]? figureOffsets = null,
        byte[]? walkRows = null,
        short[]? carriedFigures = null,
        byte[]? roadCapacities = null,
        sbyte[]? frameRows = null,
        short[]? idlePhases = null,
        short[]? idleFigures = null,
        sbyte[]? idleOffsets = null,
        DistributionStep[][]? distribution = null,
        IReadOnlyDictionary<DistributionSetting, ushort>? distributionDefaults = null,
        IReadOnlyDictionary<MilitarySetting, int>? militaryDefaults = null,
        IEnumerable<(Job Job, object Data)>? jobData = null,
        ContentCatalog? catalog = null,
        byte noBuildingDoor = 0,
        EnemyScan? enemyScan = null,
        FightBlows? fightBlows = null,
        CharacterTable? characters = null,
        RoadAvoidance? roadAvoidance = null,
        ObjectCounterTable? objectCounters = null,
        AttackChanceTable? attackChances = null
    )
    {
        AttackChances = attackChances;
        Characters = characters;
        RoadAvoidance = roadAvoidance;
        ObjectCounters = objectCounters;
        if (classes.Length != ClassCount || startStock.Length != StartStockRows)
        {
            throw new ArgumentException("A class table holds 128 bytes and a start stock table 5 rows.");
        }

        // Every table is copied, the goods of each distribution step included, so no caller keeps a hand on what the tables hold.
        _classes = [.. classes];
        StartStock = [.. startStock.Select(row => row.ToImmutableDictionary())];
        StepTimes = [.. stepTimes ?? new ushort[StepTimeCount]];
        NoBuildingDoor = noBuildingDoor;
        // stand-in: a table a test does not give scans the stand-in groups.
        EnemyScan = enemyScan ?? EnemyScan.StandIn;
        FightBlows = fightBlows ?? FightBlows.StandIn;
        _scanWindows = [.. scanWindows ?? new ushort[ScanWindowCount]];
        _walkRows = [.. walkRows ?? new byte[WalkRowCount * WalkRowSize]];
        _roadCapacities = [.. roadCapacities ?? new byte[RoadCapacityCount]];
        // A catalog the caller does not give holds no good and no building type, so a rule that meets one stops with an error naming it.
        Catalog = catalog ?? ContentCatalog.Empty;
        Figures = new FigureTables(
            figureBases,
            figureOffsets,
            carriedFigures,
            idlePhases,
            idleFigures,
            idleOffsets,
            frameRows
        );
        // stand-in: a table a test does not give hands no good out.
        _distribution =
        [
            .. (
                distribution
                ??
                [
                    [],
                    [],
                    [],
                ]
            ).Select(order =>
                order.Select(step => step with { Goods = step.Goods.ToImmutableArray() }).ToImmutableArray()
            ),
        ];
        DistributionDefaults = (
            distributionDefaults ?? new Dictionary<DistributionSetting, ushort>()
        ).ToImmutableDictionary();
        // stand-in: a table a test does not give starts a player as the original's setup does, but with no castle defenders.
        MilitaryDefaults = (militaryDefaults ?? BareMilitaryDefaults).ToImmutableDictionary();
        // A job's data is exactly what is given: a job's data that is missing is an error when read (see Get).
        _jobData = [];
        foreach (var (job, data) in jobData ?? [])
        {
            _jobData[(job, data.GetType())] = data;
        }
    }

    readonly Dictionary<(Job, Type), object> _jobData;

    /// <summary>
    /// The data of type <typeparamref name="T"/> that the job <paramref name="job"/> owns: the figure adds of its handler, or the
    /// request a site makes for it. A source of the original's data reads each from the job's tables module. Throws where the tables hold none: a job's
    /// missing data is an error and no default.
    /// </summary>
    public T Get<T>(Job job)
        where T : notnull =>
        _jobData.TryGetValue((job, typeof(T)), out var data)
            ? (T)data
            : throw new InvalidOperationException(
                $"The tables hold no {typeof(T).Name} for the job {job.GetType().Name}."
            );

    /// <summary>Every job's data that <see cref="Get{T}"/> gives, in the order of the jobs' names and of the data's types.</summary>
    public ImmutableArray<(Job Job, object Data)> JobData =>
        [
            .. _jobData
                .OrderBy(entry => entry.Key.Item1.ToString(), StringComparer.Ordinal)
                .ThenBy(entry => entry.Key.Item2.Name, StringComparer.Ordinal)
                .Select(entry => (entry.Key.Item1, entry.Value)),
        ];

    /// <summary>The class of each object code.</summary>
    public ImmutableArray<ObjectClass> Classes => _classes;

    /// <summary>The class of the object <paramref name="mapObject"/>.</summary>
    public ObjectClass ClassOf(MapObject mapObject) => _classes[mapObject.Code];

    /// <summary>The start stock rows, each the count of the goods it names; a good a row does not name counts 0.</summary>
    public ImmutableArray<ImmutableDictionary<Good, byte>> StartStock { get; }

    /// <summary>The figure tables the settlers are drawn from.</summary>
    public FigureTables Figures { get; }

    /// <summary>
    /// The goods and building types of the game, one entry each (ADR 0020): the content set's source builds it, and the accessors below
    /// read the facts of a good or building type from its entry. A good or building type the catalog lacks stops the accessors with an
    /// error that names it.
    /// </summary>
    public ContentCatalog Catalog { get; private set; }

    /// <summary>
    /// The same tables on <paramref name="catalog"/>: a test of the converter worker (ADR 0022) plays the original's tables with the entry of
    /// a converter changed. Every table but the catalog is shared with this one, and neither is changed.
    /// </summary>
    public RuleTables WithCatalog(ContentCatalog catalog)
    {
        var copy = (RuleTables)MemberwiseClone();
        copy.Catalog = catalog;

        return copy;
    }

    /// <summary>
    /// The default transport priority of the good <paramref name="good"/>: the rank of its entry, each rank given once; the carrier's
    /// exchange lines up the good of the highest rank next (<c>docs/rules/goods.md</c>). 0 for no good; a good the catalog lacks is an error.
    /// </summary>
    public int TransportPriority(Good good) => good.IsNone ? 0 : Catalog.Require(good).TransportRank;

    /// <summary>
    /// The evacuation rank of the good (<see cref="GoodEntry.EvacuationRank"/>): the order in which an emptying storage sends its goods out, the
    /// highest first. 0 for no good and for a good that stays; a good the catalog lacks is an error.
    /// </summary>
    public int EvacuationRank(Good good) => good.IsNone ? 0 : Catalog.Require(good).EvacuationRank;

    /// <summary>
    /// The value the next no-storage road choice of the flag's turn starts from after <paramref name="good"/> pushes out a waiting
    /// good (<see cref="GoodEntry.PushOutResidue"/>); a good the catalog lacks is an error.
    /// </summary>
    public int PushOutResidue(Good good) => Catalog.Require(good).PushOutResidue;

    /// <summary>
    /// Which byte of a building's fill a good counts in on its way: the counter of its entry, the one rule for every place that counts
    /// a good on its way (the request search and the storage's hand-out) and counts it back where it is lost (<c>docs/rules/removal.md</c>).
    /// No good counts in the low byte; a good the catalog lacks is an error.
    /// </summary>
    public FillCounter FillCounterOf(Good good) => good.IsNone ? FillCounter.Low : Catalog.Require(good).Counter;

    /// <summary>
    /// Which byte of a building's fill the carrier's handover of <paramref name="good"/> counts in: the handover counter of its entry
    /// (the rule at <c>0x43c4ea</c>, <c>docs/rules/goods.md</c>). No good counts in the low byte; a good the catalog lacks is an error.
    /// </summary>
    public FillCounter HandoverCounterOf(Good good) =>
        good.IsNone ? FillCounter.Low : Catalog.Require(good).HandoverCounter;

    /// <summary>Whether a lost good of this kind counts against the total of resource 1, as its entry states; false for no good, an error for a good the catalog lacks.</summary>
    public bool CountsAgainstResource1(Good good) => !good.IsNone && Catalog.Require(good).CountsAgainstResource1;

    /// <summary>The number of carriers each length class of a road holds at most, as the content set's source read them.</summary>
    public ImmutableArray<byte> RoadCapacities => _roadCapacities;

    /// <summary>The number of carriers a road of the length class <paramref name="lengthClass"/> holds at most.</summary>
    public byte RoadCapacity(int lengthClass) => _roadCapacities[lengthClass];

    /// <summary>The rows of the free walk's direction choice as the content set's source read them.</summary>
    public ImmutableArray<byte> WalkRows => _walkRows;

    /// <summary>
    /// The direction, 0 east to 5 north, of the candidate <paramref name="candidate"/> (0 to 5, best first) of the walk row
    /// <paramref name="row"/>, which the heading class of the vector left to walk picks (<c>docs/rules/woodcutting.md</c>);
    /// -1 where the table holds no direction there.
    /// </summary>
    public int WalkDirection(int row, int candidate)
    {
        var code = _walkRows[row * WalkRowSize + candidate];

        return code is >= 4 and <= 24 && code % 4 == 0 ? code / 4 - 1 : -1;
    }

    /// <summary>
    /// The time in clock units of a step, by step shape: <c>4 + 9 * direction + (height of the node reached minus
    /// height of the node left)</c>, with the directions east 0 to north 5 (<c>docs/rules/settlers.md</c>). Index with
    /// <see cref="StepTime"/>.
    /// </summary>
    public ImmutableArray<ushort> StepTimes { get; }

    /// <summary>The time of the step shape <paramref name="shape"/>; a shape outside the table reads as 0.</summary>
    public ushort StepTime(int shape)
    {
        var index = shape - StepTimeFirst;

        return index >= 0 && index < StepTimes.Length ? StepTimes[index] : (ushort)0;
    }

    /// <summary>
    /// The speed of the door of a place where no building stands, in 32nds of a step time: a fact of its own, since no entry holds it
    /// (the first byte of the door table at <c>0x43c92b</c>).
    /// </summary>
    public byte NoBuildingDoor { get; }

    /// <summary>
    /// The speed of the door of <paramref name="building"/>, in 32nds of a step time: the standing or the constructing speed of its
    /// entry, or <see cref="NoBuildingDoor"/> where there is no building. A type the catalog lacks is an error.
    /// </summary>
    public byte DoorSpeed(Building? building) =>
        building is null ? NoBuildingDoor
        : building.Constructing ? Catalog.Require(building.Type).ConstructingDoor
        : Catalog.Require(building.Type).StandingDoor;

    /// <summary>
    /// How much room the building type <paramref name="type"/> takes (<c>0x42d307</c>, <c>docs/rules/build-sites.md</c>): the size of its
    /// entry, <see cref="BuildingSize.None"/> for no building. The castle's entry holds <see cref="BuildingSize.None"/> too. A type the
    /// catalog lacks is an error.
    /// </summary>
    public BuildingSize SizeOf(BuildingType type) => type.IsNone ? BuildingSize.None : Catalog.Require(type).Size;

    /// <summary>
    /// The planks and stones the building type <paramref name="type"/> needs (<c>0x449f18</c>): the needs of its entry, none for no
    /// building. A type the catalog lacks is an error.
    /// </summary>
    public BuildingNeeds NeedsOf(BuildingType type) =>
        type.IsNone ? new BuildingNeeds { Planks = 0, Stones = 0 } : Catalog.Require(type).Needs;

    /// <summary>
    /// Whether the site of the building type <paramref name="type"/> has a builder with a second figure (the test at <c>0x43ceb4</c>):
    /// the fact of its entry. A type the catalog lacks is an error.
    /// </summary>
    public bool TakesSecondFigure(BuildingType type) => Catalog.Require(type).SecondFigure;

    /// <summary>
    /// Whether the building type <paramref name="type"/> is a storage, as its entry states; false for no building. A type the catalog
    /// lacks is an error.
    /// </summary>
    public bool IsStorage(BuildingType type) => !type.IsNone && Catalog.Require(type).IsStorage;

    /// <summary>
    /// The request a good with no destination looks for (<c>0x464117</c>): its class and the request word of the flags that ask for
    /// it: the request of its entry; null for no good and for a good that goes to storage at once; a good the catalog lacks is an error.
    /// </summary>
    public GoodClass? ClassOfGood(Good good) => good.IsNone ? null : Catalog.Require(good).Request;

    /// <summary>
    /// The order a storage serves the requests in, by the draw the phase routine takes at each cycle (<c>0x42965c</c>): the draw taken
    /// to 0 to 7 picks the second table at 0, the third at 1, and the first at any other value.
    /// </summary>
    public ImmutableArray<DistributionStep> DistributionOrder(int draw) =>
        (draw & 7) switch
        {
            0 => _distribution[1],
            1 => _distribution[2],
            _ => _distribution[0],
        };

    /// <summary>
    /// The words each player's distribution settings start from, by setting (<see cref="DistributionSettings"/>): the original's player
    /// setup writes them (<c>0x445716</c>, <c>0x445752</c>, <c>0x44579c</c>, <c>0x4457e6</c>, <c>docs/rules/distribution.md</c>), and the basic
    /// set states its own (stand-ins). A setting the table does not name starts at 0.
    /// </summary>
    public IReadOnlyDictionary<DistributionSetting, ushort> DistributionDefaults { get; }

    static readonly IReadOnlyDictionary<MilitarySetting, int> BareMilitaryDefaults = new Dictionary<
        MilitarySetting,
        int
    >
    {
        [MilitarySetting.Occupation(0)] = 1,
        [MilitarySetting.Occupation(1)] = 2,
        [MilitarySetting.Occupation(2)] = 3,
        [MilitarySetting.Occupation(3)] = 4,
        [MilitarySetting.Kept(1)] = 1,
        [MilitarySetting.Kept(2)] = 2,
        [MilitarySetting.Kept(3)] = 3,
    };

    /// <summary>
    /// The values each player's military settings start from, by setting (<see cref="MilitarySettings"/>): the original's player setup
    /// writes them (<c>0x42055e</c>, <c>docs/rules/military-settings.md</c>), and the basic set states its own (stand-ins). A setting the
    /// table does not name starts at 0.
    /// </summary>
    public IReadOnlyDictionary<MilitarySetting, int> MilitaryDefaults { get; private set; }

    /// <summary>
    /// The groups of nodes a military building scans for another player's land (<see cref="OpenSettlers.Domain.Military.EnemyScan"/>): the original's scan
    /// (<c>0x45f402</c>) reads them from its table, and the basic set states its own (stand-ins).
    /// </summary>
    public EnemyScan EnemyScan { get; }

    /// <summary>
    /// The tables that shape the blows of a fight (<see cref="OpenSettlers.Domain.Military.FightBlows"/>): the original's (<c>0x43217f</c>, <c>0x432745</c>,
    /// <c>0x43274a</c>), and the basic set states stand-ins.
    /// </summary>
    public FightBlows FightBlows { get; }

    /// <summary>
    /// The six words each character gives a computer player (<c>0x420ba0</c>, <c>docs/rules/computer-player.md</c>): the History Edition source
    /// reads the original's, and the basic set states its own. Null where a set states none; a game with a computer player is refused then,
    /// and no hidden default plays in its place.
    /// </summary>
    public CharacterTable? Characters { get; }

    /// <summary>
    /// The costs the computer player's road search adds around its farms and foresters (<see cref="OpenSettlers.Domain.Transport.RoadAvoidance"/>,
    /// <c>0x46f6f1</c> and <c>0x46f722</c>): the History Edition source reads the original's, and the basic set states its own. Null where a set
    /// states none; the road search is refused then, and no hidden default plays in its place.
    /// </summary>
    public RoadAvoidance? RoadAvoidance { get; }

    /// <summary>
    /// The counter each object code adds to in the computer opponent's ring searches (<c>0x479213</c>, <c>docs/rules/computer-survey.md</c>): the
    /// History Edition source reads the original's, and the basic set states its own. Null where a set states none; a game with a computer player
    /// is refused then.
    /// </summary>
    public ObjectCounterTable? ObjectCounters { get; }

    /// <summary>
    /// The chance factor of each military level in the computer opponent's attack task (<c>0x46c240</c>, <c>docs/rules/computer-attack.md</c>): the
    /// History Edition source reads the original's, and the basic set states its own. Null where a set states none; a game with a computer player
    /// is refused then.
    /// </summary>
    public AttackChanceTable? AttackChances { get; }

    /// <summary>The same tables with other start values for the military settings (a test plays the emulator's zeroed player block). Nothing else changes.</summary>
    public RuleTables WithMilitaryDefaults(IReadOnlyDictionary<MilitarySetting, int> defaults)
    {
        var copy = (RuleTables)MemberwiseClone();
        copy.MilitaryDefaults = defaults.ToImmutableDictionary();

        return copy;
    }

    /// <summary>
    /// What a finished building of <paramref name="type"/> asks for as its worker (the handlers of the jump table <c>0x42cd1d</c>): the
    /// worker of its entry; null for a type whose handler asks for none of this kind, the castle included, and for no building. A type
    /// the catalog lacks is an error.
    /// </summary>
    public WorkerRequest? WorkerOf(BuildingType type) => type.IsNone ? null : Catalog.Require(type).Worker;

    /// <summary>
    /// What the mine of <paramref name="type"/> digs (<see cref="BuildingEntry.Digs"/>): the deposit type and the good; null for a type that
    /// is no mine and for no building. A type the catalog lacks is an error.
    /// </summary>
    public MineDigging? DiggingOf(BuildingType type) => type.IsNone ? null : Catalog.Require(type).Digs;

    /// <summary>
    /// What the converter of <paramref name="type"/> makes (<see cref="BuildingEntry.Recipe"/>): the inputs, the output, and the stretches
    /// of the work; null for a type that is no converter of this kind and for no building. A type the catalog lacks is an error.
    /// </summary>
    public Recipe? RecipeOf(BuildingType type) => type.IsNone ? null : Catalog.Require(type).Recipe;

    /// <summary>
    /// Whether the material the builder takes in turn <paramref name="index"/> of a building of <paramref name="type"/> is a stone, not a
    /// plank (the order of its entry, <c>0x43f0ba</c>, <c>docs/rules/construction.md</c>). A turn past the order takes a plank; a type
    /// the catalog lacks is an error.
    /// </summary>
    public bool StoneAt(BuildingType type, int index)
    {
        if (type.IsNone)
        {
            return false;
        }

        var order = Catalog.Require(type).Stones;

        return index >= 0 && index < order.Length && order[index];
    }

    /// <summary>
    /// What a blow of the builder adds to the building's progress word (<c>0x43f0fa</c>): the early step of the entry before the word
    /// reaches <c>0x8000</c>, the late step from there on; 0 for no building. A type the catalog lacks is an error.
    /// </summary>
    public ushort BlowStep(BuildingType type, bool late) =>
        type.IsNone ? (ushort)0
        : late ? Catalog.Require(type).LateBlowStep
        : Catalog.Require(type).EarlyBlowStep;

    /// <summary>The scan window table as the content set's source read it.</summary>
    public ImmutableArray<ushort> ScanWindows => _scanWindows;

    /// <summary>
    /// The number of buildings the retry scan clears in one pass on a map of the size value <paramref name="sizeValue"/>.
    /// </summary>
    public ushort ScanWindow(int sizeValue) => _scanWindows[sizeValue];
}

/// <summary>Which byte of a building's fill a lost good counts against.</summary>
public enum FillCounter
{
    /// <summary>The low byte of the fill (the byte at 8).</summary>
    Low,

    /// <summary>The high byte of the fill (the byte at 9).</summary>
    High,

    /// <summary>Neither: the good counts against no building.</summary>
    None,
}

/// <summary>
/// What a job's handler adds to the figure byte to make the figure word: for a figure byte below 0x80 (<see cref="Walk"/>,
/// or <see cref="Carrying"/> on the way back with the log) and for one from 0x80 (<see cref="Cutting"/>).
/// </summary>
public readonly record struct FigureAdds
{
    /// <summary>The add for a figure byte below 0x80: the walk.</summary>
    public required ushort Walk { get; init; }

    /// <summary>The add for a figure byte below 0x80 on the way back with the log.</summary>
    public required ushort Carrying { get; init; }

    /// <summary>The add for a figure byte from 0x80: the cut.</summary>
    public required ushort Cutting { get; init; }
}

/// <summary>
/// What a knight's figure handler adds to the figure byte of a fight's frames, which lie between the walk's and the high frames
/// (<c>docs/rules/military-fight.md</c>, "Drawing the fight"): <see cref="Fight"/> for a figure byte from 0x80 below 0xc0, the knight's own
/// level, and <see cref="Dying"/> for the figure of the dying job, which every figure byte takes.
/// </summary>
public readonly record struct FightFigureAdds
{
    /// <summary>The add for a figure byte from 0x80 below 0xc0: the fight's poses of the knight's level.</summary>
    public required ushort Fight { get; init; }

    /// <summary>The add of the dying figure's handler, whatever the figure byte (the same for every level).</summary>
    public required ushort Dying { get; init; }
}

/// <summary>
/// What the sawmiller's handler adds to the figure byte: <see cref="Walk"/> for a byte below 0x80, <see cref="Carrying"/> in the
/// step that takes the plank out (state 5 with state 0xd next), and <see cref="Saw"/> for a byte from 0x80, the saw's frames.
/// </summary>
public readonly record struct SawmillerFigureAdds
{
    /// <summary>The add for a figure byte below 0x80: the walk.</summary>
    public required ushort Walk { get; init; }

    /// <summary>The add in the step that takes the plank out (state 5 with state 0xd next).</summary>
    public required ushort Carrying { get; init; }

    /// <summary>The add for a figure byte from 0x80: the saw's frames.</summary>
    public required ushort Saw { get; init; }
}

/// <summary>
/// What the figure handler of an indoor food job adds to the figure byte: <see cref="Walk"/> for a byte below 0x80, <see cref="Carrying"/> in
/// the step that takes the good out (state 5 with state 0xd next), and <see cref="Work"/> for a byte from 0x80, the building's frames. The
/// handlers of the miller (<c>0x4400d3</c>, flour), the pig farmer (<c>0x43ff56</c>, pig), the butcher (<c>0x43ff90</c>, meat), and the baker
/// (<c>0x440112</c>, bread) have this one shape, each with its own immediates, as the boat builder's (<c>0x440151</c>, a plank) has.
/// </summary>
public readonly record struct FoodHutFigureAdds
{
    /// <summary>The add for a figure byte below 0x80: the walk.</summary>
    public required ushort Walk { get; init; }

    /// <summary>The add in the step that takes the good out (state 5 with state 0xd next).</summary>
    public required ushort Carrying { get; init; }

    /// <summary>The add for a figure byte from 0x80: the work's frames.</summary>
    public required ushort Work { get; init; }
}

/// <summary>
/// What the boatman's figure handler (<c>0x43f92f</c>) adds to the figure byte: <see cref="Land"/> in every state but
/// those on the water, <see cref="Rows"/> for an empty boat on his road (state 3) and on the way ashore (states 0x1a and
/// 0x1b), and the word of <see cref="Carried"/> for the good he rows with in state 3.
/// </summary>
public sealed record BoatmanFigureAdds
{
    /// <summary>The add on land.</summary>
    public required ushort Land { get; init; }

    /// <summary>The add in the empty boat.</summary>
    public required ushort Rows { get; init; }

    /// <summary>The add for each good he rows with, at the good's original code.</summary>
    public ImmutableArray<ushort> Carried { get; init; } = [];
}

/// <summary>
/// The program's numbers of the pig farm (<c>docs/rules/pig-farming.md</c>): the odds with which the pigs
/// it holds grow.
/// </summary>
public sealed record PigFarmRates
{
    /// <summary>
    /// The table at <c>0x433684</c> of eight words: for a pig farm that holds <c>n</c> pigs (0 to 7), at the index <c>n</c>, the draw
    /// below which another pig grows in each pause of the work (the draw is the generator's 16-bit word).
    /// </summary>
    public required ImmutableArray<ushort> Growth { get; init; }
}

/// <summary>
/// What the fisher's figure handler (<c>0x43fed8</c>) adds to the figure byte: for a byte below 0x80 <see cref="Walk"/>
/// (or <see cref="Carrying"/> on the way back with a fish), for one from 0x80 <see cref="High"/>
/// (<see cref="HighFacing"/> once he has caught a fish, byte 14 is 1).
/// </summary>
public readonly record struct FisherFigureAdds
{
    /// <summary>The add for a figure byte below 0x80: the walk.</summary>
    public required ushort Walk { get; init; }

    /// <summary>The add for a figure byte below 0x80 on the way back with a load.</summary>
    public required ushort Carrying { get; init; }

    /// <summary>The add for a figure byte from 0x80.</summary>
    public required ushort High { get; init; }

    /// <summary>The add for a figure byte from 0x80 where the settler's heading, byte 14, is 1.</summary>
    public required ushort HighFacing { get; init; }
}

/// <summary>
/// What the figure handler of a worker of the mines, the smelters, the toolmaker, the weaponsmith, or the geologist adds to the figure byte
/// (<c>docs/rules/mining-buildings.md</c>): <see cref="Walk"/> for a byte below 0x80 with nothing carried, <see cref="Work"/> for one from
/// 0x80. The handler has no add of its own for a carried good, so the step out with the metal, the tool, or the weapon draws with
/// <see cref="Walk"/>. The work of each job is in <c>docs/rules/smelting.md</c>, <c>docs/rules/toolmaking.md</c>,
/// <c>docs/rules/weaponsmithing.md</c>, and <c>docs/rules/geologist.md</c>.
/// </summary>
public readonly record struct WorkerFigureAdds
{
    /// <summary>The add for a figure byte below 0x80: the walk.</summary>
    public required ushort Walk { get; init; }

    /// <summary>The add for a figure byte from 0x80: the work's frames.</summary>
    public required ushort Work { get; init; }
}

/// <summary>
/// What the miner's figure handler (<c>0x43fdf5</c>) adds to the figure byte (<c>docs/rules/mining.md</c>): <see cref="Walk"/> for a byte
/// below 0x80 with nothing carried, <see cref="Work"/> for one from 0x80, and for a byte below 0x80 with the good of a dig in his hands
/// (state 0x1d with byte 13 set, or the step out with it) the add of the good: <see cref="Stone"/> (good 10), <see cref="IronOre"/> (11),
/// <see cref="Coal"/> (13), and <see cref="GoldOre"/> for any other.
/// </summary>
public readonly record struct MinerFigureAdds
{
    /// <summary>The add for a figure byte below 0x80: the walk.</summary>
    public required ushort Walk { get; init; }

    /// <summary>The add for a figure byte from 0x80: the work's frames.</summary>
    public required ushort Work { get; init; }

    /// <summary>The add for a figure byte below 0x80 with a stone in his hands.</summary>
    public required ushort Stone { get; init; }

    /// <summary>The add for a figure byte below 0x80 with iron ore in his hands.</summary>
    public required ushort IronOre { get; init; }

    /// <summary>The add for a figure byte below 0x80 with coal in his hands.</summary>
    public required ushort Coal { get; init; }

    /// <summary>The add for a figure byte below 0x80 with any other good of a dig in his hands: gold ore.</summary>
    public required ushort GoldOre { get; init; }
}

/// <summary>
/// What the builder's figure handler (<c>0x43faf4</c>) adds to the figure byte: <see cref="Walk"/> for a byte below 0x80,
/// <see cref="Work"/> for one from 0x80 (the blows).
/// </summary>
public readonly record struct BuilderFigureAdds
{
    /// <summary>The add for a figure byte below 0x80: the walk.</summary>
    public required ushort Walk { get; init; }

    /// <summary>The add for a figure byte from 0x80: the blows.</summary>
    public required ushort Work { get; init; }
}

/// <summary>
/// What the farmer's figure handler (<c>0x44002b</c>) adds to the figure byte: <see cref="Walk"/> for a byte below 0x80,
/// <see cref="Carrying"/> on the way back with the grain (byte 13 0x80, byte 14 1, state 0x10), <see cref="Sow"/> for a byte from
/// 0x80 while he sows (byte 13 0), and <see cref="Harvest"/> while he harvests.
/// </summary>
public readonly record struct FarmerFigureAdds
{
    /// <summary>The add for a figure byte below 0x80: the walk.</summary>
    public required ushort Walk { get; init; }

    /// <summary>The add for a figure byte below 0x80 on the way back with the grain.</summary>
    public required ushort Carrying { get; init; }

    /// <summary>The add for a figure byte from 0x80 while he sows.</summary>
    public required ushort Sow { get; init; }

    /// <summary>The add for a figure byte from 0x80 while he harvests.</summary>
    public required ushort Harvest { get; init; }
}

/// <summary>
/// What the forester's figure handler (<c>0x43fd88</c>) adds to the figure byte: <see cref="Walk"/> for a byte below 0x80
/// (the walk, and the waiting and planting frames), <see cref="Work"/> for one from 0x80.
/// </summary>
public readonly record struct ForesterFigureAdds
{
    /// <summary>The add for a figure byte below 0x80: the walk, and the waiting and planting frames.</summary>
    public required ushort Walk { get; init; }

    /// <summary>The add for a figure byte from 0x80.</summary>
    public required ushort Work { get; init; }
}
