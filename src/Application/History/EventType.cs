using System.Collections.Generic;

namespace OpenSettlers.Application.History;

/// <summary>
/// The types of an event (ADR 0011): each names the rule that made the change. The set is closed; a rule that records a new
/// kind of change adds its type here.
/// </summary>
public static class EventType
{
    /// <summary>
    /// The first event of a thing that stood when the game was restored from its state (<see cref="Game.Restore"/>): the history before it is not
    /// part of the state.
    /// </summary>
    public const string Restored = "restored";

    /// <summary>The castle's placement: the castle, its flag, and its first settlers.</summary>
    public const string PlaceCastle = "place-castle";

    /// <summary>
    /// A distribution or military setting's change (<see cref="CommandKind.SetSetting"/>), recorded on the castle; the other thing is the
    /// setting's stable name and its new word or value, <c>coal-mine-food=13100</c> or <c>castle-defenders=5</c>.
    /// </summary>
    public const string SettingSet = "setting-set";

    /// <summary>
    /// A storage's switch change (<see cref="CommandKind.SetSwitch"/>), recorded on the storage's building. The other thing is the switch and its
    /// new setting, <c>goods=refuse</c> or <c>settlers=empty-out</c>.
    /// </summary>
    public const string SwitchSet = "switch-set";

    /// <summary>A flag's placement.</summary>
    public const string PlaceFlag = "place-flag";

    /// <summary>A road's building: the status and road bytes of the flags at its two ends.</summary>
    public const string BuildRoad = "build-road";

    /// <summary>A building's placement.</summary>
    public const string PlaceBuilding = "place-building";

    /// <summary>The layout entry that puts a woodcutter of a storage in his hut.</summary>
    public const string LayoutInHut = "layout-in-hut";

    /// <summary>The layout entry that puts a carrier on its road.</summary>
    public const string LayoutWaitingOnRoad = "layout-waiting-on-road";

    /// <summary>The layout entry that puts a good on a flag.</summary>
    public const string LayoutGood = "layout-good";

    /// <summary>The woodcutter's turn at a door: the timer runs down, then he leaves the hut or goes on to his job.</summary>
    public const string Door = "door";

    /// <summary>The woodcutter's search for a tree.</summary>
    public const string SearchTree = "search-tree";

    /// <summary>The fisher's search for a node at a shore.</summary>
    public const string SearchWater = "search-water";

    /// <summary>The fisher's turn of the cast: the timer runs down, a cast draws against the lake detail beside him.</summary>
    public const string Fish = "fish";

    /// <summary>The stonecutter's search for a stone heap.</summary>
    public const string SearchStone = "search-stone";

    /// <summary>The stonecutter's cut; the other thing is the heap, named by its node.</summary>
    public const string CutStone = "cut-stone";

    /// <summary>The forester's search for a node to plant on.</summary>
    public const string SearchSpot = "search-spot";

    /// <summary>The forester's planting; the other thing is the sapling, named by its node.</summary>
    public const string PlantSapling = "plant-sapling";

    /// <summary>The geologist's search for a mountain node to test around his flag.</summary>
    public const string SearchGround = "search-ground";

    /// <summary>The geologist's test of a node: the sign goes down, or the node held an object and he turns back; the other thing is the node's sign.</summary>
    public const string TestGround = "test-ground";

    /// <summary>The geologist found a deposit of a type no sign of the type lies near; the other thing is the type and the node.</summary>
    public const string FoundDeposit = "found-deposit";

    /// <summary>The player sent a geologist to the flag; the other thing is the settler.</summary>
    public const string GeologistSent = "geologist-sent";

    /// <summary>The farmer's search for a node to sow or a ripe field.</summary>
    public const string SearchField = "search-field";

    /// <summary>The farmer's sowing or harvest; the other thing is the field, named by its node.</summary>
    public const string TendField = "tend-field";

    /// <summary>The woodcutter's step from the hut onto its flag.</summary>
    public const string StepOut = "step-out";

    /// <summary>A step of a settler's free walk.</summary>
    public const string FreeWalk = "free-walk";

    /// <summary>A settler's arrival at the end of a free walk.</summary>
    public const string Arrive = "arrive";

    /// <summary>The woodcutter's cut; the other thing is the tree, named by its node.</summary>
    public const string CutTree = "cut-tree";

    /// <summary>A good put on a flag; the other thing is the flag on the settler's event and the settler on the flag's.</summary>
    public const string PutGood = "put-good";

    /// <summary>A settler's step from a flag into the building.</summary>
    public const string EnterHut = "enter-hut";

    /// <summary>A settler sent home takes the node it stands on.</summary>
    public const string ClaimedHome = "claimed-home";

    /// <summary>A settler sent home searches for the nearest flag with a land road.</summary>
    public const string SearchedHome = "searched-home";

