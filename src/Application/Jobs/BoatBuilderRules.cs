using OpenSettlers.Domain;

namespace OpenSettlers.Application.Jobs;

/// <summary>
/// The boat builder's house and its worker (type 3, job 17; <c>docs/rules/boat-builder.md</c>): the building's handler (<c>0x42e429</c>)
/// keeps the rank of its flag's request for planks, the start routine of the job at the door (<c>0x43d475</c>) writes the request, and state
/// 0x29 (<c>0x432c01</c>) takes a plank out of the building's fill, works seven strokes of 0x580 clock units on a boat (the first stretch
/// is 0x9f), and sends the worker out with it (state 0xb, <c>0x43e1d0</c>), who lays it on the flag and goes back in. It is the rules
/// module of the boat builder job (<see cref="JobRules{TJob}"/>).
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class BoatBuilderRules(JobParts parts) : JobRules<BoatBuilder>(parts)
{
    readonly SettlerMovement _movement = parts.Movement;
    readonly FlagTable _flags = parts.Flags;
    readonly GameHistory _history = parts.History;
    readonly HutWork _hut = parts.Hut;
    readonly DistributionSettings[] _settings = parts.Settings;
    readonly PlayerBlocks? _players = parts.Players;

    // The frames of the work (0x432c75, 0x432d42), the time to the first stroke (0x432c7d), and what each further stroke adds (0x432d4d).
    const int StartFrame = 0x92;
    const int StrokeFrame = 0x91;
    const ushort FirstStretch = 0x9f;
    const int Stretch = 0x580;

    // The values of byte 11: the first stroke, and the one after the seventh raised the progress, at which the boat is ready.
    const int FirstStroke = 1;
    const int BoatReady = 9;

    /// <summary>A layout stands him in a finished house.</summary>
    public override bool CanStandInHut => true;

    /// <summary>Registers the behaviour of the boat builder's work.</summary>
    public override void Register(ActivityRegistry registry) =>
        registry.Register<MakesBoats>((slot, settler, _) => Work(slot, settler));

    /// <inheritdoc />
    public override void Start(int slot, Settler settler, Building building)
    {
        _movement.Release(_movement.Map.Index(settler.X, settler.Y));
        var residue = _movement.ResidueOf(settler.Activity);
        if (residue.Mode != 0)
        {
            FoodHutRequest.Ask(_movement, _flags, building, Good.Plank);
        }

        _movement.Become(settler, new MakesBoats { Stroke = 0 }, residue with { Mode = 0 });
    }

    /// <summary>
    /// The handler of the boat builder's type (<c>0x42e429</c>) after its request for a worker, in the turn of each building that is no site:
    /// with the worker inside or the request just made found no worker or made one (<see cref="FoodHutRequest.KeepsRank"/>), the rank of the
    /// flag's request for planks is the player's start rank (<see cref="DistributionSetting.BoatBuilderPlanks"/>) shifted right by the planks the
    /// house holds, on site and on the way, and 0 where it holds eight or more or the player is in a plank emergency
    /// (<see cref="EmergencyState.PlankShortage"/>, <c>0x42e4a4</c>). A building of another type is left alone.
    /// </summary>
    public override void Turn(Building house)
    {
        if (house.Type != BuildingType.BoatBuilder || !FoodHutRequest.KeepsRank(house))
        {
            return;
        }

        var rank = _players?.Emergency(house.Player) is { PlankShortage: true }
            ? (byte)0
            : FoodHutRequest.RankOf(
                house,
                _movement.Tables.FillCounterOf(Good.Plank),
                _settings[house.Player].Rank(DistributionSetting.BoatBuilderPlanks)
            );
        FoodHutRequest.SetRank(_movement, _flags, house, Good.Plank, rank);
    }

    // State 0x29 (0x432c01). Waiting (byte 11 is 0) without a plank on site he changes nothing. With one he takes it out of the fill, sets the
    // boat's progress to 0 and byte 11 to 1, and claims the node. Working, the time since the stamp comes off the timer, and where it has run
    // out the next stroke follows.
    void Work(int slot, Settler settler)
    {
        var node = _movement.Map.Index(settler.X, settler.Y);
        var makes = (MakesBoats)settler.Activity;
        var done = false;
        if (makes.Stroke == 0)
        {
            var planks = _movement.Tables.FillCounterOf(Good.Plank);
            if (_movement.BuildingAt(node) is { } house && TwoInputRequest.HasOnSite(house, planks))
            {
                TwoInputRequest.TakeOnSite(house, planks);
                house.BoatProgress = 0;
                _movement.Become(settler, new MakesBoats { Stroke = FirstStroke });
                settler.Frame = StartFrame;
                settler.Timer = FirstStretch;
                settler.Stamp = _movement.Clock;
                _movement.Occupy(node, slot);
            }
        }
        else if (_movement.TimerRan(settler))
        {
            done = NextStroke(settler, node, makes.Stroke);
        }

        _history.RecordSettler(slot, EventType.MakesBoats, Cause.Settlers);
        if (done)
        {
            _hut.StepOutWithNewGood(slot, settler);
        }
    }

    // The loop at 0x432cea: true where the boat leaves the house.
    bool NextStroke(Settler settler, int node, int stroke)
    {
        var house = _movement.BuildingAt(node)!;
        while (true)
        {
            stroke++;
            if (stroke == BoatReady)
            {
                // With a settler on the flag's node (south-east of the door, 0x432d63 to 0x432d95) the boat stays shown: byte 11 goes back to 8
                // and the timer to 0, so the next turn that any time passed in tries again.
                if (_movement.Occupant(_movement.Neighbour(settler, 1).Index) is not null)
                {
                    _movement.Become(settler, new MakesBoats { Stroke = BoatReady - 1 });
                    settler.Timer = 0;

                    return false;
                }

                house.BoatProgress = 0;
                _movement.Release(node);
                _movement.Become(settler, new StepsOutWithGood { Good = Good.Boat });

                return true;
            }

            _movement.Become(settler, new MakesBoats { Stroke = stroke });
            house.BoatProgress++;
            settler.Frame = StrokeFrame;
            if (SettlerMovement.AddToTimer(settler, Stretch))
            {
                return false;
            }
        }
    }
}
