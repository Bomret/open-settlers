using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using OpenSettlers.Application.Computer;
using OpenSettlers.Application.Storage;
using OpenSettlers.Domain.Computer;
using OpenSettlers.Domain.Transport;

namespace OpenSettlers.Saves;

/// <summary>
/// The range of every whole number a state holds, by the record and the member that hold it. A slot lies in its table and a coordinate on the map, because
/// a rule that meets another value stops the game with an error at some later tick. The game also keeps slots of things that are gone, which can lie past
/// the end of a table, and the rules check those before they use them. A number that no rule uses to find something has no bound: a doubtful bound would
/// refuse a good save.
/// </summary>
/// <param name="state">The state whose tables and map bound its slots and coordinates.</param>
sealed class StateRanges(GameState state)
{
    delegate (long Low, long High) Range(StateRanges of, object holder);

    static readonly Range Any = (_, _) => (long.MinValue, long.MaxValue);
    static readonly Range Count = (_, _) => (0, long.MaxValue);
    static readonly Range Byte = (_, _) => (0, byte.MaxValue);
    static readonly Range Word = (_, _) => (0, ushort.MaxValue);
    static readonly Range Player = (_, _) => (0, Application.Military.Territory.Players - 1);
    static readonly Range Column = (of, _) => (0, of._size.Width - 1);
    static readonly Range Row = (of, _) => (0, of._size.Height - 1);
    static readonly Range NodeIndex = (of, _) => (0, of.Nodes - 1);
    static readonly Range Height = UpTo(Node.MaxHeight);
    static readonly Range Building = (of, _) => (0, of.Buildings - 1);

    // 0 stands for no building too, so it is right where none stands yet.
    static readonly Range BuildingOr0 = (of, _) => (0, Math.Max(0, of.Buildings - 1));
    static readonly Range Flag = (of, _) => (0, of.Flags - 1);
    static readonly Range Settler = (of, _) => (0, of.Settlers - 1);

    // A thing that left its table, which can have become shorter since: any slot the table can ever hold. No rule reads such a slot without a check. A
    // building stands on a node of its own, and a storage in a building of its own.
    static readonly Range FormerSettler = (of, _) => (0, SettlerTable.SizeOf(of._size) - 1);
    static readonly Range FormerFlag = (_, _) => (0, FlagTable.Capacity - 1);
    static readonly Range FormerBuilding = NodeIndex;
    static readonly Range FormerStorage = NodeIndex;

    // The flag a good is bound for. An empty place keeps the destination of the good that left it, and a good that is handed over keeps its own, where the
    // flag goes. Every rule compares a destination or searches the roads for it, and the search gives up a destination that is no flag.
    static readonly Range Destination = FormerFlag;

