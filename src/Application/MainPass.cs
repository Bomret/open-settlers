using System;
using System.Collections.Generic;

namespace OpenSettlers.Application;

/// <summary>
/// One pass of the original's main loop for the item tables (ADR 0005): the clock step, the scan that clears the retry bits
/// (<c>0x428728</c>), the objects' turn, the phase step (<c>0x4291c2</c>), then the slices of the flag table (<c>0x46414d</c>,
/// the carriers' requests only), the building table (<c>0x42cb2d</c>), and the settler table (<c>0x42f3d9</c>); at the last phase of the
/// cycle, where one is given, the player check (<c>0x42abac</c>, the emergency program) and the castle's hand-out of goods (<c>0x42965c</c>). Where the game runs it, the settler supply turns after
/// the objects' turn, as the end of <c>0x4286d8</c> runs <c>Player_MakeSettlers</c>. The original's other passes (the players' other
/// timers, the sound) are not ported.
/// </summary>
public sealed class MainPass(
    GameClock clock,
    RuleTables tables,
    Map map,
    FlagTable flags,
    SettlerTable settlers,
    BuildingTable buildings,
    GameHistory history,
    Causes causes,
    TablePass tablePass,
    CarrierBehavior carriers,
    HutWork hut,
    Removal removal,
    CastleRoster roster,
    SitePass sites,
    IReadOnlyList<JobRules> modules,
    StorageDistribution? distribution = null,
    SettlerSupplies? supplies = null,
    PlayerBlocks? players = null,
    IRandomDraws? draws = null,
    EmergencyCheck? emergency = null,
    Func<int, int>? ownedNodes = null
)
{
    // The phases from this one on run no item table.
    const int TablePhases = 32;

    // The per-player update of the phases 0 to 31 is skipped while the flag table's count (Table70_Count, +0x25e) is this or more (0x42920e to
    // 0x429221). The executor's own surveys run at any count.
    const int FlagLimit = 50;

    // The original's game start takes the flag table's first slot for a dummy (0x421530), which its count holds and the engine's table lacks. The
    // count is the high-water mark of the slots: it is 50 once 49 slots are in use up to the last flag, free ones between them included.
    const int DummyFlags = 1;

    // Made at the first pass that reaches phase 33, so the executor's entry is the one the game set.
    ComputerPhases? _computerPhases;

    /// <summary>The phase the last pass ran, 0 to 32, or 0 to 48 in a game with a computer player.</summary>
    public int Phase { get; private set; }

    /// <summary>
    /// The survey's entry (<c>Ai_PhaseUpdate</c>, <c>0x429580</c>), called with a computer player in the per-player update of phases 0 to 31
    /// (the player <c>phase &amp; 3</c>) while fewer than 49 slots are in use up to the last flag. The game's factory sets it to <see cref="ComputerOpponent.Survey"/>; the default does nothing and draws nothing.
    /// </summary>
    public Action<int> Survey { get; init; } = _ => { };

    /// <summary>
    /// The executor's entry (<c>0x46986d</c>), called with the computer player whose draw in phases 33 to 48 was below its threshold. The
    /// original's entry returns at once while the clock step is 0, a pause the engine skips (ADR 0012); the game's factory sets it to the
    /// executor's <c>Turn</c>; the default does nothing.
    /// </summary>
    public Action<int> Executor { get; init; } = _ => { };

    /// <summary>
    /// The building the next scan of the retry bits starts at: the scan runs over a window of buildings from a cursor that
    /// wraps at the end of the table.
    /// </summary>
    public int ScanCursor { get; private set; }

    /// <summary>
    /// Whether each pass gives every settler in an activity that takes it (<see cref="Activity.TakesEveryPassTurn"/>) one more turn after
    /// the slices, as the original's view
    /// pass (<c>0x42f4f1</c>) does for the settlers in view. Off, a settler takes a turn only in its slice, every 16 or 17
    /// passes, as in the original's passes without a view.
    /// </summary>
    public bool EveryPassTurns { get; init; }

    /// <summary>The next pass goes on from the phase and the scan cursor of the state of a game.</summary>
    internal void Restore(int phase, int scanCursor)
    {
        Phase = phase;
        ScanCursor = scanCursor;
    }

    /// <summary>Runs one pass.</summary>
    public void Run()
    {
        clock.Advance();
        ClearRetryBits();
        carriers.ClearFlagRetryBits();
        hut.ObjectPass();
        foreach (var module in modules)
        {
            module.Pass();
        }

        supplies?.Turn();
        players?.StepCountdowns();
        Phase = (Phase + 1) % (players?.PhaseCount ?? PlayerBlocks.PhasesOfAGame);
        if (
            Phase < TablePhases
            && flags.Count + DummyFlags < FlagLimit
            && players is { } computers
            && computers.IsComputer(Phase & 3)
        )
        {
            // The per-player update of phases 0 to 31 (Sim_StepPhase, 0x4291c2): the survey runs for the computer player of the phase.
            Survey(Phase & 3);
        }

        if (Phase > TablePhases)
        {
            // The routines of phases 33 to 48: the pass may end in a different phase, 0 where the cycle wrapped.
            _computerPhases ??= new ComputerPhases(
                players!,
                draws ?? throw new InvalidOperationException("A game with a computer player draws."),
                Executor
            );
            Phase = _computerPhases.Run(Phase);
        }

        if (Phase == TablePhases)
        {
            // The phase routine (0x42965c) at the last phase of the cycle: the players' morale (0x42b18d), the player's settler cap,
            // then the players' settler caps, then the castles' goods go out to the requests.
            players?.StepMorale(map.Resource1Total);
            supplies?.UpdateCaps();
            players?.DecayGoalTimers(clock.Now, ownedNodes ?? (_ => 0));
            emergency?.Run();
            distribution?.Run();
        }

        if (Phase < TablePhases)
        {
            tablePass.Run(
                Phase,
                () => carriers.FlagPass(Phase),
                (slot, building) =>
                {
                    if (building.IsDemolishing)
                    {
                        removal.Burn(slot, building);
                    }
                    else if (building.Site is not null)
                    {
                        sites.Turn(building);
                    }
                    else
                    {
                        roster.HandleBuilding(building);
                        foreach (var module in modules)
                        {
                            module.Turn(building);
                        }
                    }
                }
            );
        }

        if (!EveryPassTurns)
        {
            return;
        }

        // 0x42f4f1 gives each settler in view one more turn every pass; the engine gives it to every settler in an activity
        // the view draws (Activity.IsDrawn), so the figure on the screen does not stall between the slice turns, to the
        // castle's settler, so the castle grows a little each pass, and to the searching geologist, so he does not wait
        // on his flag between the slice turns. The simulation does not depend on the view. The other activities keep
        // the slice turns alone.
        for (var slot = 0; slot < settlers.Count; slot++)
        {
            if (settlers[slot].TakesEveryPassTurn)
            {
                tablePass.Visit(slot);
            }
        }
    }

    // 0x428728: each pass clears the request-failed mark of a window of buildings from a cursor that wraps at the end of
    // the table, and stops after 10 buildings that had the mark set. A request that found no worker is made again
    // when its building's turn comes after that.
    void ClearRetryBits()
    {
        var count = buildings.Count;
        if (count == 0)
        {
            return;
        }

        if (count <= ScanCursor)
        {
            ScanCursor = 0;
        }

        var window = Math.Min(count - ScanCursor, tables.ScanWindow(map.Size.Value));
        var left = 10;
        for (var i = 0; i < window; i++)
        {
            var building = buildings[ScanCursor];
            var had = building.RequestFailed;
            building.RequestFailed = false;
            if (had)
            {
                history.RecordBuilding(ScanCursor, EventType.RetryBitsCleared, causes.OfBuilding(ScanCursor));
            }

            if (had && --left == 0)
            {
                return;
            }

            ScanCursor++;
        }
    }
}
