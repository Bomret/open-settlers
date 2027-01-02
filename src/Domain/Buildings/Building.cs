using System.Collections.Generic;

namespace OpenSettlers.Domain.Buildings;

/// <summary>
/// A finished building: one item of the original's building table (<c>Table18</c>, <c>docs/rules/settlers.md</c>). The slot in
/// the <see cref="BuildingTable"/> is the building's number; a castle's slot is the building slot of its player's storage.
/// </summary>
/// <remarks>A building of <paramref name="type"/> on the node, tied to the flag in slot <paramref name="flag"/>.</remarks>
/// <param name="type">The building type.</param>
/// <param name="x">The node's column.</param>
/// <param name="y">The node's row.</param>
/// <param name="flag">The slot of the building's flag in the flag table.</param>
/// <param name="constructing">True for a building site and for the castle at the start.</param>
public sealed class Building(BuildingType type, int x, int y, int flag, bool constructing = false)
{
    /// <summary>A building in the state <paramref name="state"/> holds.</summary>
    public Building(BuildingState state)
        : this(state.Type, state.X, state.Y, state.Flag, state.Constructing)
    {
        Player = state.Player;
        Site = state.Site;
        RequestFailed = state.RequestFailed;
        WorkerOnTheWay = state.WorkerOnTheWay;
        Asked = state.Asked;
        WorkerMade = state.WorkerMade;
        WorkerInside = state.WorkerInside;
        IsDemolishing = state.IsDemolishing;
        AtWork = state.AtWork;
        SecondOfPair = state.SecondOfPair;
        MinerOut = state.MinerOut;
        EnemyDistance = state.EnemyDistance;
        UnderAttack = state.UnderAttack;
        Worker = state.Worker;
        KnightsComing = state.KnightsComing;
        Occupied = state.Occupied;
        BurnLeft = state.BurnLeft;
        Stamp = state.Stamp;
        FillLow = state.FillLow;
        FillHigh = state.FillHigh;
        Progress = state.Progress;
        BoatProgress = state.BoatProgress;
        Knights.AddRange(state.Knights);
        _mineHistory = state.MineWord is { } word ? MineHistory.FromWord(word) : null;
    }

    /// <summary>The content of a slot no building holds.</summary>
    public static Building Free() => new(BuildingType.None, -1, -1, -1);

    /// <summary>The building type.</summary>
    public BuildingType Type { get; } = type;

    /// <summary>The player the building belongs to, 0 to 3 (the low two bits of byte 4). A game of one player has buildings of player 0 only.</summary>
    public int Player { get; set; }

    /// <summary>True while the building is built: the castle at the start, and every building site.</summary>
    public bool Constructing { get; set; } = constructing;

    /// <summary>
    /// What a building site still needs and the height it is levelled to; null for a finished building and for the castle,
    /// which is no <c>Building_Place</c> building (<c>docs/rules/build-sites.md</c>).
    /// </summary>
    public BuildingSite? Site { get; set; }

    /// <summary>The node the building stands on, column.</summary>
    public int X { get; } = x;

    /// <summary>The node the building stands on, row.</summary>
    public int Y { get; } = y;

    /// <summary>The slot of the building's flag in the flag table.</summary>
    public int Flag { get; } = flag;

    /// <summary>Whether a request for a worker found none; the retry scan clears it, and while it is set the building asks for no worker.</summary>
    public bool RequestFailed { get; set; }

    /// <summary>Whether a settler is on the way to be the building's worker.</summary>
    public bool WorkerOnTheWay { get; set; }

    /// <summary>
    /// The slot of the settler the building's last request for a worker picked (<c>0x42be63</c>). A storage takes only this settler as its worker
    /// (stand-in, docs/rules/storehouse.md); the engine's own field, no byte of the building holds it.
    /// </summary>
    public int? Asked { get; set; }

    /// <summary>
    /// Whether the request of the building's turn that is running made its worker of a settler without a job (the second way of <c>0x42be63</c>,
    /// docs/rules/construction.md, "What a request leaves"). The handler of a building that takes in goods writes its ranks on that turn. Each turn
    /// sets it anew; the engine's own field, no byte of the building holds it.
    /// </summary>
    public bool WorkerMade { get; set; }

