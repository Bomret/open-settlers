using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Tests;

// The save of a game in which nothing stands yet: the smallest state a game has.
static class PlainSaves
{
    public static Save Save(RuleTables tables, string name = "a game", long ticks = 375) =>
        new()
        {
            Name = name,
            WorldNumber = "1234567812345634",
            State = State(tables, ticks),
        };

    public static GameState State(RuleTables tables, long ticks = 375) =>
        new()
        {
            Start = new StartParameters
            {
                StockLevel = 20,
                EveryPassTurns = false,
                HandsOutGoods = true,
                SettlerSupply = false,
                SettlerRate = 20,
                Setup = GameStart.Default,
            },
            TickCount = ticks,
            Clock = (ushort)(ticks * 8),
            Generator = Generator,
            Map = new MapState
            {
                Size = MapSize.Offered[0],
                Nodes = [.. Enumerable.Repeat(new Node { Upper = Terrain.Lowland, Lower = Terrain.Lowland }, 32 * 32)],
                Generator = Generator,
                Resource1Total = 0,
            },
            Buildings = [],
            Flags = [],
            Roads = [],
            Settlers = [],
            Storages = new StorageTableState
            {
                Items = [],
                Outside = [.. Enumerable.Range(0, Territory.Players).Select(NoStorage)],
                Limit = 40,
            },
            Players = new PlayersState
            {
                DecayClock = 0,
                Blocks = [.. Enumerable.Range(0, Territory.Players).Select(_ => Player)],
            },
            Supplies = [],
            OwnedNodes = [0, 0, 0, 0],
            OccupiedNodes = [],
            ObjectPass = (0, 0, 0, 0, 0),
            PassPhase = 0,
            PassScanCursor = 0,
            CarrierFlagCursor = 0,
            Statistics = new StatisticsState
            {
                Winner = null,
                SharesStamp = 0,
                GoodsStamp = 0,
                SharePositions = [0, 0, 0, 0],
                ShareCountdowns = [0, 0, 0],
                ProductionPosition = 0,
                Shares = [.. new byte[Territory.Players * 4 * 4 * Statistics.ShareEntries]],
                Made = tables.Catalog.Goods.ToImmutableDictionary(
                    good => new Good { Name = good.Name },
                    _ => ImmutableArray.Create(new byte[Territory.Players])
                ),
                Production = tables.Catalog.Goods.ToImmutableDictionary(
                    good => new Good { Name = good.Name },
                    _ => ImmutableArray.Create(new byte[Territory.Players * Statistics.ProductionEntries])
                ),
            },
            WaitingCommands = [],
            AppliedCommands = [],
            Fills = new ThingFills
            {
                Settlers = [],
                Buildings = [],
                Flags = [],
            },
        };

    static RandomGenerator Generator =>
        new()
        {
            W0 = 1,
            W1 = 2,
            W2 = 3,
        };

    static PlayerState Player =>
        new()
        {
            Weight = 0,
            Strength = 0,
            KnightsAt = [0, 0, 0, 0, 0],
            GoldInBuildings = 0,
            GoldRoom = 0,
            CastleGold = 0,
            JoblessCountdown = 0,
            Morale = new Morale { Value = Morale.NoGold },
            StrengthRatio = 0,
            GoldTotal = 0,
            MoraleAdjustment = 0,
            CastleSettler = -1,
            FreedCastleItem = null,
            Defenders = 0,
            Military = MilitarySetting.All.ToImmutableDictionary(setting => setting, _ => 1),
            Distribution = DistributionSetting.All.ToImmutableDictionary(
                entry => entry.Setting,
                _ => DistributionSetting.WordOfStep(10)
            ),
            ExecutorState = 0,
            Castle = null,
            Emergency = new EmergencyProgramState
            {
                Over = true,
                PlankShortage = false,
                StoneShortage = false,
                WoodcutterReady = false,
                SawmillReady = false,
                StonecutterReady = false,
                Restricted = false,
                Timer = 0,
                OwedPlanks = 0,
                OwedStones = 0,
                FirstWoodcutter = 0,
                FirstSawmill = 0,
                FirstStonecutter = 0,
            },
            Countdowns = new CountdownState
            {
                First = 0,
                Second = 0,
                Surge = 0,
                SurgeRuns = false,
                SurgeEarly = false,
                SurgeLate = false,
            },
            Opponent = null,
        };

    static StorageItemState NoStorage(int player) =>
        new()
        {
            Player = player,
            Slot = -1,
            BuildingSlot = -1,
            FlagSlot = -1,
            JoblessCount = 0,
            GoodsSwitch = SwitchMode.Accept,
            SettlersSwitch = SwitchMode.Accept,
            LeavingCount = 0,
            FirstOutstanding = default,
            SecondOutstanding = default,
            Waiting = [],
            Stock = [],
        };
}
