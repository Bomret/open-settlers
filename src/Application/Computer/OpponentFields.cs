using System;
using System.Linq;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The fields of a computer player's block that the goal conditions read
/// (<c>docs/rules/computer-survey.md</c>, "The goal conditions"). They are the opponent's own state. The original's census and setup write them;
/// the engine's setup writes the start stock level, and the census task writes the words the goal conditions read.
/// </summary>
public sealed class OpponentFields
{
    /// <summary>The word at <c>+0x368</c> of the player block; the flag condition (<c>0x476b2d</c>) tests it. Start value 0.</summary>
    public ushort Field368
    {
        get => Waiting[1];
        set => Waiting[1] = value;
    }

    /// <summary>The word at <c>+0x3ac</c> of the player block; the flag condition (<c>0x476b39</c>) tests it when the word at <c>+0x368</c> is 0. Start value 0.</summary>
    public ushort Field3ac
    {
        get => Stock[8];
        set => Stock[8] = value;
    }

    /// <summary>
    /// The byte at <c>+0x162</c>, the player's start stock level (0 to 49, <c>docs/rules/castle.md</c>, "The start stock"); the castle condition
    /// (<c>0x478d97</c>) picks its last factors by it. The player setup writes it (<c>0x42055e</c>); the engine takes it from the setup
    /// (<see cref="PlayerSetup.StockLevel"/>), and a setup that names none gives the level the game hands its castles.
    /// </summary>
    public byte StartStock { get; set; }

    /// <summary>
    /// Byte <c>+3</c> of the player block, of which the build-site evaluator writes bits 0 and 1 (<see cref="SiteBits"/>); the survey reads them
    /// for the goal mask (<c>0x474f95</c> to <c>0x474fc4</c>). Bit 0 is written only where the evaluator reaches its scan, so it keeps its
    /// value from an earlier judgment. Start value 0.
    /// </summary>
    public byte SiteBits { get; set; }

    /// <summary>The four arrays of counters the ring searches fill (<c>+0x1dc</c>); the arrays a search does not copy into keep their words from the last one.</summary>
    public OpponentCounters Counters { get; } = new();

    /// <summary>The word <c>+0x1b6</c>: the executor's count (<c>docs/rules/computer-executor.md</c>, "The executor"). The castle's placement starts it at 24.</summary>
    public ushort ExecutorCount { get; set; }

    /// <summary>The word <c>+0x19a</c>: the slot of the building the building review reviews next (<c>docs/rules/computer-building-review.md</c>). Start value 0.</summary>
    public ushort ReviewCursor { get; set; }

    /// <summary>
    /// The 25 goal timers (the words <c>+0x402</c> on), which the threshold decay raises (<c>0x42a7ac</c>). Each starts at <c>0xffff</c>, as the player
    /// setup <c>0x42055e</c> leaves it, so no goal waits for its timer at the start of a game.
    /// </summary>
    public ushort[] GoalTimers { get; } = [.. Enumerable.Repeat(ushort.MaxValue, Goals)];

    /// <summary>The number of goal timers.</summary>
    public const int Goals = 25;

    /// <summary>The census's 21 ratios (the words <c>+0x33c</c> on): the fill of the player's buildings of a kind, as a fraction of 65536.</summary>
    public ushort[] Ratios { get; } = new ushort[21];

    /// <summary>The census's 27 counts of the settlers waiting in a storage, by job (the words <c>+0x366</c> on).</summary>
    public ushort[] Waiting { get; } = new ushort[27];

    /// <summary>The census's 26 stock counts of the player's storages, by entry of a storage item (the words <c>+0x39c</c> on).</summary>
    public ushort[] Stock { get; } = new ushort[26];

    /// <summary>The 25 need words of the build task (the words <c>+0x3d0</c> on, <c>docs/rules/computer-build.md</c>): the need of the goal <c>k</c> is the word <c>k - 1</c>.</summary>
    public ushort[] Needs { get; } = new ushort[Goals];

    /// <summary>
    /// The word <c>+0x3de</c> (the need word of the goal 8), to which each census adds the planks the castle's placement set aside
    /// (an oddity, <c>docs/rules/computer-executor.md</c>).
    /// </summary>
    public ushort PlankSum
    {
        get => Needs[7];
        set => Needs[7] = value;
    }