    // The ranges by "record.member". An entry of a tuple has the name of the member with the tuple, and its place in it.
    static readonly Dictionary<string, Range> ByMember = new()
    {
        // A game at the last tick it counts cannot play on, so the other half of the ticks is left to play.
        ["GameState.TickCount"] = (_, _) => (0, GameTime.MaxTicks / 2),
        ["GameState.OwnedNodes"] = (of, _) => (0, of.Nodes),
        ["GameState.OccupiedNodes.1"] = NodeIndex,
        ["GameState.OccupiedNodes.2"] = Settler,
        ["GameState.ObjectPass.3"] = Column,
        ["GameState.ObjectPass.4"] = Row,
        ["GameState.PassPhase"] = (_, holder) =>
            (0, ((GameState)holder).Start.Setup.Players.Any(player => player.Computer is not null) ? 48 : 32),
        // A scan stops behind the last thing of its table, which can go in the same tick. The next scan starts anew where its cursor lies past the end.
        ["GameState.PassScanCursor"] = (of, _) => (0, of.Nodes),
        ["GameState.CarrierFlagCursor"] = UpTo(FlagTable.Capacity),
        ["StartParameters.StockLevel"] = Byte,
        ["StartParameters.SettlerRate"] = Byte,
        ["GameStart.MoraleShare"] = Word,
        ["PlayerSetup.Player"] = Player,
        ["Character.Value"] = (_, _) => (Character.First, Character.Last),
        ["Intelligence.Value"] = UpTo(Intelligence.Highest),
        ["MapState.Resource1Total"] = Any,
        ["BuildingState.X"] = OrNone(Column),
        ["BuildingState.Y"] = OrNone(Row),
        ["BuildingState.Flag"] = (of, holder) =>
            ((BuildingState)holder) switch
            {
                // A free slot has no flag.
                { Type.IsNone: true } => (-1, -1),
                // The flag of a building that burns can have gone with it, and no rule takes a building that burns to its flag.
                { IsDemolishing: true } => FormerFlag(of, holder),
                _ => Flag(of, holder),
            },
        ["BuildingState.Player"] = Player,
        ["BuildingState.Asked"] = FormerSettler,
        ["BuildingState.EnemyDistance"] = UpTo(MilitarySetting.Lines - 1),
        ["BuildingState.Worker"] = Settler,
        ["BuildingState.Knights"] = Settler,
        ["BuildingState.KnightsComing"] = Count,
        ["BuildingState.FillLow"] = Byte,
        ["BuildingState.FillHigh"] = Byte,
        ["BuildingState.BoatProgress"] = UpTo(7),
        ["BuildingSite.Planks"] = Byte,
        ["BuildingSite.Stones"] = Byte,
        ["BuildingSite.TargetHeight"] = Height,
        ["FlagState.X"] = OrNone(Column),
        ["FlagState.Y"] = OrNone(Row),
        ["FlagState.Player"] = Player,
        ["LengthClass.Value"] = UpTo(RuleTables.RoadCapacityCount - 1),
        ["FlagSideState.Carriers"] = Count,
        ["FlagSideState.WaitingPlace"] = UpTo(7),
        ["FlagPlaceState.Destination"] = Destination,
        ["GoodClass.Class"] = UpTo(7),
        ["Road.FromSlot"] = Flag,
        ["Road.ToSlot"] = Flag,
        ["SettlerState.Player"] = Player,
        ["SettlerState.Frame"] = Byte,
        ["SettlerState.X"] = Column,
        ["SettlerState.Y"] = Row,
        ["StorageTableState.Limit"] = Count,
        ["StorageItemState.Player"] = Player,
        ["StorageItemState.Slot"] = OfStorage((of, _) => (0, of.Storages - 1), FormerStorage),
        ["StorageItemState.BuildingSlot"] = OfStorage(Building, FormerBuilding),
        ["StorageItemState.FlagSlot"] = OfStorage(Flag, FormerFlag),
        ["StorageItemState.LeavingCount"] = Count,
        ["StorageItemState.Waiting"] = UnlessFallen(Settler, FormerSettler),
        ["StorageItemState.Stock"] = Count,
        ["OutstandingSlot.Destination"] = Destination,
        ["PlayerState.Strength"] = Any,
        ["PlayerState.KnightsAt"] = Any,
        ["PlayerState.GoldInBuildings"] = Any,
        ["PlayerState.GoldRoom"] = Any,
        ["PlayerState.CastleGold"] = Any,
        ["PlayerState.JoblessCountdown"] = Any,
        ["PlayerState.StrengthRatio"] = Any,
        ["PlayerState.GoldTotal"] = Any,
        ["PlayerState.CastleSettler"] = OrNone(FormerSettler),
        ["PlayerState.Defenders"] = Any,
        ["PlayerState.Military"] = UpTo(MilitarySetting.MaxDefenders),
        ["PlayerState.ExecutorState"] = UpTo(ComputerExecutor.Rotating),
        ["Morale.Value"] = Word,
        ["Castle.X"] = Column,
        ["Castle.Y"] = Row,
        ["Castle.Height"] = Height,
        ["EmergencyProgramState.Timer"] = Any,
        ["EmergencyProgramState.OwedPlanks"] = Any,
        ["EmergencyProgramState.OwedStones"] = Any,
        ["EmergencyProgramState.FirstWoodcutter"] = BuildingOr0,
        ["EmergencyProgramState.FirstSawmill"] = BuildingOr0,
        ["EmergencyProgramState.FirstStonecutter"] = BuildingOr0,
        ["CountdownState.First"] = Word,
        ["CountdownState.Second"] = Word,
        ["CountdownState.Surge"] = Word,
        ["OpponentState.ScanCursor"] = NodeIndex,
        ["OpponentState.Captured.1"] = Column,
        ["OpponentState.Captured.2"] = Row,
        ["GoalEntry.X"] = Column,
        ["GoalEntry.Y"] = Row,
        ["SiteEntry.X"] = Column,
        ["SiteEntry.Y"] = Row,
        ["RoadSearchState.Mode"] = Any,
        ["RoadSearchState.Limit"] = Any,
        ["RoadSearchState.Threshold"] = Any,
        ["RoadSearchState.Refill"] = Any,
        ["RoadSearchState.Result"] = Any,
        ["RoadSearchState.Stamped.1"] = OrNone(Column),
        ["RoadSearchState.Stamped.2"] = OrNone(Row),
        ["RoadSearchState.Far.1"] = OrNone(Column),
        ["RoadSearchState.Far.2"] = OrNone(Row),
        ["SupplyState.KnightsOwed"] = Any,
        ["SupplyState.Cap"] = Any,
        ["StatisticsState.Winner"] = Player,
        ["StatisticsState.SharePositions"] = UpTo(Statistics.ShareEntries - 1),
        ["StatisticsState.ShareCountdowns"] = Any,
        ["StatisticsState.ProductionPosition"] = UpTo(Statistics.ProductionEntries - 1),
        ["ThingFills.Settlers"] = Count,
        ["ThingFills.Buildings"] = Count,
        ["ThingFills.Flags"] = Count,
        // The game judges a command when its tick comes: one with a player, a kind, a node, or a value of none does nothing.
        ["Command.Tick"] = (_, _) => (0, GameTime.MaxTicks),
        ["Command.Player"] = Any,
        ["Command.Kind"] = Any,
        ["Command.X"] = Any,
        ["Command.Y"] = Any,
        ["Command.Directions"] = UpTo(Direction.Count - 1),
        ["Command.Stock"] = Count,
        ["Command.Value"] = Any,
        ["Command.Word"] = Any,
        // The activities, errands, and trips.
        ["Residue.Mode"] = Any,
        ["Residue.Target"] = Any,
        ["Residue.Heading"] = Any,
        ["Residue.Next"] = Any,
        ["Heading.Value"] = (_, _) => (-Direction.Count, Direction.Count - 1),
        ["ToBuilding.At"] = Flag,
        ["ToFlag.At"] = Flag,
        ["ToRoad.At"] = Flag,
        ["ToStorage.Target"] = Flag,
        ["Load.Destination"] = Destination,
        ["Trip.Memory"] = Any,
        ["WaitsInCastle.Storage"] = (of, _) => (0, Math.Max(0, of.Storages - 1)),
        ["Walks.Tries"] = Any,
        ["WalksRoad.Waits"] = Any,
        ["Door.TimeLeft"] = Any,
        ["Builds.Site"] = Building,
        ["Builds.Materials"] = Byte,
        ["Builds.Blows"] = Any,
        ["Digs.Pass"] = UpTo(15),
        ["Digs.Target"] = Any,
        ["Digs.Node"] = UpTo(Direction.Count),
        ["Digs.Phase"] = UpTo(3),
        ["Converts.Phase"] = (_, holder) => (0, ((Converts)holder).Recipe.Stretches.Length),
        ["Grinds.Phase"] = UpTo(4),
        ["Smelts.Phase"] = UpTo(2),
        ["Smelts.Remaining"] = Any,
        ["MakesBoats.Stroke"] = UpTo(8),
        ["MakesTools.Stroke"] = UpTo(3),
        ["MakesWeapons.Stroke"] = UpTo(6),
        ["TestsGround.Memory"] = Any,
        ["Mines.Phase"] = UpTo(10),
        ["Bakes.Phase"] = UpTo(2),
        ["TendsPigs.Phase"] = UpTo(6),
        ["StepsOutWithGood.Destination"] = Destination,
        ["PutsDownGood.Destination"] = Destination,
        ["Cuts.Count"] = UpTo(5),
        ["Cuts.Memory"] = Any,
        ["Plants.Memory"] = Any,
        ["TendsField.Memory"] = Any,
        ["CutsStone.Phase"] = UpTo(2),
        ["CutsStone.Quarter"] = Any,
        ["Fishes.Turns"] = Any,
        ["Fishes.Casts"] = Any,
        ["SearchesHome.FarEndMark"] = Any,
        ["KnightInside.Previous"] = FormerSettler,
        ["RawState.StateCode"] = Any,
        ["WaitsAtFlag.Flag"] = Flag,
        ["AttackerAwaits.Defender"] = Settler,
        ["AttackerWon.Defender"] = FormerSettler,
        ["Fights.Opponent"] = Settler,
        ["Fights.Position"] = UpTo((FightBlows.Sequences * FightBlows.RowSize) - 1),
        // Until the first blow the knight holds what the byte held before, and no rule reads it.
        ["Fights.Blow"] = Any,
        ["WalkerInFight.StateCode"] = (_, _) => (0x36, 0x3f),
        ["WalkerInFight.Word"] = Word,
        ["MetInFight.StateCode"] = (_, _) => (0x37, 0x39),
        ["MetInFight.Direction"] = UpTo(Direction.Count - 1),
        ["MetInFight.Walker"] = Settler,
        ["WonField.Walker"] = FormerSettler,
    };