    /// <summary>A settler on its way home ends its free walk. On a flag with a land road it starts the walk to the
    /// storage.</summary>
    public const string ArrivedHome = "arrived-home";

    /// <summary>A settler on its way home enters the storage.</summary>
    public const string EnteredStorage = "entered-storage";

    /// <summary>A building asks the storages for a worker and a waiting settler is sent out. The other thing is the one at the other end.</summary>
    public const string WorkerRequested = "worker-requested";

    /// <summary>A building's handler finds no worker and marks the request to be made again.</summary>
    public const string BuildingHandled = "building-handled";

    /// <summary>The scan that clears the retry bit of a building's status.</summary>
    public const string RetryBitsCleared = "retry-bits-cleared";

    /// <summary>A settler's turn that only waits out or counts down its timer.</summary>
    public const string Visited = "visited";

    /// <summary>A knight's turn in a storage: its timer and the draws for a promotion.</summary>
    public const string KnightIdled = "knight-idled";

    /// <summary>A military building's request for a knight (<c>0x42f0d5</c> calling <c>0x42be63</c> with the job -1); the other thing is the knight.</summary>
    public const string KnightRequested = "knight-requested";

    /// <summary>A knight's step through the door of a military building and into its list (<c>0x43d6e9</c>); the other thing is the building.</summary>
    public const string KnightEntered = "knight-entered";

    /// <summary>The castle posts a knight as a defender, into state <c>0x4b</c> (<c>0x42e7e0</c>); the other thing is the castle or the knight.</summary>
    public const string DefenderPosted = "defender-posted";

    /// <summary>A jobless settler becomes a knight of level 0 by the recruit command (<c>0x447770</c>).</summary>
    public const string KnightRecruited = "knight-recruited";

    /// <summary>The castle sends a defender back to wait in its storage (<c>0x42e7e0</c>); the other thing is the castle or the knight.</summary>
    public const string DefenderReleased = "defender-released";

    /// <summary>A military building that holds more knights than it wants sends the one of the lowest level out (<c>0x42f0d5</c>, state 7); the other thing is the building or the knight.</summary>
    public const string KnightSentOut = "knight-sent-out";

    /// <summary>A knight leaves its military building to attack (<c>0x44ad82</c>, state <c>0x41</c>); the other thing is the target building.</summary>
    public const string KnightSentToAttack = "knight-sent-to-attack";

    /// <summary>An attack's launch reaches the target building (<c>0x44ad82</c> sets bit 0 of its flag word); the other thing is the attacker that left first.</summary>
    public const string AttackLaunched = "attack-launched";

    /// <summary>An attacker has used up its vector and stands on the flag of the target building (state <c>0x34</c>, <c>0x43013b</c>); the other thing is the target building.</summary>
    public const string AttackerArrived = "attacker-arrived";

    /// <summary>
    /// The fight's resolution (<c>0x431d84</c>, <c>docs/rules/military-fight.md</c>, "The resolution"): the knight that runs it draws the winner and
    /// takes the blows' state. Recorded on that knight; the other thing is its opponent.
    /// </summary>
    public const string FightStarted = "fight-started";

    /// <summary>
    /// The blows of a fight are over (<c>0x4322c2</c>): the winner stands, the loser becomes a dying figure. Recorded on the winner; the other thing
    /// is the loser.
    /// </summary>
    public const string FightWon = "fight-won";

    /// <summary>
    /// An attacker took a building whose list of knights was empty (<c>0x43013b</c> to <c>0x430a8d</c>, <c>docs/rules/military-fight.md</c>, "The
    /// capture"). Recorded on the building after the hand-over, so its state names the new owner; the other thing is the old owner's number and the
    /// new owner's, "old new".
    /// </summary>
    public const string Captured = "captured";

    /// <summary>The castle exchanges the levels of its best defender and its weakest waiting knight (<c>0x42e7e0</c>); the other thing is the other knight.</summary>
    public const string DefendersSwapped = "defenders-swapped";

    /// <summary>The first knight's entry sets the building occupied and runs the territory update (<c>0x43d6e9</c>).</summary>
    public const string Occupied = "occupied";

    /// <summary>The settler supply makes a settler without a job, or a knight, in a storage.</summary>
    public const string SettlerMade = "settler-made";

    /// <summary>The settler that stands by while the castle is built adds to the castle's progress.</summary>
    public const string CastleSettlerBuilds = "castle-settler-builds";

    /// <summary>A builder's turn in the building site: a blow, a material taken, or the wait for the next one.</summary>
    public const string Builds = "builds";

    /// <summary>A digger's turn in the ground of a large site: a node's height changed by one, a step between the nodes, or the wait for a busy node.</summary>
    public const string Digs = "digs";

    /// <summary>The digger's last pass: the site starts (its progress word becomes 1) and the digger goes home.</summary>
    public const string Levelled = "levelled";