    /// <summary>The word <c>+0x3e2</c> (the need word of the goal 10), to which each census adds the stones the castle's placement set aside.</summary>
    public ushort StoneSum
    {
        get => Needs[9];
        set => Needs[9] = value;
    }

    /// <summary>
    /// The word <c>+0x1b8</c>: the threshold the largest need must reach for the build task to place (read <c>0x469d3f</c>, raised by
    /// a placement <c>0x46def0</c>, lowered by the decay <c>0x42a7ac</c>, reset to 0 at the end of the executor's state 1
    /// <c>0x474bb8</c>).
    /// </summary>
    public ushort BuildThreshold { get; set; }

    /// <summary>
    /// The words of the player block that steer the road search (<c>+0x1a4</c>, <c>+0x1ba</c>, <c>+0x19c</c>, <c>+0x19e</c>, <c>+0x1a8</c>), which keep their
    /// values between the tasks: a placement reads the words an earlier search left where its own branch writes only some of them. Bit 4 of byte
    /// <c>+3</c> is in <see cref="SiteBits"/>. All start at 0.
    /// </summary>
    public RoadSearchSettings Road { get; } = new() { Refill = 0, Result = 0 };

    /// <summary>
    /// The word <c>+0x1aa</c>: the military level the settings task found, 0 to 16, before the character's cap
    /// (<c>docs/rules/computer-settings.md</c>); the needs of the build task's goals 21 and 22 read it. Start value 0.
    /// </summary>
    public ushort MilitaryLevel { get; set; }

    /// <summary>The word <c>+0x1ac</c>: the knights of every level the settings task counted.</summary>
    public ushort KnightTotal { get; set; }

    /// <summary>The list of captured flags (<c>+0x1bc</c>), which the roads-and-flags task connects.</summary>
    public CapturedFlags Captured { get; } = new();

    /// <summary>
    /// Where the roads-and-flags task's sweep of the map goes on (<c>+0x1a0</c>): the index of a node, row by row. The original stores a
    /// byte offset into its node array, which the same node gives.
    /// </summary>
    public int ScanCursor { get; set; }

    /// <summary>The executor's site lists, which the pruning task keeps clean.</summary>
    public SiteLists Sites { get; } = new();

    /// <summary>The whole state of the computer opponent as values: these fields and its <paramref name="goals"/>.</summary>
    internal OpponentState State(GoalLists goals) =>
        new()
        {
            Goals = goals.State(),
            StartStock = StartStock,
            SiteBits = SiteBits,
            ExecutorCount = ExecutorCount,
            ReviewCursor = ReviewCursor,
            BuildThreshold = BuildThreshold,
            MilitaryLevel = MilitaryLevel,
            KnightTotal = KnightTotal,
            ScanCursor = ScanCursor,
            GoalTimers = [.. GoalTimers],
            Ratios = [.. Ratios],
            Waiting = [.. Waiting],
            Stock = [.. Stock],
            Needs = [.. Needs],
            Counters = Counters.State(),
            Road = Road.State(),
            Captured = Captured.State(),
            Sites = Sites.State(),
        };

    /// <summary>
    /// Takes back the state <see cref="State"/> gave, the goals into <paramref name="goals"/>. Throws <see cref="ArgumentException"/> where a list has
    /// more or fewer values.
    /// </summary>
    internal void Restore(OpponentState state, GoalLists goals)
    {
        goals.Restore(state.Goals);
        StartStock = state.StartStock;
        SiteBits = state.SiteBits;
        ExecutorCount = state.ExecutorCount;
        ReviewCursor = state.ReviewCursor;
        BuildThreshold = state.BuildThreshold;
        MilitaryLevel = state.MilitaryLevel;
        KnightTotal = state.KnightTotal;
        ScanCursor = state.ScanCursor;
        StateList.Take(state.GoalTimers, GoalTimers, nameof(state.GoalTimers));
        StateList.Take(state.Ratios, Ratios, nameof(state.Ratios));
        StateList.Take(state.Waiting, Waiting, nameof(state.Waiting));
        StateList.Take(state.Stock, Stock, nameof(state.Stock));
        StateList.Take(state.Needs, Needs, nameof(state.Needs));
        Counters.Restore(state.Counters);
        Road.Restore(state.Road);
        Captured.Restore(state.Captured);
        Sites.Restore(state.Sites);
    }
}
