using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The weaponsmith's building (type 0x14) with its worker (job 19) (<c>docs/rules/weaponsmithing.md</c>): the building's handler (<c>0x42e68c</c>)
/// keeps the ranks of its flag's two requests, the start routine of job 19 at the door (<c>0x43d5fd</c>) writes them, and state 0x27
/// (<c>0x4330be</c>) makes the weapons in seven strokes of 0x240 clock units and sends the worker out with each on his hands (state 0xb,
/// <c>0x43e1d0</c>), who lays it on the flag (state 0xd, <c>0x43c6aa</c>) and goes back in. One coal and one iron make a pair: the status bit 3 of
/// the building (<see cref="Building.SecondOfPair"/>) is clear at the first weapon, which takes a coal and an iron and is the sword, and set at the
/// second, which takes nothing and is the shield. **Not ported:** the player statistic the step out counts (the goods made). It is the rules
/// module of the Weaponsmith job (<see cref="JobRules{TJob}"/>) and takes the two-input request (<see cref="TwoInputRequest"/>) from its parts.
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class WeaponsmithRules(JobParts parts) : JobRules<Weaponsmith>(parts)
{
    readonly SettlerMovement _movement = parts.Movement;
    readonly FlagTable _flags = parts.Flags;
    readonly GameHistory _history = parts.History;
    readonly HutWork _hut = parts.Hut;
    readonly DistributionSettings _settings = parts.Settings;

    // The frame of the work (0x433171), the timer's start (0x433175), and what each stroke adds (0x4331f9).
    const int WorkFrame = 0x8f;
    const ushort FirstStroke = 0x23f;
    const int Stroke = 0x240;

    // The stroke at which the work is over (0x4331f0).
    const int LastStroke = 7;

    // The fill bytes count the goods on site in their high nibble.
    const int OnSite = 0xf0;
    const int OneOnSite = 0x10;

    /// <summary>Registers the behaviour of the weaponsmith's work.</summary>
    public override void Register(ActivityRegistry registry) =>
        registry.Register<MakesWeapons>((slot, settler, _) => Work(slot, settler));

    /// <summary>
    /// The handler of the weaponsmith's type (<c>0x42e68c</c>) after its request for a worker, in the turn of each building that is no site: with
    /// the worker inside, or where the request it just made found no worker, the rank of the flag's request for coal is the player's start rank
    /// (<see cref="DistributionSetting.WeaponsmithCoal"/>, <c>0x42e73f</c>) shifted right by the coals the building holds, on site and on the way,
    /// and the rank of the request for iron the start rank <see cref="DistributionSetting.WeaponsmithIron"/> (<c>0x42e7b0</c>) shifted right by its
    /// irons; each is 0 where the building holds eight or more. A building of another type is left alone.
    /// </summary>
    public override void Turn(Building smith)
    {
        if (smith.Type != BuildingType.Weaponsmith || smith.Constructing || !(smith.WorkerInside || smith.RequestFailed))
        {
            return;
        }

        TwoInputRequest.KeepRanks(
            _movement,
            _flags,
            smith,
            Good.Coal,
            _settings.Rank(DistributionSetting.WeaponsmithCoal),
            Good.Iron,
            _settings.Rank(DistributionSetting.WeaponsmithIron)
        );
    }

    /// <summary>
    /// The start routine of job 19 (<c>0x43d5fd</c>), run where the worker has stepped through the door: he leaves the building's node, and where
    /// the mode byte he walked in with is not 0 (the first time, not after he put a weapon down) the flag asks for coal in the first word and for
    /// iron in the second, each with rank 0. He then waits (state 0x27, byte 11 0).
    /// </summary>
    public override void Start(int slot, Settler settler, Building smith)
    {
        _movement.Release(_movement.Map.Index(settler.X, settler.Y));
        var residue = _movement.ResidueOf(settler.Activity);
        if (residue.Mode != 0)
        {
            TwoInputRequest.Ask(_movement, _flags, smith, Good.Coal, Good.Iron);
        }

        _movement.Become(settler, new MakesWeapons { Stroke = 0 }, residue with { Mode = 0 });
    }

    // Whether the building has a good on site in the fill byte its counter names (the high nibble).
    static bool OnSiteOf(Building building, FillCounter counter) => (building.FillOf(counter) & OnSite) != 0;

    // State 0x27 (0x4330be). Waiting (byte 11 is 0), at the first of a pair (status bit 3 clear) without a coal on site or without an iron on site he
    // changes nothing; with both he takes one of each out of the fill. At the second of a pair he takes nothing. Then he marks the building as working
    // (bit 4), sets byte 11 to 1, the frame to 0x8f, the timer to 0x23f, the stamp to the clock, and claims the node. Working, the time since the
    // stamp comes off the timer, and where it has run out the strokes follow: byte 11 rises, the seventh ends the work, any other adds 0x240 to the
    // timer, and the next stroke follows at once where that leaves it behind (the sum carries not). At the end the building is no longer working,
    // the node is let go, the bit 3 flips, and he steps out with the sword (good 25, the bit was clear) or the shield (good 26, it was set).
    void Work(int slot, Settler settler)
    {
        var node = _movement.Map.Index(settler.X, settler.Y);
        var makes = (MakesWeapons)settler.Activity;
        var done = false;
        if (_movement.BuildingAt(node) is { } smith)
        {
            if (makes.Stroke == 0)
            {
                Begin(slot, settler, node, smith);
            }
            else if (_movement.TimerRan(settler))
            {
                done = NextStroke(settler, node, smith, makes.Stroke);
            }
        }

        _history.RecordSettler(slot, EventType.MakesWeapons, Cause.Settlers);
        if (done)
        {
            _hut.StepOutWithGood(slot, settler);
        }
    }

    void Begin(int slot, Settler settler, int node, Building smith)
    {
        if (!smith.SecondOfPair)
        {
            var tables = _movement.Tables;
            var coal = tables.FillCounterOf(Good.Coal);
            var iron = tables.FillCounterOf(Good.Iron);
            if (!OnSiteOf(smith, coal) || !OnSiteOf(smith, iron))
            {
                return;
            }

            smith.SetFill(coal, smith.FillOf(coal) - OneOnSite);
            smith.SetFill(iron, smith.FillOf(iron) - OneOnSite);
        }

        smith.AtWork = true;
        _movement.Become(settler, new MakesWeapons { Stroke = 1 });
        settler.Frame = WorkFrame;
        settler.Timer = FirstStroke;
        settler.Stamp = _movement.Clock;
        _movement.Occupy(node, slot);
    }

    // The loop at 0x4331e6: true where the weapon is ready.
    bool NextStroke(Settler settler, int node, Building smith, int stroke)
    {
        while (true)
        {
            stroke++;
            if (stroke == LastStroke)
            {
                smith.AtWork = false;
                _movement.Release(node);
                var shield = smith.SecondOfPair;
                smith.SecondOfPair = !shield;
                _movement.Become(settler, new StepsOutWithGood { Good = shield ? Good.Shield : Good.Sword });

                return true;
            }

            _movement.Become(settler, new MakesWeapons { Stroke = stroke });
            var carried = settler.Timer + Stroke > ushort.MaxValue;
            settler.Timer = (ushort)(settler.Timer + Stroke);
            if (carried)
            {
                return false;
            }
        }
    }
}
