using System;
using System.Linq;

namespace OpenSettlers.Application.Settlers;

/// <summary>
/// The player's settler supply (<c>docs/rules/new-settlers.md</c>). From the castle's placement on, a timer makes one settler without a
/// job in one of the player's storages for each period that passes. Every few settlers it owes a knight, which it makes where that storage holds a
/// sword and a shield (<c>Player_MakeSettlers</c>, <c>0x428a75</c>, with <c>Settler_CreateInStorage</c>, <c>0x44333d</c>). The storage is
/// the player's own, and the settlers it makes are the player's. All of its arithmetic is 16-bit, as the original's.
/// </summary>
public sealed class SettlerSupply
{
    /// <summary>The lowest settler rate.</summary>
    public const int LowestRate = 0;

    /// <summary>The highest settler rate: the free-game bar sets a value from 0 to 40 (<c>0x46919a</c>).</summary>
    public const int HighestRate = 40;

    // The period is (RateBase - rate) * PeriodUnits clock units (0x42055e).
    const int RateBase = 60;
    const int PeriodUnits = 50;

    // Each try adds KnightStep to the knight accumulator, which starts at KnightStart (0x42055e); a carry owes a knight (0x428a75).
    const ushort KnightStep = 20000;
    const ushort KnightStart = 0x8000;

    // The knights owed at most (0x428a75).
    const int MostKnightsOwed = 2;

    // The job of a new knight: the first knight's (0x428a75 sets the job bits of byte 0 to 22).
    static readonly Job NewKnight = new Knight(0);

    readonly GameClock _clock;
    readonly StorageTable _storages;
    readonly BuildingTable _buildings;
    readonly int _player;
    readonly SettlerTable _settlers;
    readonly GameHistory _history;
    readonly PlayerBlocks _players;

