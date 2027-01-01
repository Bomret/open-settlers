using System.Collections.Immutable;

namespace OpenSettlers.Domain.Buildings;

/// <summary>
/// The whole state of a <see cref="Building"/>, or of a free slot (<see cref="Building.Free"/>), as values: <see cref="Building.State"/> takes it and a
/// new building is built from it.
/// </summary>
public sealed record BuildingState
{
    /// <inheritdoc cref="Building.Type"/>
    public required BuildingType Type { get; init; }

    /// <inheritdoc cref="Building.X"/>
    public required int X { get; init; }

    /// <inheritdoc cref="Building.Y"/>
    public required int Y { get; init; }

    /// <inheritdoc cref="Building.Flag"/>
    public required int Flag { get; init; }

    /// <inheritdoc cref="Building.Player"/>
    public required int Player { get; init; }

    /// <inheritdoc cref="Building.Constructing"/>
    public required bool Constructing { get; init; }

    /// <inheritdoc cref="Building.Site"/>
    public required BuildingSite? Site { get; init; }

    /// <inheritdoc cref="Building.RequestFailed"/>
    public required bool RequestFailed { get; init; }

    /// <inheritdoc cref="Building.WorkerOnTheWay"/>
    public required bool WorkerOnTheWay { get; init; }

    /// <inheritdoc cref="Building.Asked"/>
    public required int? Asked { get; init; }

    /// <inheritdoc cref="Building.WorkerMade"/>
    public required bool WorkerMade { get; init; }

    /// <inheritdoc cref="Building.WorkerInside"/>
    public required bool WorkerInside { get; init; }

    /// <inheritdoc cref="Building.IsDemolishing"/>
    public required bool IsDemolishing { get; init; }

    /// <inheritdoc cref="Building.AtWork"/>
    public required bool AtWork { get; init; }

    /// <inheritdoc cref="Building.SecondOfPair"/>
    public required bool SecondOfPair { get; init; }

    /// <inheritdoc cref="Building.MinerOut"/>
    public required bool MinerOut { get; init; }

    /// <inheritdoc cref="Building.EnemyDistance"/>
    public required int EnemyDistance { get; init; }

    /// <inheritdoc cref="Building.UnderAttack"/>
    public required bool UnderAttack { get; init; }

    /// <inheritdoc cref="Building.Worker"/>
    public required int? Worker { get; init; }

    /// <inheritdoc cref="Building.Knights"/>
    public required ImmutableArray<int> Knights { get; init; }

    /// <inheritdoc cref="Building.KnightsComing"/>
    public required int KnightsComing { get; init; }

    /// <inheritdoc cref="Building.Occupied"/>
    public required bool Occupied { get; init; }

    /// <inheritdoc cref="Building.BurnLeft"/>
    public required ushort BurnLeft { get; init; }

    /// <inheritdoc cref="Building.Stamp"/>
    public required ushort Stamp { get; init; }

    /// <inheritdoc cref="Building.FillLow"/>
    public required int FillLow { get; init; }

    /// <inheritdoc cref="Building.FillHigh"/>
    public required int FillHigh { get; init; }

    /// <inheritdoc cref="Building.Progress"/>
    public required ushort Progress { get; init; }

    /// <inheritdoc cref="Building.BoatProgress"/>
    public required int BoatProgress { get; init; }

    /// <summary>The word of the mine's history (<see cref="Domain.Jobs.MineHistory.Word"/>), or null for a building that holds none.</summary>
    public required ushort? MineWord { get; init; }
}