    /// <summary>A sawmiller's turn in the sawmill: a log taken out of the building's fill, the sawing, or the wait for a log.</summary>
    public const string Saws = "saws";

    /// <summary>
    /// A converter worker's turn in the converter of a recipe (ADR 0022): an input taken out of the building's fill, a stretch of the work, or
    /// the wait for the input.
    /// </summary>
    public const string Converts = "converts";

    /// <summary>A miller's turn in the mill: a grain taken out of the building's fill, a stretch of the grinding, or the wait for grain.</summary>
    public const string Grinds = "grinds";

    /// <summary>A miner's turn in the mine: the food check, the pit head, a try at a deposit, the coming up, or the wait.</summary>
    public const string Mines = "mines";

    /// <summary>
    /// The report a mine makes where it has gone 15 cycles without bringing a good (<c>0x431c31</c> through <c>0x43463a</c>), once for each
    /// time the original posts it; recorded on the mine.
    /// </summary>
    public const string MineEmpty = "mine-empty";

    /// <summary>A smelter worker's turn in the smelter: a coal and an ore taken out of the building's fill, a stretch of the work, or the wait for both.</summary>
    public const string Smelts = "smelts";

    /// <summary>A toolmaker's turn in the toolmaker's building: a plank and an iron taken out of the building's fill, a stroke of the work, or the wait for both.</summary>
    public const string MakesTools = "makes-tools";

    /// <summary>A boat builder's turn in his building: a plank taken out of the building's fill, a stroke of the work, or the wait for a plank.</summary>
    public const string MakesBoats = "makes-boats";

    /// <summary>A weaponsmith's turn in his building: a coal and an iron taken out of the building's fill, a stroke of the work, or the wait for both.</summary>
    public const string MakesWeapons = "makes-weapons";

    /// <summary>A baker's turn in the bakery: a flour taken out of the building's fill, a stretch of the baking, or the wait for flour.</summary>
    public const string Bakes = "bakes";

    /// <summary>A butcher's turn in the shop: a pig taken out of the building's fill, the work on it, or the wait for a pig.</summary>
    public const string Butchers = "butchers";

    /// <summary>A pig farmer's turn in the pig farm: a grain taken out of the building's fill, a stretch of the work, a pig that grew, or the wait for grain.</summary>
    public const string TendsPigs = "tends-pigs";

    /// <summary>The builder's last blow: the building is finished and its flag asks for nothing.</summary>
    public const string BuildingFinished = "building-finished";

    /// <summary>The builder of a finished building waits at its door for the node of the flag, or steps onto the flag.</summary>
    public const string LeavesSite = "leaves-site";

    /// <summary>A settler leaves a storage by its door, or waits for a busy node.</summary>
    public const string Left = "left";

    /// <summary>A settler on the road chooses its way, or turns away from a flag no road leads on from.</summary>
    public const string Walked = "walked";

    /// <summary>A settler's step on a road, or the wait for a node another settler stands on.</summary>
    public const string Stepped = "stepped";

    /// <summary>A settler at a flag goes on to the building there.</summary>
    public const string Entered = "entered";

    /// <summary>A flag taken down (removal).</summary>
    public const string TookFlagDown = "took-flag-down";

    /// <summary>A building taken down (removal).</summary>
    public const string TookBuildingDown = "took-building-down";

    /// <summary>The flag at the end of a road that was taken down (removal).</summary>
    public const string EndOfRoad = "end-of-road";

    /// <summary>A settler on a road that goes is dismissed (removal).</summary>
    public const string Dismiss = "dismiss";

    /// <summary>A carrier that waits next to a flag is told to go home (removal).</summary>
    public const string DismissWaiting = "dismiss-waiting";

    /// <summary>A carrier that waits next to a flag is taken with the settlers of a road (removal).</summary>
    public const string TakeWaiting = "take-waiting";

    /// <summary>A dismissed carrier that waited goes home (removal).</summary>
    public const string Dismissed = "dismissed";

    /// <summary>A carrier that waited at the end of a joined road takes its place on it (removal).</summary>
    public const string Rejoined = "rejoined";

    /// <summary>A good lost is counted back against the building it was bound for (removal).</summary>
    public const string CountLost = "count-lost";

    /// <summary>A settler on a road to be joined is taken with it (removal).</summary>
    public const string Gather = "gather";

    /// <summary>The join of the two roads of a flag taken down (removal).</summary>
    public const string JoinRoads = "join-roads";

    /// <summary>A flag put on a road splits it into two roads: the new flag, the far flags, and the carriers on the halves.</summary>
    public const string SplitRoads = "split-roads";

    /// <summary>The worker of a building taken down walks home (removal).</summary>
    public const string SendWorkerHome = "send-worker-home";