    /// <summary>Whether the worker is inside the building.</summary>
    public bool WorkerInside { get; set; }

    /// <summary>Whether the building was taken down: it burns until its countdown ends (<see cref="BurnLeft"/>).</summary>
    public bool IsDemolishing { get; set; }

    /// <summary>
    /// Whether the building's worker is at work (bit 4 of byte 5). The miller's state routine <c>0x43386b</c> sets it where he
    /// starts a grain (<c>0x4338d0</c>) and clears it with the flour (<c>0x433a0d</c>); the baker's, <c>0x433694</c>, sets it in the pause after
    /// the baking (<c>0x4337d1</c>) and clears it with the bread (<c>0x43383e</c>). The pig farmer's and the butcher's set no status bit.
    /// The castle has the bit from its placement, where the program sets it and its meaning is not recovered, so the castle reads at work.
    /// Taking the building down clears it.
    /// </summary>
    public bool AtWork { get; set; }

    /// <summary>
    /// The weaponsmith's alternation (bit 3 of byte 5, <c>0x4330be</c>, <c>docs/rules/weaponsmithing.md</c>): false while the next weapon is the
    /// first of a pair (the sword: he takes a coal and an iron), true while it is the second (the shield: he takes nothing). Each weapon made
    /// flips it. Removing the building clears it.
    /// </summary>
    public bool SecondOfPair { get; set; }

    /// <summary>
    /// Whether the miner is out of the pit head of a mine (bit 3 of byte 5, <c>0x434878</c> sets it, <c>0x434621</c> clears it,
    /// <c>docs/rules/mining.md</c>). Removing the building clears it.
    /// </summary>
    public bool MinerOut { get; set; }

    /// <summary>
    /// How near another player's land is, 0 to 3 (CONTEXT.md, "Enemy distance"): the two low bits of byte 5 of a castle or a military
    /// building. The scan <c>0x45f402</c> writes 3 where another player owns a node of its first group, 2 for the second group, 1 for the
    /// third, and 0 for none; it runs when the building is finished, placed, or captured, and the rescan <c>0x45f154</c> runs it again
    /// where the territory changes (<c>docs/rules/military-buildings.md</c>, "The enemy distance"). It indexes the player's four lines
    /// of settings. Every other building holds 0.
    /// </summary>
    public int EnemyDistance { get; set; }

    /// <summary>
    /// Whether an attack has sent knights to the building: the launch sets bit 0 of the building's flag word (byte 12, <c>0x44ad82</c>,
    /// <c>docs/rules/military-attack.md</c>). An attacker at the building's flag that calls a defender out clears it (state <c>0x2c</c>,
    /// <c>0x431ac3</c>, <c>docs/rules/military-fight.md</c>, "How a defender comes out"); a capture leaves it as it stands. The exporters do not write it.
    /// </summary>
    public bool UnderAttack { get; set; }

    /// <summary>The slot of the worker inside; null for none.</summary>
    public int? Worker { get; set; }

    /// <summary>
    /// The slots of the knights inside a military building, in the order they went in; empty for any other building. The last one is the head
    /// of the list the building's word at 10 holds, and the count is the high nibble of byte 8 (<c>0x41f2d2</c>, <c>docs/rules/territory.md</c>).
    /// </summary>
    public List<int> Knights { get; } = [];

    /// <summary>
    /// The knights on their way to a military building, 0 to 15: the low nibble of byte 8, which the request for a knight raises
    /// (<c>0x42be63</c>) and the knight's arrival lowers (<c>0x43d6e9</c>).
    /// </summary>
    public int KnightsComing { get; set; }

    /// <summary>
    /// Whether a knight has occupied the building (CONTEXT.md, "Occupied"). The original keeps it as bit 4 of byte 5, the bit
    /// <see cref="AtWork"/> reads for a worker of another kind of building. The bit stays set while the building's knights are out
    /// (a defender at a fight, an attacker on the way in after a capture) and goes with the building's take-down, so the flag is
    /// stored here alone: a knight in <see cref="Knights"/> does not set it, the rules that put a knight in set it
    /// (<c>docs/rules/military-fight.md</c>, "The capture").
    /// </summary>
    public bool Occupied { get; set; }