    readonly MapSize _size = state.Map.Size;
    readonly ImmutableArray<StorageItemState> _outside = state.Storages.Outside;
    readonly ImmutableArray<StorageItemState?> _storages = state.Storages.Items;

    /// <summary>The names of the members with a range, each as the record and the member.</summary>
    public static IReadOnlyCollection<string> Members => ByMember.Keys;

    int Nodes => _size.Width * _size.Height;

    int Buildings => state.Buildings.Length;

    int Flags => state.Flags.Length;

    int Settlers => state.Settlers.Length;

    int Storages => _storages.Length;

    /// <summary>Whether the number lies in the range of its member; true for a member without a range, whose type is its bound.</summary>
    /// <param name="member">The record and the member that hold the number.</param>
    /// <param name="holder">The record.</param>
    /// <param name="number">The number.</param>
    public bool Holds(string member, object holder, long number)
    {
        if (!ByMember.TryGetValue(member, out var range))
        {
            return true;
        }

        var (low, high) = range(this, holder);

        return number >= low && number <= high;
    }

    static Range UpTo(int most) => (_, _) => (0, most);

    // -1 stands for nothing, as in a free slot of a table.
    static Range OrNone(Range range) => (of, holder) => range(of, holder) with { Low = -1 };

    // The store of a player outside every storage has no slot, no building, and no flag, and a storage has all three.
    static Range OfStorage(Range standing, Range fallen) =>
        (of, holder) =>
            of._outside.Any(store => ReferenceEquals(store, holder))
                ? (-1, -1)
                : UnlessFallen(standing, fallen)(of, holder);

    // The item a fallen castle left is in no list of stores, and it keeps the slots it had.
    static Range UnlessFallen(Range standing, Range fallen) =>
        (of, holder) =>
            of._storages.Concat(of._outside).Any(store => ReferenceEquals(store, holder))
                ? standing(of, holder)
                : fallen(of, holder);
}