    /// <summary>A carrier or boatman marked to go reaches a flag and walks to a storage (carriers, 0x43aea4).</summary>
    public const string CarrierGoesHome = "carrier-goes-home";

    /// <summary>What waits for a building taken down is released (removal).</summary>
    public const string ReleaseGoodsFor = "release-goods-for";

    /// <summary>A building that burns loses time off its countdown (removal).</summary>
    public const string Burn = "burn";

    /// <summary>A burnt building's slot is freed: the event that ends the building (removal).</summary>
    public const string FreeBuilding = "free-building";

    /// <summary>A flag's slot is freed: the event that ends the flag (removal).</summary>
    public const string FreeFlagSlot = "free-flag-slot";

    /// <summary>A road asks the storages for a carrier or a boatman: the settler sent, and the status and road bytes of
    /// the road's flags.</summary>
    public const string CarrierRequested = "carrier-requested";

    /// <summary>A flag's turn changes the status bits of its roads.</summary>
    public const string VisitFlag = "visit-flag";

    /// <summary>The retry scan clears a flag's bit for a request that found no carrier.</summary>
    public const string ClearFlagRetryBits = "clear-flag-retry-bits";

    /// <summary>A carrier or boatman takes the road it was sent to.</summary>
    public const string EnterRoad = "enter-road";

    /// <summary>A carrier on its road waits out a step at a node.</summary>
    public const string WalkRoad = "walk-road";

    /// <summary>A carrier next to the flag at the end of its road waits.</summary>
    public const string Wait = "wait";

    /// <summary>A waiting carrier sees a good to fetch and turns toward it.</summary>
    public const string Fetch = "fetch";

    /// <summary>A carrier takes the node it stands on.</summary>
    public const string Claim = "claim";

    /// <summary>A carrier and a flag swap goods; also the flag's side of it.</summary>
    public const string Exchange = "exchange";

    /// <summary>A carrier turns to the building it brings a good to.</summary>
    public const string Deliver = "deliver";

    /// <summary>A carrier gives a good to a building, and the building's storage gains it.</summary>
    public const string Handover = "handover";

    /// <summary>A storage hands a good of its stock out: the good waits in an outstanding slot of the storage, bound for the flag of the request it serves, or with no destination where the storage empties its goods out.</summary>
    public const string Handout = "handout";

    /// <summary>The keeper of a storage takes a good out of the storage's first outstanding slot to carry it out.</summary>
    public const string KeeperTookGood = "keeper-took-good";

    /// <summary>Every type, for a check of a name.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        PlaceCastle,
        PlaceFlag,
        SettingSet,
        SwitchSet,
        BuildRoad,
        PlaceBuilding,
        LayoutInHut,
        LayoutWaitingOnRoad,
        LayoutGood,
        ClaimedHome,
        SearchedHome,
        ArrivedHome,
        EnteredStorage,
        WorkerRequested,
        BuildingHandled,
        RetryBitsCleared,
        Visited,
        KnightIdled,
        KnightRequested,
        KnightEntered,
        KnightSentOut,
        KnightSentToAttack,
        AttackLaunched,
        AttackerArrived,
        FightStarted,
        FightWon,
        Captured,
        DefenderPosted,
        KnightRecruited,
        DefenderReleased,
        DefendersSwapped,
        Occupied,
        CastleSettlerBuilds,
        Left,
        Walked,
        Stepped,
        Entered,
        TookFlagDown,
        TookBuildingDown,
        EndOfRoad,
        Dismiss,
        DismissWaiting,
        TakeWaiting,
        Dismissed,
        Rejoined,
        CountLost,
        Gather,
        JoinRoads,
        SplitRoads,
        SendWorkerHome,
        CarrierGoesHome,
        ReleaseGoodsFor,
        Burn,
        FreeBuilding,
        FreeFlagSlot,
        Door,
        SearchTree,
        SearchWater,
        Fish,
        SearchStone,
        CutStone,
        StepOut,
        FreeWalk,
        Arrive,
        CutTree,
        PutGood,
        EnterHut,
        CarrierRequested,
        VisitFlag,
        ClearFlagRetryBits,
        EnterRoad,
        WalkRoad,
        Wait,
        Fetch,
        Claim,
        Exchange,
        Deliver,
        Handover,
        Handout,
        KeeperTookGood,
        SearchSpot,
        PlantSapling,
        SearchGround,
        TestGround,
        FoundDeposit,
        GeologistSent,
        SearchField,
        TendField,
        Builds,
        Digs,
        Levelled,
        Saws,
        Converts,
        Grinds,
        Mines,
        MineEmpty,
        Smelts,
        MakesTools,
        MakesBoats,
        MakesWeapons,
        Bakes,
        Butchers,
        TendsPigs,
        BuildingFinished,
        LeavesSite,
        SettlerMade,
        Restored,
    ];
}
