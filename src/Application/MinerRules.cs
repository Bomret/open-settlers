using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The mines (types 5 to 8) and their miner (<c>docs/rules/mining.md</c>). The building's handler (<c>0x42dab6</c> to <c>0x42dd50</c>) keeps the
/// rank of its flag's request for food: the player's food setting of the mine's type shifted right by the food the mine holds, on site and on
/// the way. The start routine of job 9 at the door (<c>0x43dae0</c>) writes the digging byte of the mine's type, and at the first entry the
/// building's status bits and the flag's request for food (class 0). State <c>0x1d</c> (<c>0x43430d</c>) is the miner's cycle: after a wait of
/// a draw's length he checks the food one cycle in eight (and waits for it where the mine holds none), stands at the pit head, makes three
/// tries at random nodes of the first 32 entries of the spiral, brings up the good of a try that took a unit off a deposit of his mine's type,
/// and carries it out (state 0xb, <c>0x43e1d0</c>). The building's word at 12 shifts left with each cycle and takes a 1 for a cycle that
/// brought a good: where it is <c>0x8000</c> the mine has gone 15 cycles without one, and the original posts its "mine empty" message
/// (<c>0x431c31</c>), here the event <see cref="EventType.MineEmpty"/>. The granite mine's start sets the stonecutter bit of the player's emergency program
/// (<see cref="EmergencyState.StonecutterReady"/>, <c>0x43db97</c>), and a computer player's empty mine is taken down at the same cycle
/// (<c>0x4346ef</c>). **Not ported:** the player statistic the step out counts (the goods made). It is the rules module of the Miner job (<see cref="JobRules{TJob}"/>).
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class MinerRules(JobParts parts) : JobRules<Miner>(parts)
{
    readonly SettlerMovement _movement = parts.Movement;
    readonly BuildingTable _buildings = parts.Buildings;
    readonly FlagTable _flags = parts.Flags;
    readonly GameHistory _history = parts.History;
    readonly HutWork _hut = parts.Hut;
    readonly IRandomDraws _draws = parts.Draws;
    readonly DistributionSettings[] _settings = parts.Settings;
    readonly PlayerBlocks? _players = parts.Players;
    readonly Removal? _removal = parts.Removal;

    // What the mine's flag asks for: class 0 of the first request word (0x43dc42), the class of the fish, the meat, and the bread
    // (the table at 0x464117).
    static readonly GoodClass FoodClass = new() { Class = 0, Word = RequestWord.First };

    // The player word each mine type reads for the rank of its request (0x42db65, 0x42dc43, 0x42dd21, 0x42ddff).
    static readonly System.Collections.Generic.Dictionary<BuildingType, DistributionSetting> FoodSettings = new()
    {
        [BuildingType.GraniteMine] = DistributionSetting.GraniteMineFood,
        [BuildingType.CoalMine] = DistributionSetting.CoalMineFood,
        [BuildingType.IronMine] = DistributionSetting.IronMineFood,
        [BuildingType.GoldMine] = DistributionSetting.GoldMineFood,
    };

    // The cycle's stretches (byte 11): the wait, the food check, the two stretches at the pit head (the second ends the stand), the rest before
    // the first try, the tries (the stretch 5 is never taken: the rest's step and the first try's add one each), the coming up, and the two with the load.
    const int Waiting = 0;
    const int FoodCheck = 1;
    const int Standing = 2;
    const int AtPitHead = 3;
    const int Resting = 4;
    const int FirstTry = 5;
    const int SecondTry = 6;
    const int Tries = 7;
    const int ComingUp = 8;
    const int Loading = 9;
    const int Carrying = 10;

    // The frames of the stretches (0x4344f1, 0x434531, 0x4345a2, 0x434623, 0x4347a9) and of the wait for food (0x4344f1 .. 0x4344f6).
    const int HungryFrame = 0x62;
    const int StandingFrame = 0x7d;
    const int RestingFrame = 0x7e;
    const int ComingUpFrame = 0x7f;
    const int LoadingFrame = 0x80;

    // The times: the timer is set to 0x17f at the pit head and to 0x12f where he comes up, and the others add to it: the wait 100 and
    // a draw's low nine bits, the hungry wait 0x100, the rest 0x130, a try 0x3e8, and the load 0x180.
    const ushort StandingTime = 0x17f;
    const ushort ComingUpTime = 0x12f;
    const int WaitBase = 100;
    const int WaitMask = 0x1ff;
    const int HungryTime = 0x100;
    const int RestTime = 0x130;
    const int TryTime = 0x3e8;
    const int LoadTime = 0x180;

    // The cycle looks at the food where the low three bits of a draw are 0 (0x43444a).
    const int FoodDrawMask = 7;

    // The fill byte counts the food on site in its high nibble.
    const int OnSite = 0xf0;
    const int OneOnSite = 0x10;

    // The history word's bit that says the mine has gone 15 cycles without a good (0x434699).
    const ushort EmptyWord = 0x8000;

    // The status bit 3 of the mine, set while the miner is out of the pit head (0x434878) and cleared as he comes up (0x434621).
    const int DiggingStatus = 8;

    /// <summary>
    /// The miner's search (INV-0017): the first 32 entries of the spiral around the mine, a draw's bits 2 to 6 (0x4348a3, 0x434895), the
    /// entry 0 the mine's own node, which the object test never lets through. A node is one the miner may dig where a unit of a deposit lies on
    /// it and its object is none or at least code 5 (0x4348e5 to 0x4348f2). Which deposit he takes is his mine's: <c>Try</c> adds that type to
    /// this test.
    /// </summary>
    public override JobSearch? Search { get; } =
        new()
        {
            First = 0,
            Count = 32,
            Accepts = (map, x, y) =>
                map.At(x, y).DepositType != 0 && map.At(x, y).DepositAmount > 0 && CanDig(map, x, y),
        };

    JobSearch Digging => Search!;

    // The object test of a try: none, or code 5 and above. A flag, a building, and the castle (codes 1 to 4) are no ground to dig.
    static bool CanDig(Map map, int x, int y)
    {
        return map.At(x, y).Object.Kind
            is not (MapObjectKind.Flag or MapObjectKind.Hut or MapObjectKind.LargeHut or MapObjectKind.Castle);
    }

    /// <summary>Registers the behaviour of the miner's cycle.</summary>
    public override void Register(ActivityRegistry registry) =>
        registry.Register<Mines>((slot, settler, _) => Work(slot, settler));

    /// <summary>
    /// The handler of a mine's type, in the turn of each building that is no site: with the miner inside, or where the request it just made
    /// found no worker, the rank of the flag's request for food is the player's food setting of the type shifted right by the food the mine
    /// holds, on site and on the way, and 0 where it holds eight or more (the same as the mill's request for grain). A building of another
    /// type is left alone.
    /// </summary>
    public override void Turn(Building mine)
    {
        if (!FoodHutRequest.KeepsRank(mine) || !FoodSettings.TryGetValue(mine.Type, out var setting))
        {
            return;
        }

        FoodHutRequest.SetRank(
            _flags,
            mine,
            FoodClass,
            FoodHutRequest.RankOf(mine, FillCounter.Low, _settings[mine.Player].Rank(setting))
        );
    }

    /// <summary>
    /// The start routine of job 9 (<c>0x43dae0</c>), run where the miner has stepped through the door: the digging byte (byte 14) takes the
    /// deposit type of the mine's type, and he lets the mine's node go and takes state <c>0x1d</c> waiting, with bytes 12 and 13 cleared
    /// (<c>0x43dc62</c>). Where the mode byte he walked in with is not 0 (the first time, not after he put a good down) the mine is marked as
    /// not digging and not out (status bit 4 set, bit 3 clear) and its flag asks for food with rank 0 (<c>0x43dbda</c> to <c>0x43dc5f</c>).
    /// </summary>
    public override void Start(int slot, Settler settler, Building mine)
    {
        if (mine.Type == BuildingType.GraniteMine)
        {
            // 0x43db97: the start of a granite mine's miner sets the player's stonecutter bit of the emergency program (byte +0x163 bit 5).
            _players?.Emergency(mine.Player).StonecutterReady = true;
        }

        _movement.Release(_movement.Map.Index(settler.X, settler.Y));
        var residue = _movement.ResidueOf(settler.Activity);
        if (residue.Mode != 0)
        {
            mine.AtWork = true;
            mine.OtherStatus &= ~DiggingStatus;
            FoodHutRequest.Ask(_flags, mine, FoodClass);
        }

        _movement.Become(
            settler,
            new Mines { Phase = Waiting },
            residue with
            {
                Mode = 0,
                Target = 0,
                Heading = _movement.Tables.DiggingOf(mine.Type)?.Deposit ?? residue.Heading,
            }
        );
    }

    // State 0x1d (0x43430d). When the timer has run out the stretch's handler runs; a handler that adds to the timer and leaves it not
    // behind (no carry) goes on with the next stretch in the same turn.
    void Work(int slot, Settler settler)
    {
        var node = _movement.Map.Index(settler.X, settler.Y);
        if (_movement.TimerRan(settler))
        {
            while (Stretch(slot, settler, node)) { }
        }

        _history.RecordSettler(slot, EventType.Mines, Cause.Settlers);
    }

    // The handler of the settler's stretch; true where the cycle goes on in this turn.
    bool Stretch(int slot, Settler settler, int node)
    {
        var mines = (Mines)settler.Activity;
        var mine = _movement.BuildingAt(node);
        switch (mines.Phase)
        {
            case Waiting:
                var draw = _draws.Draw();
                Becomes(settler, mines with { Phase = (draw & FoodDrawMask) == 0 ? FoodCheck : Standing });

                return AddTime(settler, (draw & WaitMask) + WaitBase);
            case FoodCheck:
                if (mine is not null && (mine.FillLow & OnSite) != 0)
                {
                    mine.SetFill(FillCounter.Low, mine.FillLow - OneOnSite);
                    StandAtPitHead(slot, settler, node, mines);

                    return false;
                }

                // No food on site: he stands and waits, the node held, and asks again a little later.
                Hold(slot, settler, node, mines with { Held = true }, HungryFrame);
                if (AddTime(settler, HungryTime))
                {
                    settler.Timer = 0xff;
                }

                return false;
            case Standing:
                StandAtPitHead(slot, settler, node, mines);

                return false;
            case AtPitHead:
                if (mine is not null)
                {
                    mine.AtWork = false;
                }

                Becomes(settler, mines with { Phase = Resting });
                settler.Frame = RestingFrame;

                return AddTime(settler, RestTime);
            case Resting:
                _movement.Release(node);
                if (mine is not null)
                {
                    mine.OtherStatus |= DiggingStatus;
                }

                return Try(settler, mines with { Phase = FirstTry, Held = false }, mine);
            case FirstTry:
            case SecondTry:
            case Tries:
                return Try(settler, mines with { Held = false }, mine);
            case ComingUp:
                if (mine is not null)
                {
                    mine.OtherStatus &= ~DiggingStatus;
                }

                Hold(slot, settler, node, mines with { Phase = Loading, Held = true }, ComingUpFrame);
                settler.Timer = ComingUpTime;

                return false;
            case Loading:
                return Load(settler, mines, mine);
            default:
                return Carry(slot, settler, node, mines);
        }
    }

    // The stretch 2 (0x434513): he takes the node, stands at the pit head, and the stretch 3 follows after 0x17f units.
    void StandAtPitHead(int slot, Settler settler, int node, Mines mines)
    {
        Hold(slot, settler, node, mines with { Phase = AtPitHead, Held = true }, StandingFrame);
        settler.Timer = StandingTime;
    }

    // Takes the node and shows the frame.
    void Hold(int slot, Settler settler, int node, Mines mines, int frame)
    {
        Becomes(settler, mines);
        _movement.Occupy(node, slot);
        settler.Frame = (byte)frame;
    }

    void Becomes(Settler settler, Mines mines) => _movement.Become(settler, mines);

    // Adds to the timer; false where the add carried, which leaves a timer still to run.
    static bool AddTime(Settler settler, int time) => !SettlerMovement.AddToTimer(settler, time);

    // A try (0x43487f): the stretch moves up by one, a draw picks one of the first 32 entries of the spiral around him, and where the node
    // holds a unit of the mine's deposit and its object lets him dig, the unit comes off the deposit (a deposit left with no unit holds no
    // type), the good of the mine is his load, and the stretch is the coming up. The time of a try follows, and the next stretch with it
    // where it leaves the timer behind.
    bool Try(Settler settler, Mines mines, Building? mine)
    {
        var next = mines with { Phase = mines.Phase + 1 };
        var entry = Digging.Entry(_draws.Draw());
        var (x, y) = JobSearch.NodeAt(_movement.Map, entry, settler.X, settler.Y);
        if (mine is not null && _movement.Tables.DiggingOf(mine.Type) is { } digging)
        {
            ref var ground = ref _movement.Map.At(x, y);
            if (ground.DepositType == digging.Deposit && Digging.Accepts(_movement.Map, x, y))
            {
                ground.DepositAmount--;
                if (ground.DepositAmount == 0)
                {
                    ground.DepositType = 0;
                }

                next = next with { Phase = ComingUp, Dug = digging.Yields };
            }
        }

        Becomes(settler, next);

        return AddTime(settler, TryTime);
    }

    // The stretch 9 (0x43463a): the mine is no longer out of the pit head... it is at work again (status bit 4), and where the history
    // word holds only the bit of a good 15 cycles back the mine is reported empty. The word shifts left and takes a 1 for a cycle that
    // brought a good.
    bool Load(Settler settler, Mines mines, Building? mine)
    {
        // The stretch moves on before anything else (0x43463d), before the take-down below (mine-empty-* in emergency-program.txt).
        Becomes(settler, mines with { Phase = Carrying });
        var takenDown = false;
        if (mine is not null)
        {
            mine.AtWork = true;
            if (mine.Progress == EmptyWord)
            {
                // 0x4346ef: a computer player's empty mine is taken down before the message goes out (the computer player's test is bit 7 of
                // the player's byte 2, INV-0019). The miner is sent home by the take-down and finishes the stretch's other writes.
                if (_players?.IsComputer(mine.Player) == true)
                {
                    _removal?.TakeDown(mine);
                    takenDown = true;
                }

                _history.RecordBuilding(_buildings.SlotOf(mine), EventType.MineEmpty, Cause.Settlers);
            }

            mine.Progress = (ushort)((mine.Progress << 1) + (mines.Dug.IsNone ? 0 : 1));
        }

        settler.Frame = LoadingFrame;

        // simplicity: a miner the take-down sent home takes no next stretch in this turn. The original's loop dispatches the stretch its mode
        // byte names where the timer add does not carry (0x4347ba, end=next in the recording), and the recording skips the take-down, so it does
        // not show what the take-down leaves in that byte. Upgrade path: record the worker after the real take-down (Building_Remove, 0x4617fd).
        return AddTime(settler, LoadTime) && !takenDown;
    }

    // The stretch 10 (0x4347c1): the node goes. With no good he waits again (stretch 0, timer 0). With one he steps out with it (state 0xb,
    // 0x43e1d0), the bytes 12 and 13 cleared.
    bool Carry(int slot, Settler settler, int node, Mines mines)
    {
        _movement.Release(node);
        if (mines.Dug.IsNone)
        {
            Becomes(settler, mines with { Phase = Waiting, Held = false });
            settler.Timer = 0;

            return false;
        }

        _movement.Become(settler, new StepsOutWithGood { Good = mines.Dug });
        _hut.StepOutWithGood(slot, settler);

        return false;
    }
}