    /// <summary>A supply at the settler rate <paramref name="rate"/>, 0 to 40; any other rate is refused.</summary>
    public SettlerSupply(
        int rate,
        GameClock clock,
        StorageTable storages,
        BuildingTable buildings,
        int player,
        SettlerTable settlers,
        GameHistory history,
        PlayerBlocks players
    )
    {
        _players = players;
        ArgumentOutOfRangeException.ThrowIfLessThan(rate, LowestRate);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rate, HighestRate);
        _clock = clock;
        _storages = storages;
        _buildings = buildings;
        _player = player;
        _settlers = settlers;
        _history = history;
        Rate = rate;
        Period = (ushort)((RateBase - rate) * PeriodUnits);
        Countdown = Period;
    }

    /// <summary>The settler rate, 0 to 40.</summary>
    public int Rate { get; }

    /// <summary>The clock units between two settlers (word at <c>+0x122</c> of the player block).</summary>
    public ushort Period { get; }

    /// <summary>The clock units left of the current period, a wrapped value below zero (word at <c>+0x120</c>).</summary>
    public ushort Countdown { get; private set; }

    /// <summary>The clock at the supply's last turn, or at the castle's placement (word at <c>+0x11e</c>).</summary>
    public ushort LastClock { get; private set; }

    /// <summary>The knight accumulator: a carry out of it owes a knight (word at <c>+0x126</c>).</summary>
    public ushort KnightAccumulator { get; private set; } = KnightStart;

    /// <summary>The knights owed, 0 to 2 (word at <c>+0x10c</c>).</summary>
    public int KnightsOwed { get; private set; }

    /// <summary>Whether the castle stands, so the supply turns.</summary>
    public bool Running { get; private set; }

    /// <summary>
    /// The player's settler cap as last worked out at phase 32 (<c>Player_UpdateSettlerCap</c>, <c>0x42a567</c>); 0 before the first.
    /// </summary>
    public int Cap { get; private set; }

    /// <summary>Whether the cap lets the supply make settlers (bit 2 of byte 3 of the player block).</summary>
    public bool MayMake { get; private set; }

    /// <summary>The whole state of the supply as values.</summary>
    public SupplyState State() =>
        new()
        {
            Period = Period,
            Countdown = Countdown,
            LastClock = LastClock,
            KnightAccumulator = KnightAccumulator,
            KnightsOwed = KnightsOwed,
            Running = Running,
            Cap = Cap,
            MayMake = MayMake,
        };

    /// <summary>
    /// The supply goes on from the state. Throws <see cref="ArgumentException"/> where its period is not the one of this supply's settler rate.
    /// </summary>
    internal void Restore(SupplyState state)
    {
        if (state.Period != Period)
        {
            throw new ArgumentException(
                $"A supply at the settler rate {Rate} has the period {Period}, and the state holds {state.Period}.",
                nameof(state)
            );
        }

        Countdown = state.Countdown;
        LastClock = state.LastClock;
        KnightAccumulator = state.KnightAccumulator;
        KnightsOwed = state.KnightsOwed;
        Running = state.Running;
        Cap = state.Cap;
        MayMake = state.MayMake;
    }

    /// <summary>The castle is placed: the supply counts from the clock now (<c>Castle_Place</c> stores it, <c>0x442e4c</c>).</summary>
    public void Start()
    {
        LastClock = _clock.Now;
        Running = true;
        // Castle_CreateSettlers lets the supply make settlers before any cap is worked out.
        MayMake = true;
    }

    /// <summary>
    /// The player's cap at phase 32 of each cycle (<c>Player_UpdateSettlerCap</c>, <c>0x42a567</c>): the supply may make settlers while the
    /// player's settlers number fewer than <paramref name="cap"/> (<see cref="SettlerSupplies.UpdateCaps"/> works the cap out).
    /// </summary>
    public void UpdateCap(int cap)
    {
        Cap = cap;
        MayMake = _settlers.Count(settler => settler.Player == _player && settler.Activity is not Freed) < cap;
    }

    /// <summary>
    /// The supply's turn in a pass, after the objects' turn: the clock units since its last turn come off the countdown, and each
    /// period that has passed makes one settler. A try that makes no knight still passes its period and feeds the accumulator.
    /// </summary>
    public void Turn()
    {
        if (!Running)
        {
            return;
        }

        var elapsed = ClockUnits.Since(_clock.Now, LastClock);
        LastClock = _clock.Now;
        var left = Countdown;
        Countdown = (ushort)(left - elapsed);
        if (elapsed <= left)
        {
            return;
        }

        bool carried;
        do
        {
            var accumulator = KnightAccumulator;
            KnightAccumulator = (ushort)(accumulator + KnightStep);
            if (accumulator + KnightStep > ushort.MaxValue)
            {
                KnightsOwed = Math.Min(KnightsOwed + 1, MostKnightsOwed);
            }

            MakeSettler();
            var countdown = Countdown;
            Countdown = (ushort)(countdown + Period);
            carried = countdown + Period > ushort.MaxValue;
        } while (!carried);
    }

    // One try (Settler_CreateInStorage, 0x44333d, with its caller 0x428a75). A settler without a job waits in the storage the pick names, on the
    // node of
    // that storage's building, stamped with the clock. With a knight owed and a sword and a shield in that storage, it is made a knight at once.
    // The storage gives up one of each. The try makes nothing where the cap bars it, the table is full, or the player has no storage that
    // qualifies.
    // The knight then stays owed.
    void MakeSettler()
    {
        if (!MayMake || _settlers.IsFull)
        {
            return;
        }

        var knightTry = KnightsOwed > 0;
        // A knight try that finds no storage with both weapons goes through the storages again without that condition (0x4434f3).
        if ((Pick(knightTry) ?? (knightTry ? Pick(false) : null)) is not { } home)
        {
            return;
        }

        var building = _buildings[home.BuildingSlot];
        var settler = new Settler(
            new Jobless(),
            _player,
            building.X,
            building.Y,
            _clock.Now,
            new WaitsInCastle { Storage = home.Slot }
        );
        var slot = _settlers.Add(settler);
        _history.FillSettler(slot);
        home.JoblessCount++;
        if (knightTry && HoldsWeapons(home))
        {
            settler.TakeUp(NewKnight);
            _players.KnightMade(settler.Player);
            home.Take(Good.Sword);
            home.Take(Good.Shield);
            home.JoblessCount--;
            KnightsOwed--;
        }

        _history.RecordSettler(slot, EventType.SettlerMade, Cause.Settlers);
    }

    static bool HoldsWeapons(StorageItem item) => item.Count(Good.Sword) > 0 && item.Count(Good.Shield) > 0;

    // The storage of the player in slot order whose new-settler bar is clear (and, in a knight try, that holds a sword and a shield). It is the
    // first
    // with no settler without a job, else the one with the fewest, the first of equals (0x443465 to 0x4434d6). The count is a 16-bit word.
    StorageItem? Pick(bool knightTry)
    {
        StorageItem? best = null;
        var fewest = (int)ushort.MaxValue;
        foreach (var item in _storages.OfPlayer(_player))
        {
            if (item.BarsNewSettlers || (knightTry && !HoldsWeapons(item)))
            {
                continue;
            }

            var jobless = item.JoblessCount;
            if (jobless == 0)
            {
                return item;
            }

            if (jobless < fewest)
            {
                fewest = jobless;
                best = item;
            }
        }

        return best;
    }
}
