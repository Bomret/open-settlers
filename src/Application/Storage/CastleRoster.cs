using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Application.Storage;

/// <summary>
/// The settlers of the storages: the castle's 20 first settlers and the turns of settlers while they wait in a storage. It also covers the
/// settler that stands by while the castle is built, the storage's keeper who takes the handed-out goods, and the settler that leaves a
/// storage by its door. It holds the lists of waiting settlers a request takes its worker from, and the building turn that asks the storages
/// for a worker (docs/rules/castle.md, docs/rules/settlers.md, docs/rules/storehouse.md).
/// </summary>
public sealed class CastleRoster(
    SettlerMovement movement,
    SettlerTable settlers,
    BuildingTable buildings,
    FlagTable flags,
    RoadNetwork roads,
    GameHistory history,
    Causes causes,
    IRandomDraws draws,
    GameClock clock,
    StorageTable storages,
    RuleTables tables,
    PlayerBlocks players,
    HutWork hut
) : ICastleRoster
{
    // The jobs of the castle's 20 first settlers in the order of their slots (docs/rules/castle.md): the toolmaker, two geologists, and two
    // miners among them (docs/rules/mining-buildings.md).
    static readonly Job[] CastleJobs =
    [
        new CastleSettler(),
        new Jobless(),
        new Jobless(),
        new Jobless(),
        new Jobless(),
        new Jobless(),
        new Knight(0),
        new Knight(0),
        new Knight(0),
        new Toolmaker(),
        new Woodcutter(),
        new Sawmiller(),
        new Stonecutter(),
        new Digger(),
        new Builder(),
        new Fisher(),
        new Geologist(),
        new Geologist(),
        new Miner(),
        new Miner(),
    ];

    // A fill counter that has overflowed: both fill bytes of the castle read full, as a delivery that carries out of the
    // counter leaves them (docs/rules/goods.md).
    const int FullFill = 0xff;

    // The frame of a settler that waits for a busy node, as the claims of the walk home and of the woodcutter set it.
    const int WaitingFrame = 0x52;

    // The clock units a knight's timer is set to after a promotion and grows by for each draw that does not promote it.
    const ushort KnightTimerStep = 6000;

    // The timer value at and above which adding KnightTimerStep wraps past 16 bits (0x10000 - 6000), which ends the draws.
    const int KnightTimerWraps = 0x10000 - KnightTimerStep;

    // The draws below which a knight of the level 0 to 3 (the jobs 22 to 25) is made a knight of the next level
    // (0x43910b, 0x4391eb, 0x4392cb, 0x4393ab).
    static readonly int[] PromotionLimits = [4000, 2000, 1000, 500];

    /// <summary>Registers the behaviours of the activities the castle's settlers have.</summary>
    public void Register(ActivityRegistry registry)
    {
        registry.Register<WaitsInCastle>((slot, settler, waits) => Idle(slot, settler, waits));
        registry.Register<BuildsCastle>((slot, settler, _) => StandByCastle(slot, settler));
        registry.Register<BuiltCastle>((slot, settler, _) => KeepStorage(slot, settler));
        registry.Register<RawState>((_, _, _) => { });
        registry.Register<Leaving>((slot, settler, _) => Leave(slot, settler));
    }

    // The search of the requests over the flags of the land roads (docs/rules/storehouse.md, "The searches").
    readonly StorageSearch _search = new(flags, roads, storages);

    /// <summary>The slot of the settler that waits in the list of the player's first storage for a job, or null for none.</summary>
    public int? Waiting(int player, Job job) => storages.Of(player).Waiting(job);

    // Empties the list of the settlers that wait in the player's first storage for a job (a test that has the castle run out of settlers).
    internal void ClearWaiting(int player, Job job) => storages.Of(player).ClearWaiting(job);

    /// <summary>
    /// The settler the lists of the player's storages name for a job (the dispatch takes that one, 0x42be63, 0x42b455). Where they name none, it
    /// is the first of the player's settlers of the job that waits in a storage (state 1), or -1. The first storage that has one is the one asked.
    /// </summary>
    public int CastleSettler(int player, Job job)
    {
        foreach (var item in storages.OfPlayer(player))
        {
            if (CastleSettler(item, job) is >= 0 and var found)
            {
                return found;
            }
        }

        return -1;
    }

    // The settler the storage's list names for the job, else the first settler of the job that waits in the storage, or -1.
    int CastleSettler(StorageItem item, Job job)
    {
        if (
            item.Waiting(job) is { } listed
            && settlers[listed] is { Activity: WaitsInCastle } waiting
            && waiting.Job == job
        )
        {
            return listed;
        }

        for (var slot = 0; slot < settlers.Count; slot++)
        {
            if (
                settlers[slot].Job == job
                && settlers[slot].Player == item.Player
                && settlers[slot].Activity is WaitsInCastle { } waits
                && waits.Storage == item.Slot
            )
            {
                return slot;
            }
        }

        return -1;
    }

    // The storage the settler in the slot waits in (state 1), else the first of the player's storages whose list names the settler for the job.
    StorageItem? StorageOf(int player, Job job, int slot) =>
        settlers[slot].Activity is WaitsInCastle waits
            ? storages[waits.Storage]
            : storages.OfPlayer(player).FirstOrDefault(item => item.Waiting(job) == slot);

    /// <summary>
    /// The lists of waiting settlers no longer name the settler in the slot for the job (the dispatch clears the entry). Taking a settler without
    /// a job lowers the count of the storage he waits in (word <c>+0x40</c>).
    /// </summary>
    public void Take(int player, Job job, int slot)
    {
        if (StorageOf(player, job, slot) is not { } from)
        {
            return;
        }

        if (from.Waiting(job) == slot)
        {
            from.Entry(job) = null;
        }

        if (job is Jobless)
        {
            from.JoblessCount--;
        }
    }

    /// <summary>
    /// The first settler without a job, in the order of the player's storages, whose storage holds both tools of a request (a tool that is none
    /// needs no stock), or -1.
    /// </summary>
    public int JoblessWithTools(int player, Good tool, Good secondTool)
    {
        foreach (var item in storages.OfPlayer(player))
        {
            if (
                CastleSettler(item, new Jobless()) is >= 0 and var found
                && (tool.IsNone || item.Count(tool) > 0)
                && (secondTool.IsNone || item.Count(secondTool) > 0)
            )
            {
                return found;
            }
        }

        return -1;
    }

    /// <summary>The settler in the slot was made into a worker by a request (0x42be63). The stock of the storage he waits in gives up the request's
    /// tool.</summary>
    public void TakeTool(int slot, Good tool)
    {
        if (settlers[slot].Activity is WaitsInCastle waits)
        {
            storages[waits.Storage].Take(tool);
        }
    }

    /// <summary>
    /// The castle's building and its 20 first settlers (0x442f0c with 0x44333d): all in the castle, in state 1 but the first,
    /// which stands by while the castle is built. Their time stamp is the clock of the placement. With <paramref name="named"/> the
    /// castle settler is followed by those settlers in their order instead (a layout's castle, <see cref="Command.Settlers"/>).
    /// The building and every settler belong to <paramref name="player"/>.
    /// </summary>
    /// <param name="player">The castle's player.</param>
    /// <param name="x">The castle's column.</param>
    /// <param name="y">The castle's row.</param>
    /// <param name="flag">The slot of the castle's flag.</param>
    /// <param name="named">The settlers a layout's castle names, or null for the 20 first settlers.</param>
    /// <param name="slots">Receives the slots the castle's settlers took in the settler table, in their order.</param>
    /// <returns>The slot the castle's building took in the building table.</returns>
    public int CreateCastleSettlers(
        int player,
        int x,
        int y,
        int flag,
        List<int> slots,
        IReadOnlyList<Job>? named = null
    )
    {
        // The castle's status 0x50: the worker is inside, and bit 4 (at work) has no recovered meaning on a castle.
        var castle = buildings.Add(
            new Building(BuildingType.Castle, x, y, flag, constructing: true)
            {
                Player = player,
                WorkerInside = true,
                AtWork = true,
                FillLow = FullFill,
                FillHigh = FullFill,
            }
        );
        history.FillBuilding(castle);
        foreach (var job in named is null ? CastleJobs : [new CastleSettler(), .. named])
        {
            // The table gives a freed slot before it appends, so the castle's settlers are not always the table's last slots.
            var slot = settlers.Add(
                new Settler(
                    job,
                    player,
                    x,
                    y,
                    clock.Now,
                    job is CastleSettler ? new BuildsCastle() : new WaitsInCastle { Storage = storages.Of(player).Slot }
                )
            );
            history.FillSettler(slot);
            slots.Add(slot);
            if (job is CastleSettler)
            {
                // 0x442f0c keeps the slot of the castle's own settler in the player's word +0x16e, for the castle's take-down.
                players.CastleSettler[player] = slot;
                // It also gives him the castle's node, which he holds until the castle stands (0x43f17a), so nobody leaves before (0x43dd4a).
                movement.Occupy(movement.Map.Index(x, y), slot);
            }

            if (job is Jobless)
            {
                // 0x44333d counts each settler it creates in the item's word +0x40. A settler that takes a job takes it off again.
                storages.Of(player).JoblessCount++;
            }

            if (job is Knight made)
            {
                // 0x44333d counts each knight it creates: the count of its level and the player's strength.
                players.KnightMade(player, made.Level);
            }
        }

        return castle;
    }

    /// <summary>
    /// The handler of a building type (the table at <c>0x42cd1d</c>): a finished building of a type that asks for a worker
    /// (<see cref="RuleTables.WorkerOf"/>) asks for it unless it has one, has one on the way, or its last request failed; the
    /// castle's own handler (<c>0x42e7e0</c>, knights and defence) is ported as far as it keeps the wanted defenders
    /// (<see cref="HandleCastle"/>). A building under construction has the
    /// construction's handler instead (the entries <c>0x21</c> and on of the table go to <c>0x42d55f</c>, <see cref="SitePass"/>).
    /// </summary>
    /// <param name="building">The building whose turn it is.</param>
    public void HandleBuilding(Building building)
    {
        building.WorkerMade = false;
        if (!building.Constructing && tables.Catalog.EntryOf(building.Type) is { KnightRoom: > 0 } military)
        {
            HandleMilitary(building, military);
        }
        else if (!building.Constructing && building.Type == BuildingType.Castle)
        {
            HandleCastle(building);
        }
        else if (!building.Constructing && tables.IsStorage(building.Type))
        {
            HandleStorehouse(building);
        }
        else if (
            tables.WorkerOf(building.Type) is { } request
            && !building.Constructing
            && !(building.RequestFailed || building.WorkerInside || building.WorkerOnTheWay)
        )
        {
            AskForWorker(building, request);
        }
    }

    /// <summary>The request a storehouse makes for its keeper: a carrier, job 0, with no tool (0x42ecc7).</summary>
    public static WorkerRequest KeeperRequest { get; } = new() { Job = new Carrier(), Tool = Good.None };

    // The handler of a storehouse (entry 0xa of 0x42cd1d, 0x42ecc7, docs/rules/storehouse.md). The first turn takes the building's item from
    // the table. A full table refuses that: the building asks again at each turn, and no keeper is asked for. The item holds the building and
    // its flag. The building's fill counter reads full, so that each good handed in is stocked. That turn ends there (0x42ed8d). The turns after
    // ask for the keeper while no worker is inside or on the way. They end in the tail the castle's handler shares (Tail).
    void HandleStorehouse(Building building)
    {
        if (!building.AtWork)
        {
            if (storages.IsFull)
            {
                return;
            }

            storages.Allocate(building.Player).Anchor(buildings.SlotOf(building), building.Flag);
            building.AtWork = true;
            building.FillLow = FullFill;
            building.FillHigh = FullFill;

            // The first turn ends here (0x42ed85 to 0x42ed8d): it runs no tail.
            return;
        }

        if (!(building.WorkerInside || building.WorkerOnTheWay))
        {
            AskForWorker(building, KeeperRequest);
        }

        Tail(building);
    }

    // The tail both storage handlers share (0x42edb9). It asks for a settler where three things hold. A worker is inside, the item holds no settler
    // without a job (the word +0x40), and no switch empties the storage out (the mask 0x0a of the item's byte 1, 0x42ede2). Then the owner's
    // countdown (+0x160) falls. Where it was 0, it starts again at 5 and asks for a settler of job 21 (RequestJobless). The search of that request
    // takes a settler from another storage that holds more than 4. The owner's sum of castle gold takes the gold the item holds (+0x22 of the item,
    // +0x180 of the player's block). The link of the building's node is cleared where it names a settler that stands elsewhere. The countdown
    // +0x174
    // of the castle's handler is its own, before the tail.
    void Tail(Building building)
    {
        if (storages.OfBuilding(buildings.SlotOf(building)) is not { } item)
        {
            return;
        }

        if (
            building.WorkerInside
            && item.JoblessCount == 0
            && item.GoodsSwitch != SwitchMode.EmptyOut
            && item.SettlersSwitch != SwitchMode.EmptyOut
        )
        {
            var countdown = players.JoblessCountdown;
            if (countdown[building.Player]-- == 0)
            {
                countdown[building.Player] = PlayerBlocks.JoblessCountdownStart;
                RequestJobless(building);
            }
        }

        players.CastleGold[building.Player] += item.Count(Good.Gold);
        var node = movement.Map.Index(building.X, building.Y);
        if (
            movement.Occupant(node) is { } occupant
            && settlers[occupant] is var there
            && (there.X != building.X || there.Y != building.Y)
        )
        {
            movement.Release(node);
        }
    }

    // The first castle's handler (0x42e7e0, docs/rules/military-settings.md), as far as it keeps the wanted defenders: the player's
    // wanted count (+0x18a) against the count standing inside (+0x18c). Equal, it exchanges the levels of the best defender and the
    // weakest waiting knight; fewer wanted, it sends the newest defender back to wait; more wanted, it posts the best waiting knight, or
    // makes a jobless settler a knight where the stock holds a sword and a shield. The tail adds the gold the stock holds (the word +0x22
    // of the storage item) to the player's sum of castle gold (+0x180, docs/rules/military-gold.md), in the tail the storehouse's handler shares
    // (Tail). **Not ported:** the countdown (+0x174) that repeats the request for a knight from other storages, which finds none in a game of
    // one storage.
    void HandleCastle(Building building)
    {
        var player = building.Player;
        var storage = storages.Of(player);
        var wanted = players.Military[player].WantedDefenders;
        var current = players.Defenders[player];
        if (wanted == current)
        {
            SwapDefender(building, storage);
        }
        else if (wanted < current)
        {
            ReleaseDefender(building, player);
        }
        else
        {
            PostDefender(building, player, storage);
        }

        Tail(building);
    }

    // The level of a knight as 0x42e7e0 counts it: 1 for the first knight's job, up to 5.
    static int LevelOf(Settler settler) => settler.Job is Knight knight ? knight.Level + 1 : 0;

    // Equal counts: the defender of the highest level (the first of the list from its head, the newest, with the strictly highest level) takes
    // the job of the lowest waiting knight (levels 0 to 3, the words 0x6e to 0x74) and that knight takes its job, where its level is above that
    // knight's by at least one step beyond the first.
    void SwapDefender(Building building, StorageItem storage)
    {
        var best = 0;
        var bestLevel = 0;
        for (var i = building.Knights.Count - 1; i >= 0; i--)
        {
            var level = LevelOf(settlers[building.Knights[i]]);
            if (level > bestLevel)
            {
                bestLevel = level;
                best = building.Knights[i];
            }
        }

        if (bestLevel <= 1)
        {
            return;
        }

        for (var level = 0; level < Knight.LastLevel; level++)
        {
            if (storage.Waiting(new Knight(level)) is not { } waiting)
            {
                continue;
            }

            if (bestLevel < level + 2)
            {
                return;
            }

            storage.ClearWaiting(new Knight(level));
            var defender = settlers[best];
            var other = settlers[waiting];
            var job = defender.Job;
            defender.TakeUp(other.Job);
            other.TakeUp(job);
            var buildingSlot = buildings.SlotOf(building);
            history.RecordSettler(best, EventType.DefendersSwapped, causes.Rule, history.SettlerId(waiting).ToString());
            history.RecordBuilding(buildingSlot, EventType.DefendersSwapped, causes.OfBuilding(buildingSlot));

            return;
        }
    }

    // Fewer wanted: the newest defender (the head of the building's list) waits in the castle again (state 1).
    void ReleaseDefender(Building building, int player)
    {
        if (building.Knights.Count == 0)
        {
            players.Defenders[player]--;

            return;
        }

        var slot = building.Knights[^1];
        building.Knights.RemoveAt(building.Knights.Count - 1);
        movement.Become(settlers[slot], new WaitsInCastle { Storage = storages.Of(player).Slot });
        players.Defenders[player]--;
        var buildingSlot = buildings.SlotOf(building);
        history.RecordSettler(
            slot,
            EventType.DefenderReleased,
            causes.Rule,
            history.BuildingId(buildingSlot).ToString()
        );
        history.RecordBuilding(
            buildingSlot,
            EventType.DefenderReleased,
            causes.OfBuilding(buildingSlot),
            history.SettlerId(slot).ToString()
        );
    }

    // More wanted: the waiting knight of the highest level (the words 0x76 to 0x6e) becomes a defender, timer 6000; with none, a waiting
    // jobless settler becomes a knight of the first level where the stock holds a sword and a shield (the word is cleared either way).
    void PostDefender(Building building, int player, StorageItem storage)
    {
        int? listed = null;
        for (var level = Knight.LastLevel; level >= 0 && listed is null; level--)
        {
            listed = storage.Waiting(new Knight(level));
            storage.ClearWaiting(new Knight(level));
        }

        int slot;
        if (listed is { } knight)
        {
            slot = knight;
            settlers[slot].Timer = KnightTimerStep;
        }
        else
        {
            var jobless = storage.Waiting(new Jobless());
            storage.ClearWaiting(new Jobless());
            if (jobless is not { } made || storage.Count(Good.Sword) == 0 || storage.Count(Good.Shield) == 0)
            {
                return;
            }

            slot = made;
            settlers[slot].TakeUp(new Knight(0));
            players.KnightMade(settlers[slot].Player);
            storage.Take(Good.Sword);
            storage.Take(Good.Shield);
            // 0x42e7e0 takes the settler off the item's word +0x40 with the weapons (+0x36, +0x38).
            storage.JoblessCount--;
        }

        int? previous = building.Knights.Count > 0 ? building.Knights[^1] : null;
        building.Knights.Add(slot);
        building.Occupied = true;
        movement.Become(settlers[slot], new KnightInside { Post = KnightPost.CastleDefender, Previous = previous });
        players.Defenders[player]++;
        var buildingSlot = buildings.SlotOf(building);
        history.RecordSettler(slot, EventType.DefenderPosted, causes.Rule, history.BuildingId(buildingSlot).ToString());
        history.RecordBuilding(
            buildingSlot,
            EventType.DefenderPosted,
            causes.OfBuilding(buildingSlot),
            history.SettlerId(slot).ToString()
        );
    }

    // The handler of a military type after its table (0x42f0d5): the building wants the knights its room table gives for the occupation
    // setting of the line at its enemy distance (the byte at -4 plus the distance, 0 to 3: the hinterland to the front line). Where the
    // knights inside and on the way are fewer it asks for one knight unless its last request failed (status bit 2); a request that finds
    // none sets the bit, and the main pass's retry scan clears it again, so the building asks again. Otherwise, where more stand inside
    // than it wants, it sends one knight out (SendKnightOut). Whatever the knights do, the tail then keeps the gold (HandleGold).
    void HandleMilitary(Building building, BuildingEntry entry)
    {
        var wanted = entry.KnightsWantedAt(players.Military[building.Player].OccupationOf(building.EnemyDistance));
        if (building.Knights.Count + building.KnightsComing < wanted)
        {
            if (!building.RequestFailed && !RequestKnight(building))
            {
                building.RequestFailed = true;
                causes.RecordBuilding(building, EventType.BuildingHandled);
            }
        }
        else if (wanted < building.Knights.Count)
        {
            SendKnightOut(building);
        }

        HandleGold(building, entry);
    }

    // The gold part of the tail of 0x42f0d5 (0x42f33c, docs/rules/military-gold.md), run where the building's status bit 6 is set (the
    // worker inside, which a military building sets when its first knight leaves for it): the player's sums take the gold the building
    // holds (the high nibble of byte 9) and its room for gold, and the rank of the flag's second request word is the gold held and on the
    // way (the two nibbles) as the building asks for more: the half of 0xfe shifted right by that sum, plus one, without bit 0, and 0 where
    // the sum reaches the room.
    void HandleGold(Building building, BuildingEntry entry)
    {
        if (!building.WorkerInside)
        {
            return;
        }

        var held = building.FillHigh >> 4;
        var sum = held + (building.FillHigh & 0xf);
        players.GoldInBuildings[building.Player] += held;
        players.GoldRoom[building.Player] += entry.GoldRoom;
        flags[building.Flag].RankRequest(RequestWord.Second, sum < entry.GoldRoom ? GoldRank(sum) : (byte)0);
    }

    // The rank of a request for gold with the sum of the gold held and on the way (0x42f3a6 to 0x42f3c9).
    static byte GoldRank(int sum) => (byte)(((0xfe >> sum) + 1) & 0xfe);

    // The surplus of 0x42f0d5: where the node of the building's flag holds no settler, the knight of the lowest level inside (the first of the
    // list from its head, the newest, with a strictly lower level than the knights before it) leaves the building's list, the building counts
    // one knight fewer inside, and the knight takes state 7 with mode 0xfe and the walk home to a storage as its next state: it steps onto the
    // flag and walks the roads home, as a builder does (docs/rules/military-buildings.md, "The knight sent out").
    void SendKnightOut(Building building)
    {
        var flag = flags[building.Flag];
        if (movement.Occupant(movement.Map.Index(flag.X, flag.Y)) is not null)
        {
            return;
        }

        var best = building.Knights[^1];
        for (var i = building.Knights.Count - 1; i >= 0; i--)
        {
            if (LevelOf(settlers[building.Knights[i]]) < LevelOf(settlers[best]))
            {
                best = building.Knights[i];
            }
        }

        building.Knights.Remove(best);
        movement.Become(
            settlers[best],
            new StepsOntoFlag
            {
                Then = new Walks
                {
                    Errand = new ToStorage(),
                    Heading = new Heading { Value = 0 },
                },
            }
        );
        var buildingSlot = buildings.SlotOf(building);
        history.RecordSettler(
            best,
            EventType.KnightSentOut,
            causes.OfBuilding(buildingSlot),
            history.BuildingId(buildingSlot).ToString()
        );
        history.RecordBuilding(
            buildingSlot,
            EventType.KnightSentOut,
            causes.OfBuilding(buildingSlot),
            history.SettlerId(best).ToString()
        );
    }

    // Whether the storage's stock holds the tool a request names, or the request names none.
    static bool Holds(StorageItem item, Good tool) => tool.IsNone || item.Count(tool) > 0;

    // Whether the storage can make a settler of the request's job of one without a job (0x42be63): one waits and the stock holds each tool.
    static bool Makes(StorageItem item, WorkerRequest request) =>
        item.Waiting(new Jobless()) is not null && Holds(item, request.Tool) && Holds(item, request.SecondTool);

    // The level of the waiting knight a storage's list names at the highest level, or -1 for none (the entries of the levels 4 down to 0).
    static int BestKnight(StorageItem item)
    {
        for (var level = Knight.LastLevel; level >= 0; level--)
        {
            if (item.Waiting(new Knight(level)) is not null)
            {
                return level;
            }
        }

        return -1;
    }

    /// <summary>
    /// 0x42be63 with the job -1: a military building asks the storages for a knight and tells whether it got one. The search runs over the
    /// land roads from the building's flag (<see cref="StorageSearch"/>). The first storage that holds a waiting knight gives its knight of the
    /// highest level (its list from level 4 down to 0). Where none lies within the generations the search goes on for, another storage makes one.
    /// It is the first storage where a settler without a job waits and the stock holds a sword and a shield. That settler becomes a knight of level
    /// 0,
    /// and the stock gives both up. The knight leaves as a worker does (state 15, the walk to the building's flag), and the building counts it on
    /// the
    /// way. **Not ported:** the player's counters of settlers and knights.
    /// </summary>
    public bool RequestKnight(Building building)
    {
        var found = _search.Find(
            [building.Flag],
            item => BestKnight(item) >= 0,
            item => item.Waiting(new Jobless()) is not null && item.Count(Good.Sword) > 0 && item.Count(Good.Shield) > 0
        );
        if (found is not var (storage, _, made))
        {
            return false;
        }

        int slot;
        if (made)
        {
            slot = storage.Waiting(new Jobless())!.Value;
            storage.ClearWaiting(new Jobless());
            storage.JoblessCount--;
            settlers[slot].TakeUp(new Knight(0));
            players.KnightMade(settlers[slot].Player);
            storage.Take(Good.Sword);
            storage.Take(Good.Shield);
        }
        else
        {
            var job = new Knight(BestKnight(storage));
            slot = storage.Waiting(job)!.Value;
            storage.ClearWaiting(job);
        }

        movement.Become(settlers[slot], new Leaving { Errand = new ToBuilding { At = building.Flag } });
        building.KnightsComing++;
        storage.LeavingCount++;
        var buildingSlot = buildings.SlotOf(building);
        var buildingId = history.BuildingId(buildingSlot);
        history.EndCarry(slot);
        if (causes.TryPlacementOf(buildingSlot, out var command))
        {
            history.CarryCause(slot, command);
        }

        history.RecordSettler(slot, EventType.KnightRequested, causes.OfBuilding(buildingSlot), buildingId.ToString());
        history.RecordBuilding(
            buildingSlot,
            EventType.KnightRequested,
            causes.OfBuilding(buildingSlot),
            history.SettlerId(slot).ToString()
        );

        return true;
    }

    /// <summary>
    /// The request of a building's handler (<c>0x42be63</c> as <c>0x42d5fc</c> and the handlers of the types call it): where the request
    /// finds no worker the building's request-failed bit is set, and the retry scan of the main pass clears it again.
    /// </summary>
    public void AskForWorker(Building building, WorkerRequest request)
    {
        if (!RequestWorker(building, request))
        {
            building.RequestFailed = true;
            causes.RecordBuilding(building, EventType.BuildingHandled);
        }
    }

    /// <summary>
    /// 0x42be63: the building asks the storages for a worker, and tells whether it got one. The search runs over the land roads from the
    /// building's flag (<see cref="StorageSearch"/>). It takes the first storage that holds a settler of the job in its list of waiting
    /// settlers. The search goes on for some generations after the first storage that can make one. Where no holder lies within them, that storage
    /// makes the worker (the second way, <c>docs/rules/construction.md</c>). A settler without a job that waits there takes the job and the
    /// tool of the request from its stock, where the stock holds it (two tools: both). A request that finds neither returns false and
    /// changes nothing. **Not ported:** the player's counts per job.
    /// </summary>
    public bool RequestWorker(Building building, WorkerRequest request)
    {
        if (TakeWorker(building.Flag, request, out var storage, out var made) is not { } slot)
        {
            return false;
        }

        var settler = settlers[slot];
        movement.Become(settler, new Leaving { Errand = new ToBuilding { At = building.Flag } });
        building.WorkerOnTheWay = true;
        building.Asked = slot;
        building.WorkerMade = made;
        storage!.LeavingCount++;
        var buildingSlot = buildings.SlotOf(building);
        var buildingId = history.BuildingId(buildingSlot);
        history.EndCarry(slot);
        if (causes.TryPlacementOf(buildingSlot, out var command))
        {
            history.CarryCause(slot, command);
        }

        history.RecordSettler(slot, EventType.WorkerRequested, causes.OfBuilding(buildingSlot), buildingId.ToString());
        history.RecordBuilding(
            buildingSlot,
            EventType.WorkerRequested,
            causes.OfBuilding(buildingSlot),
            history.SettlerId(slot).ToString()
        );

        return true;
    }

    /// <summary>
    /// The request of a storage for a settler without a job (the job-21 request of the tail, <c>0x42be63</c> with the job 21). The search
    /// from the storage's flag takes the first storage whose list holds one and whose count of settlers without a job is above 4. That
    /// storage gives him up and counts one fewer. He leaves it and walks to the requesting storage's flag, which he enters. He is no worker of any
    /// building, so the building takes no bit. Returns whether a settler was sent.
    /// </summary>
    public bool RequestJobless(Building storage)
    {
        var found = _search.Find(
            [storage.Flag],
            item => item.Waiting(new Jobless()) is not null && item.JoblessCount > MovableJoblessCount,
            _ => false
        );
        if (found is not var (from, _, _))
        {
            return false;
        }

        var slot = from.Waiting(new Jobless())!.Value;
        from.ClearWaiting(new Jobless());
        from.JoblessCount--;
        from.LeavingCount++;
        movement.Become(settlers[slot], new Leaving { Errand = new ToStorage { Target = storage.Flag } });
        history.EndCarry(slot);
        var buildingSlot = buildings.SlotOf(storage);
        history.RecordSettler(
            slot,
            EventType.WorkerRequested,
            causes.OfBuilding(buildingSlot),
            history.BuildingId(buildingSlot).ToString()
        );

        return true;
    }

    // A storage gives a settler without a job to another storage's request only while it holds more than this many (0x42be63, the job 21).
    const int MovableJoblessCount = 4;

    /// <summary>
    /// The geologist request of a click on a flag (<c>0x42bdab</c> into the worker request at <c>0x42be14</c>, <c>docs/rules/geologist.md</c>).
    /// The search runs over the land roads from the flag (a storage's own flag is the first it examines). It takes the settler of the request's job from
    /// the first storage whose list holds one, or makes one of a jobless settler and the tool, as <see cref="RequestWorker"/> does. The settler
    /// leaves the storage with the errand of the flag, which the original marks with the mode 6 (<c>0x42c8c4</c>). Returns the slot of the
    /// settler, or -1 where the request finds none. That is so where no land road reaches a storage. It is also so where no settler of the job waits and
    /// none can be made of a jobless settler and tool. A refused request changes nothing. **Not ported:** the player's counts per job.
    /// </summary>
    public int RequestGeologist(int flag, WorkerRequest request)
    {
        if (TakeWorker(flag, request, out var storage, out _) is not { } slot)
        {
            return -1;
        }

        movement.Become(settlers[slot], new Leaving { Errand = new ToFlag { At = flag } });
        storage!.LeavingCount++;
        history.EndCarry(slot);

        return slot;
    }

    // The settler a worker request takes (0x42be63). The search from the flag gives the storage, which gives the one its list names for the job.
    // Else it makes one of a settler without a job that takes the job and the tools of the request from its stock. Null for none, which changes
    // nothing.
    int? TakeWorker(int flag, WorkerRequest request, out StorageItem? storage, out bool made)
    {
        var job = request.Job;
        var found = _search.Find([flag], item => item.Waiting(job) is not null, item => Makes(item, request));
        if (found is not var (item, _, makes))
        {
            storage = null;
            made = false;

            return null;
        }

        storage = item;
        made = makes;
        var slot = (made ? item.Waiting(new Jobless()) : item.Waiting(job))!.Value;
        item.ClearWaiting(made ? new Jobless() : job);
        if (made)
        {
            item.JoblessCount--;
            settlers[slot].TakeUp(job);
            item.Take(request.Tool);
            item.Take(request.SecondTool);
        }

        return slot;
    }

    // The settler a road's request takes (0x42b455, docs/rules/carriers.md, "The request"). The search starts at both ends of the road and takes
    // the first storage whose list holds a settler of job 0, else makes a carrier of one of job 21 (no tool). The end is the start the storage's
    // flag was reached from, 0 or 1. The storage counts the settler as sent out where the request sends him. A water road's request (0x42b4bc)
    // takes a settler of job 1 the same way, and makes one only where the storage holds a boat too, which leaves the stock.
    (int Slot, int End)? ICastleRoster.TakeCarrier(int start, int far, bool layout, bool water)
    {
        // A request reads the lists of waiting settlers, and a layout stands the carrier before the castle's settlers took their first turn.
        int Held(StorageItem item, Job job) => layout ? CastleSettler(item, job) : item.Waiting(job) ?? -1;
        Job roadJob = water ? new Boatman() : new Carrier();
        var found = _search.Find(
            [start, far],
            item => Held(item, roadJob) >= 0,
            item => Held(item, new Jobless()) >= 0 && (!water || item.Count(Good.Boat) > 0)
        );
        if (found is not var (item, origin, made))
        {
            return null;
        }

        var job = made ? new Jobless() : roadJob;
        var slot = Held(item, job);
        if (item.Waiting(job) == slot)
        {
            item.ClearWaiting(job);
        }

        if (made)
        {
            item.JoblessCount--;
            if (water)
            {
                item.Take(Good.Boat);
            }
        }

        if (!layout)
        {
            item.LeavingCount++;
        }

        return (slot, origin);
    }

    bool ICastleRoster.ReachesStorage(int start, int far) => _search.Reaches([start, far]);

    // State 1, a settler waiting in a storage (0x438eeb): it enters its slot in the storage's list of waiting settlers
    // each turn. The smelter worker, job 10, takes the branch that returns at once (0x43910a), so no list names him
    // (docs/rules/mining-buildings.md); the knights, the jobs 22 to 26, also draw (docs/rules/woodcutting.md, "The random generator").
    void Idle(int slot, Settler settler, WaitsInCastle waits)
    {
        var storage = storages[waits.Storage];
        if (storage.SettlersSwitch == SwitchMode.EmptyOut && storage.LeavingCount < MaxLeavingToEmptyOut)
        {
            EmptyOutOf(slot, settler, storage);

            return;
        }

        if (settler.Job is Knight knight)
        {
            KnightIdle(slot, settler, knight, storage);
        }
        else if (settler.Job is not SmelterWorker)
        {
            storage.Entry(settler.Job) = slot;
        }
    }

    // A storage whose settlers switch empties it out lets a settler leave while fewer than this many are leaving it (0x438f34).
    const int MaxLeavingToEmptyOut = 3;

    // A settler a storage empties out (0x438f2d to 0x438f78), before the turn's job branch. Its entry in the storage's list goes where the list
    // names
    // it, and the storage counts it as leaving. It leaves by the door (state 15) with the mode 0xfd, which sends it wandering (ToWander) when it
    // has
    // stepped out. A smelter worker and a knight leave as any settler does.
    void EmptyOutOf(int slot, Settler settler, StorageItem storage)
    {
        if (storage.Waiting(settler.Job) == slot)
        {
            storage.ClearWaiting(settler.Job);
        }

        storage.LeavingCount++;
        movement.Become(settler, new Leaving { Errand = new ToWander() });
        history.EndCarry(slot);
        // The branch runs on into the step of state 15 (0x43dd4a) in the same turn, so he leaves at once where the door is free.
        Leave(slot, settler);
    }

    // A knight waiting in a storage (0x43910b and its three siblings). When its timer has run out it draws until a draw is
    // below its level's limit. That draw promotes it: job plus one, timer 6000, and its entry in the storage's list moves to
    // the new job. Each draw above the limit adds 6000 to the timer until that wraps. The last level only waits.
    void KnightIdle(int slot, Settler settler, Knight knight, StorageItem storage)
    {
        var level = knight.Level;
        if (knight.CanBePromoted)
        {
            var delta = ClockUnits.Since(clock.Now, settler.Stamp);
            settler.Stamp = clock.Now;
            var old = settler.Timer;
            settler.Timer = (ushort)(old - delta);
            if (delta > old)
            {
                while (true)
                {
                    if (draws.Draw() < PromotionLimits[level])
                    {
                        storage.ClearWaiting(settler.Job);
                        players.KnightPromoted(settler.Player, level);
                        settler.TakeUp(knight.Promoted);
                        settler.Timer = KnightTimerStep;
                        break;
                    }

                    var timer = settler.Timer;
                    settler.Timer = (ushort)(timer + KnightTimerStep);
                    if (timer >= KnightTimerWraps)
                    {
                        break;
                    }
                }
            }

            history.RecordSettler(slot, EventType.KnightIdled, causes.Rule);
        }

        storage.Entry(settler.Job) = slot;
    }

    // State 10, the settler that stands by while the castle is built (0x43f17a): each turn adds the elapsed units
    // times 128 to the castle's building progress, and when it wraps past 65536 the castle stands. The settler then
    // is the castle's keeper and takes state 12 (KeepStorage).
    void StandByCastle(int slot, Settler settler)
    {
        var delta = ClockUnits.Since(clock.Now, settler.Stamp);
        settler.Stamp = clock.Now;
        // The castle's building is the one the player's word +0x104 names. The word keeps naming it where the castle fell (0x4617fd frees only the
        // storage's bit), so it is the freed item's building. The program goes on writing into the slot's bytes there, which no routine reads. The
        // engine
        // stands by with nothing to build once the slot is free.
        var castleSlot =
            players.FreedCastleItem[settler.Player]?.BuildingSlot ?? storages.Of(settler.Player).BuildingSlot;
        if ((uint)castleSlot >= buildings.Count || buildings[castleSlot].IsFree)
        {
            return;
        }

        var castle = buildings[castleSlot];
        var old = castle.Progress;
        castle.Progress = (ushort)(old + (ushort)(delta << 7));
        if (castle.Progress < old)
        {
            movement.Become(settler, new BuiltCastle());
            movement.Release(movement.Map.Index(settler.X, settler.Y));
            castle.Constructing = false;
            castle.Worker = null;
        }

        history.RecordSettler(
            slot,
            EventType.CastleSettlerBuilds,
            causes.Rule,
            history.BuildingId(castleSlot).ToString()
        );
        history.RecordBuilding(
            castleSlot,
            EventType.CastleSettlerBuilds,
            causes.OfBuilding(castleSlot),
            history.SettlerId(slot).ToString()
        );
    }

    // State 12, the keeper inside his storage (0x438df7, docs/rules/storehouse.md, "The keeper"). He waits his timer out once. Then, at each turn
    // while no settler is leaving the storage, he takes the good of the storage's first outstanding slot with its destination and steps out with it in the same turn (state 11).
    void KeepStorage(int slot, Settler settler)
    {
        if (settler.Timer != 0)
        {
            if (!movement.TimerRan(settler))
            {
                history.RecordSettler(slot, EventType.Visited, causes.Rule);

                return;
            }

            settler.Timer = 0;
            history.RecordSettler(slot, EventType.Visited, causes.Rule);
        }

        if (
            movement.BuildingAt(movement.Map.Index(settler.X, settler.Y)) is not { } building
            || storages.OfBuilding(buildings.SlotOf(building)) is not { } storage
            || storage.LeavingCount != 0
            || storage.FirstOutstanding.IsFree
        )
        {
            return;
        }

        var taken = storage.TakeOutstanding();
        movement.Become(settler, new StepsOutWithGood { Good = taken.Good, Destination = taken.Destination });
        history.RecordSettler(slot, EventType.KeeperTookGood, causes.Rule);
        hut.StepOutWithGood(slot, settler);
    }

    // State 15, a settler that leaves a storage by its door onto the storage's flag (0x43dd4a). It steps south-east
    // when that node and the node of the building it walks to are free. It takes the time of the step times the door's
    // speed, and waits it out in state 5. A busy node keeps it in state 15.
    void Leave(int slot, Settler settler)
    {
        var here = movement.Map.Index(settler.X, settler.Y);
        var (x, y, next) = movement.Neighbour(settler, 1);
        var leaving = (Leaving)settler.Activity;
        var target = leaving.Errand is ToBuilding building
            ? buildings.FirstOrDefault(b => b.Flag == building.At)
            : null;
        if (
            movement.Occupant(here) is not null
            || movement.Occupant(next) is not null
            || (target is not null && movement.Occupant(movement.Map.Index(target.X, target.Y)) is not null)
        )
        {
            settler.Frame = WaitingFrame;
            settler.Timer = 0;
            history.RecordSettler(slot, EventType.Left, causes.Rule);
            return;
        }

        var door = movement.BuildingAt(here);
        (
            door is null
                ? storages.Of(settler.Player)
                : storages.OfBuilding(buildings.SlotOf(door)) ?? storages.Of(settler.Player)
        ).LeavingCount--;
        movement.Move(slot, settler, x, y, next);
        var shape = movement.Height(next) - movement.Height(here) + 13;
        settler.Frame = (byte)shape;
        var speed = (byte)(movement.Tables.DoorSpeed(door) ^ 0x1f);
        settler.Timer = (ushort)((ushort)(movement.Tables.StepTime(shape) * speed) >> 5);
        settler.Stamp = clock.Now;
        settler.Activity = new WaitsOutStep
        {
            Then =
                leaving.Errand is ToWander
                    ? new Wanders().Carrying(movement.ResidueOf(leaving))
                    : new Walks
                    {
                        Errand = leaving.Errand,
                        Heading = new Heading { Value = 0 },
                    },
        };
        history.RecordSettler(slot, EventType.Left, causes.Rule);
    }
}