    /// <summary>The clock units left of a building that burns, from 0x7ff when it is taken down (<c>docs/rules/removal.md</c>).</summary>
    public ushort BurnLeft { get; set; }

    /// <summary>The clock (16 bits) at the last turn of a building that burns; 0 until it is taken down.</summary>
    public ushort Stamp { get; set; }

    /// <summary>
    /// The fill counter of the goods it takes in that the building's low byte holds (byte 8). A delivery adds 0x0f to the counter of
    /// its kind of good, and only a carry out of the counter counts the good into the building's storage (<c>docs/rules/goods.md</c>).
    /// </summary>
    public int FillLow { get; set; }

    /// <summary>The fill counter of the goods the building's high byte holds (byte 9).</summary>
    public int FillHigh { get; set; }

    /// <summary>
    /// The build progress (word at 12): the builder's turns add to it, and the castle's turns add to it until it wraps. A finished mine's cycles
    /// use the word too, as <see cref="MineHistory"/>.
    /// </summary>
    public ushort Progress { get; set; }

    /// <summary>
    /// The progress of the boat a boat builder's house holds, 0 to 7: the strokes of the work on it (byte 9 of the building,
    /// <c>0x432d3e</c>, <c>docs/rules/boat-builder.md</c>). The work sets it to 0 where it takes a plank and where the boat leaves.
    /// </summary>
    public int BoatProgress { get; set; }

    MineHistory? _mineHistory;

    /// <summary>
    /// The history of the cycles of a finished mine. A building with no history set returns a copy of the <see cref="Progress"/> word
    /// and keeps nothing, so a read freezes no word and a write into the copy is lost: record a cycle through
    /// <see cref="RecordMineCycle"/>. The history starts at the mine's first recorded cycle, from the word at 12 then, and from then on
    /// the word at 12 of the mine is its <see cref="Domain.Jobs.MineHistory.Word"/>.
    /// </summary>
    public MineHistory MineHistory
    {
        get => _mineHistory ?? MineHistory.FromWord(Progress);
        set => _mineHistory = value;
    }

    /// <summary>
    /// Records a cycle of the mine's work. The first one starts the history from the <see cref="Progress"/> word the building holds
    /// (0 after a build, 1 for a second party's finished building), whatever the building's kind or content-format entry.
    /// </summary>
    public void RecordMineCycle(bool dug) => (_mineHistory ??= MineHistory.FromWord(Progress)).Record(dug);

    /// <summary>Whether the building holds a mine history: the word at 12 is the history's and not <see cref="Progress"/>.</summary>
    public bool HasMineHistory => _mineHistory is not null;

    /// <summary>The whole state of the building as values, which its later turns leave alone.</summary>
    public BuildingState State() =>
        new()
        {
            Type = Type,
            X = X,
            Y = Y,
            Flag = Flag,
            Player = Player,
            Constructing = Constructing,
            Site = Site,
            RequestFailed = RequestFailed,
            WorkerOnTheWay = WorkerOnTheWay,
            Asked = Asked,
            WorkerMade = WorkerMade,
            WorkerInside = WorkerInside,
            IsDemolishing = IsDemolishing,
            AtWork = AtWork,
            SecondOfPair = SecondOfPair,
            MinerOut = MinerOut,
            EnemyDistance = EnemyDistance,
            UnderAttack = UnderAttack,
            Worker = Worker,
            KnightsComing = KnightsComing,
            Occupied = Occupied,
            BurnLeft = BurnLeft,
            Stamp = Stamp,
            FillLow = FillLow,
            FillHigh = FillHigh,
            Progress = Progress,
            BoatProgress = BoatProgress,
            Knights = [.. Knights],
            MineWord = _mineHistory?.Word,
        };

    /// <summary>Whether the slot holds no building: a building that burned down left it.</summary>
    public bool IsFree => Type == BuildingType.None;

    /// <summary>The fill counter of a kind.</summary>
    public int FillOf(FillCounter counter) => counter == FillCounter.High ? FillHigh : FillLow;

    /// <summary>Sets the fill counter of a kind, wrapped to a byte.</summary>
    public void SetFill(FillCounter counter, int value)
    {
        if (counter == FillCounter.High)
        {
            FillHigh = value & 0xff;
        }
        else
        {
            FillLow = value & 0xff;
        }
    }
}
