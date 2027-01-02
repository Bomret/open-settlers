using System.Collections.Immutable;
using OpenSettlers.Domain;

namespace OpenSettlers.Application;

/// <summary>
/// The full state of a game between two ticks, as <see cref="Game.State"/> takes it (ADR 0030): ids and values only, so the game goes on without changing
/// it. A game built from it goes on exactly as the one it came from.
/// Of the history it holds the fill counts of the thing IDs, and no event or cause (INV-0007).
/// </summary>
public sealed record GameState
{
    /// <summary>What the game was started with.</summary>
    public required StartParameters Start { get; init; }

    /// <inheritdoc cref="Game.TickCount"/>
    public required long TickCount { get; init; }

    /// <summary>The game clock (<see cref="GameClock.Now"/>).</summary>
    public required ushort Clock { get; init; }

    /// <inheritdoc cref="Game.RandomState"/>
    public required RandomGenerator Generator { get; init; }

    /// <summary>The map with every node.</summary>
    public required MapState Map { get; init; }

    /// <summary>The building table: every slot in order, the free ones too.</summary>
    public required ImmutableArray<BuildingState> Buildings { get; init; }

    /// <summary>The flag table: every slot in order, the free ones too.</summary>
    public required ImmutableArray<FlagState> Flags { get; init; }

    /// <summary>The roads in the order of the road network.</summary>
    public required ImmutableArray<Road> Roads { get; init; }

    /// <summary>The settler table: every slot in order, the free ones too.</summary>
    public required ImmutableArray<SettlerState> Settlers { get; init; }

    /// <summary>The storage table.</summary>
    public required StorageTableState Storages { get; init; }

    /// <summary>The players' blocks.</summary>
    public required PlayersState Players { get; init; }

    /// <summary>The settler supply of each player by its number; empty in a game that runs none.</summary>
    public required ImmutableArray<SupplyState> Supplies { get; init; }

    /// <summary>The number of nodes each player owns (<see cref="Game.OwnedNodes"/>), by its number.</summary>
    public required ImmutableArray<int> OwnedNodes { get; init; }

    /// <inheritdoc cref="Game.OccupiedMovementSlots"/>
    public required ImmutableArray<(int Index, int Slot)> OccupiedNodes { get; init; }

    /// <inheritdoc cref="Game.HutPassState"/>
    public required (ushort Stamp, ushort Timer, int X, int Y, ushort Decay) ObjectPass { get; init; }

    /// <inheritdoc cref="Game.PassPhase"/>
    public required int PassPhase { get; init; }

    /// <inheritdoc cref="Game.PassScanCursor"/>
    public required int PassScanCursor { get; init; }

    /// <inheritdoc cref="Game.CarrierFlagCursor"/>
    public required int CarrierFlagCursor { get; init; }

    /// <summary>The statistics and the winner.</summary>
    public required StatisticsState Statistics { get; init; }

    /// <summary>The commands waiting for their tick, in the order of the queue.</summary>
    public required ImmutableArray<Command> WaitingCommands { get; init; }

    /// <inheritdoc cref="Game.AppliedCommands"/>
    public required ImmutableArray<Command> AppliedCommands { get; init; }

    /// <summary>How often each slot was filled: the part of the thing IDs that no table holds.</summary>
    public required ThingFills Fills { get; init; }
}
