using System;

namespace OpenSettlers.Application.Jobs;

/// <summary>
/// The shared parts a job rules module is built from (ADR 0016): the same instances go to every module, so the modules act on one game.
/// </summary>
public sealed record JobParts
{
    /// <summary>The settlers' ground: the clock, the timer, the nodes, the change of activity, and the tables.</summary>
    public required SettlerMovement Movement { get; init; }

    /// <summary>The building table.</summary>
    public required BuildingTable Buildings { get; init; }

    /// <summary>The flag table.</summary>
    public required FlagTable Flags { get; init; }

    /// <summary>The history a module records its changes in (no rule reads it).</summary>
    public required GameHistory History { get; init; }

    /// <summary>The random generator.</summary>
    public required IRandomDraws Draws { get; init; }

    /// <summary>Lays a good on a place of a flag: the flag slot, the place, and the good.</summary>
    public required Action<int, int, Good> LayGood { get; init; }

    /// <summary>
    /// The states the workers who go out from a building share: the step from a flag into the building (the turn of state 6), the step
    /// from a building onto its flag (the turn of state 7), and the generic arrival at the end of a free walk home (<c>0x4385ab</c>). The
    /// modules record their changes and lay their goods through it.
    /// </summary>
    public required HutWork Hut { get; init; }

    /// <summary>
    /// The distribution settings of each player (<see cref="PlayerBlocks.Distribution"/>), which the rules of the buildings that ask for
    /// goods read the rank base of a request from, by the building's player.
    /// </summary>
    public required DistributionSettings[] Settings { get; init; }

    /// <summary>The territory, which a knight's arrival in a military building updates; null in a bench that builds no knights' rules.</summary>
    public Territory? Territory { get; init; }

    /// <summary>The removal, whose take-down a capture of a building runs (<see cref="Removal.HandOver"/>); null in a bench that builds no knights' rules.</summary>
    public Removal? Removal { get; init; }

    /// <summary>The settler table, which a fight reads the opponent from and frees the slot of its dying figure in; null in a bench that builds no knights' rules.</summary>
    public SettlerTable? Settlers { get; init; }

    /// <summary>The player blocks, whose counts of knights a promotion moves; null in a bench that builds no knights' rules.</summary>
    public PlayerBlocks? Players { get; init; }
}
