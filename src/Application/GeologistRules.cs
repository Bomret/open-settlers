using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The geologist's work (<c>docs/rules/geologist.md</c>): a settler sent to a flag searches the mountain around it, puts the sign of a
/// node's deposit on each node he tests, and goes home. It is the rules module of the geologist job (<see cref="JobRules{TJob}"/>).
/// At the flag he takes state 0x2a, which at each turn draws up to eight nodes of the first 64 spiral entries around his node: a node
/// with no object and a mountain triangle sends him out along the vector to it; two draws of a node that holds a sign, or eight that
/// give no node, send him home. On the node he waits (state 0x2b), reads its deposit, shows the sign and reports a find, waits again,
/// and walks back. At the flag he starts again where the flag still stands as his player's; else he walks home.
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class GeologistRules(JobParts parts) : JobRules<Geologist>(parts)
{
    readonly SettlerMovement _movement = parts.Movement;
    readonly IRandomDraws _draws = parts.Draws;
    readonly HutWork _hut = parts.Hut;
    readonly GameHistory _history = parts.History;

    // The draws of one search (the counter 7 of 0x432a3d, run until it borrows) and the signs he may meet before he goes home (0x432a4a).
    const int DrawsPerSearch = 8;
    const int SignsToStop = 2;

    // The direction of the tile north-west of a node (the offset at +0x14 of the state block, 0x432aff).
    const int NorthWest = 4;

    // The time he waits on the node before he reads it (0x4384d9), and after the sign is down (0x432a0a), and the frames of the two waits
    // (0x4384d1, 0x432976).
    const int TestWait = 0x30f;
    const int ShownWait = 0x40;
    const int TestFrame = 0x8d;
    const int ShownFrame = 0x8e;

    // The spiral entries 1 to 60 around his node that a sign of the same type keeps the report back (0x43299a, the counter 0x3b run until it borrows).
    const int ReportRange = 60;

    Map Map => _movement.Map;

    /// <inheritdoc />
    public override Cause Cause => Cause.Geology;

    /// <summary>The geologist's search: spiral entries 1 to 64 around his node, a node with no object and a mountain triangle on it or on the tile north-west of it.</summary>
    public override JobSearch? Search { get; } =
        new()
        {
            First = 1,
            Count = 64,
            Accepts = CanTest,
        };

    JobSearch Searching => Search!;

    /// <summary>Registers the behaviour of the geologist's search and test.</summary>
    public override void Register(ActivityRegistry registry)
    {
        registry.Register<LooksForDeposit>((slot, settler, _) => SearchGround(slot, settler));
        registry.Register<TestsGround>((slot, settler, _) => Test(slot, settler));
    }

    // A node he tests: no object stands on it, and a triangle of the node's tile or of the tile north-west of it is mountain (0x432a8f to 0x432b46).
    static bool CanTest(Map map, int x, int y)
    {
        ref var node = ref map.At(x, y);
        if (node.Object.Exists)
        {
            return false;
        }

        if (IsMountain(ref node))
        {
            return true;
        }

        var (dx, dy) = Direction.Steps[NorthWest];

        return IsMountain(ref map.At(x + dx, y + dy));
    }

    static bool IsMountain(ref Node node) =>
        node.Lower.Kind == TerrainKind.Mountain || node.Upper.Kind == TerrainKind.Mountain;

    // State 0x2a (0x432a3d). No timer is read: each turn he draws up to eight times from the generator.
    void SearchGround(int slot, Settler settler)
    {
        SearchTurn(settler);
        _hut.RecordWork(slot, EventType.SearchGround);
    }

    void SearchTurn(Settler settler)
    {
        var signs = SignsToStop;
        for (var tries = 0; tries < DrawsPerSearch; tries++)
        {
            var entry = Searching.Entry(_draws.Draw());
            var (x, y) = JobSearch.NodeAt(Map, entry, settler.X, settler.Y);
            if (Map.At(x, y).Object.IsSign && --signs == 0)
            {
                break;
            }

            if (Searching.Accepts(Map, x, y))
            {
                // The vector to the node is the spiral's offset, and the way back its negation (0x432b82 to 0x432bd0).
                var (dx, dy) = Spiral.Offsets[entry];
                settler.Activity = new WalksFree
                {
                    Trip = new Trip
                    {
                        Remaining = new Vector(dx, dy),
                        Purpose = new ToDeposit { Back = new Vector(-dx, -dy) },
                    },
                };
                settler.Stamp = _movement.Clock;

                return;
            }
        }

        // No node, or two signs: he walks home (0x432b53), with the walk's target 0 and the storage mode.
        settler.Activity = new Walks
        {
            Errand = new ToStorage(),
            Heading = new Heading { Value = 0 },
        };
        settler.Timer = 0;
    }

    /// <summary>
    /// The arrival at the end of a free walk (<c>0x43848f</c>). On the node he found, he takes the way back as his vector and, where an object
    /// stands on the node now, turns back at once; else he waits to read it (state 0x2b, frame 0x8d, 0x30f units). At the flag on the way
    /// back he searches again where the flag stands as his player's (an object 1 on the node, owned as his byte's low bits say), else he
    /// walks home (state 0x19). The walk home ends as every walk home does.
    /// </summary>
    public override void Arrive(int slot, Settler settler)
    {
        var trip = ((WalksFree)settler.Activity).Trip;
        if (trip.Purpose is ToDeposit deposit)
        {
            if (Map.At(settler.X, settler.Y).Object.Exists)
            {
                GoBack(settler, deposit.Back);
            }
            else
            {
                settler.Activity = new TestsGround
                {
                    Back = deposit.Back,
                    Shown = false,
                    Memory = trip.Memory,
                };
                settler.Frame = TestFrame;
                settler.Timer = TestWait;
            }

            _hut.RecordWork(slot, EventType.Arrive);

            return;
        }

        if (trip.Purpose is not BackToHut)
        {
            // The walk home (0x4385ab).
            _hut.ArriveHome(slot, settler);

            return;
        }

        ref var node = ref Map.At(settler.X, settler.Y);
        if (node.Object.Kind == MapObjectKind.Flag && node.Owner.PlayerNumber == settler.Player)
        {
            _movement.Become(settler, new LooksForDeposit());
        }
        else
        {
            _movement.Become(settler, new SearchesHome());
        }

        settler.Timer = 0;
        _hut.RecordWork(slot, EventType.Arrive);
    }

    // The way back to the flag along the vector, with nothing carried (0x432a12, 0x4384ef).
    static void GoBack(Settler settler, Vector back)
    {
        settler.Activity = new WalksFree
        {
            Trip = new Trip
            {
                Remaining = back,
                Purpose = new BackToHut { Carrying = false },
            },
        };
        settler.Timer = 0;
    }

    // State 0x2b (0x4328a9). When the timer has run out: after the sign is shown he turns back; before it, a node that holds an object turns
    // him back, a node with no deposit byte gets the sign that nothing was found and he turns back, and any other gets its sign, a frame, a
    // report where none of the type lies near, and 0x40 more units of waiting.
    void Test(int slot, Settler settler)
    {
        var shown = TestTurn(settler);
        _hut.RecordWork(slot, EventType.TestGround, shown is { } sign ? $"sign-{sign.SignedDepositType}" : null);
    }

    MapObject? TestTurn(Settler settler)
    {
        if (!_movement.TimerRan(settler))
        {
            return null;
        }

        var test = (TestsGround)settler.Activity;
        ref var node = ref Map.At(settler.X, settler.Y);
        if (test.Shown || node.Object.Exists)
        {
            GoBack(settler, test.Back);

            return null;
        }

        var sign = MapObject.SignOf(node.DepositType, node.DepositAmount);
        node.Object = sign;
        if (sign.IsNothingFound)
        {
            GoBack(settler, test.Back);

            return sign;
        }

        settler.Activity = test with { Shown = true };
        settler.Frame = ShownFrame;
        Report(settler, sign);
        var old = settler.Timer;
        settler.Timer = (ushort)(old + ShownWait);
        if (settler.Timer >= old)
        {
            GoBack(settler, test.Back);
        }

        return sign;
    }

    // The report of a find (0x431c31 posts it): where no sign of the same type, whatever its amount, lies within the first 60 spiral entries
    // around his node (0x4329c7: the code's bit 0 and the node's bit 7 are not compared). The history gets the find; nothing reads it.
    void Report(Settler settler, MapObject sign)
    {
        for (var entry = 1; entry <= ReportRange; entry++)
        {
            var (x, y) = JobSearch.NodeAt(Map, entry, settler.X, settler.Y);
            if (Map.At(x, y).Object.ShowsSameDepositAs(sign))
            {
                return;
            }
        }

        var slot = Parts.Movement.Occupant(Map.Index(settler.X, settler.Y));
        _history.RecordSettler(
            slot,
            EventType.FoundDeposit,
            Cause.Geology,
            $"type-{sign.SignedDepositType}@{settler.X},{settler.Y}"
        );
    }
}
