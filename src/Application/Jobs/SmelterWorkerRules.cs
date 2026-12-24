using OpenSettlers.Domain;

namespace OpenSettlers.Application.Jobs;

/// <summary>
/// The iron smelter and the gold smelter with their smelter worker (<c>docs/rules/smelting.md</c>): the building's handler (<c>0x42de2e</c>,
/// <c>0x42df73</c>) keeps the ranks of its flag's two requests, the start routine of job 10 at the door (<c>0x43d035</c>) writes them, and
/// state 0x1e (<c>0x434133</c>) takes a coal and an ore out of the building's fill, works in stretches of 0x180 clock units, and sends the
/// worker out with the iron or the gold (state 0xb, <c>0x43e1d0</c>), who lays it on the flag (state 0xd, <c>0x43c6aa</c>) and goes back in.
/// **Not ported:** the player statistic the step out counts (the goods made). It is the rules module of the smelter worker job
/// (<see cref="JobRules{TJob}"/>) and takes the two-input request (<see cref="TwoInputRequest"/>) from its parts.
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class SmelterWorkerRules(JobParts parts) : JobRules<SmelterWorker>(parts)
{
    readonly SettlerMovement _movement = parts.Movement;
    readonly FlagTable _flags = parts.Flags;
    readonly GameHistory _history = parts.History;
    readonly HutWork _hut = parts.Hut;
    readonly DistributionSettings[] _settings = parts.Settings;

    // The rank the ore's request starts from, an immediate of the handlers (0x42df4f).
    const byte OreRankBase = 0xff;

    // The time of a stretch of the work: the timer's start (0x4341ed) and what each stretch adds (0x434279).
    const ushort FirstStretch = 0x17f;
    const int Stretch = 0x180;

    // The stretches counted down from (0x4341e5), and the frames of the work: 0x82 for the iron smelter, 0x81 for the gold smelter.
    const int StretchCount = 0x14;
    const int IronFrame = 0x82;
    const int GoldFrame = 0x81;

    // Byte 11 of a working settler (the complement of 0), the byte 13 of the types (0 iron, 0xff gold), and the low byte of the word at 12.
    const int WorkingMode = 0xff;
    const int GoldMark = 0xff00;
    const int CountMask = 0xff;

    /// <summary>Registers the behaviour of the smelter worker's work.</summary>
    public override void Register(ActivityRegistry registry) =>
        registry.Register<Smelts>((slot, settler, _) => Work(slot, settler));

    /// <summary>
    /// The handler of the smelter's type (<c>0x42de2e</c>, <c>0x42df73</c>) after its request for a worker, in the turn of each building that is
    /// no site: with the worker inside, or on the turn of the request, the rank of the flag's request
    /// for coal is the player's start rank (<see cref="DistributionSetting.IronSmelterCoal"/> or
    /// <see cref="DistributionSetting.GoldSmelterCoal"/>) shifted right by the coals the building holds, on site and on the way, and the rank
    /// of the request for the ore is 0xff shifted right by its ores; each is 0 where the building holds eight or more. A building of another
    /// type is left alone.
    /// </summary>
    public override void Turn(Building smelter)
    {
        // A smelter's request makes its worker of a settler without a job, and then the handler writes both ranks (0x42de94, 0x42dfd9), with no
        // class before the start routine. The program writes them on the turn of the request alone; the engine keeps them on every turn while
        // the worker is on the way (inferred as unobservable, docs/rules/smelting.md).
        if (
            !IsSmelter(smelter)
            || smelter.Constructing
            || !(smelter.WorkerOnTheWay || FoodHutRequest.KeepsRank(smelter))
        )
        {
            return;
        }

        TwoInputRequest.KeepRanks(
            _movement,
            _flags,
            smelter,
            Good.Coal,
            _settings[smelter.Player].Rank(CoalOf(smelter.Type)),
            OreOf(smelter.Type),
            OreRankBase
        );
    }

    /// <summary>
    /// The start routine of job 10 (<c>0x43d035</c>), run where the worker has stepped through the door: he leaves the smelter's node, the
    /// byte 13 takes 0 for the iron smelter and 0xff for the gold smelter, and where the mode byte he walked in with is not 0 (the first time,
    /// not after he put metal down) the flag asks for coal in the first word and for the ore in the second, each with rank 0. He then waits
    /// for coal and ore.
    /// </summary>
    public override void Start(int slot, Settler settler, Building smelter)
    {
        _movement.Release(_movement.Map.Index(settler.X, settler.Y));
        var residue = _movement.ResidueOf(settler.Activity);
        if (residue.Mode != 0)
        {
            TwoInputRequest.Ask(_movement, _flags, smelter, Good.Coal, OreOf(smelter.Type));
        }

        var target = (residue.Target & CountMask) | (smelter.Type == BuildingType.IronSmelter ? 0 : GoldMark);
        _movement.Become(settler, new Smelts { Phase = 0 }, residue with { Mode = 0, Target = target });
    }

    // Whether the worker smelts gold: he works in a gold smelter. The original reads the byte 13 the start routine wrote from the type (0 iron,
    // 0xff gold); the engine keeps that byte in the residue for the exporter alone and reads the building's type.
    static bool IsGold(Building? smelter) => smelter?.Type == BuildingType.GoldSmelter;

    static bool IsSmelter(Building building) =>
        building.Type == BuildingType.IronSmelter || building.Type == BuildingType.GoldSmelter;

    static Good OreOf(BuildingType type) => type == BuildingType.IronSmelter ? Good.IronOre : Good.GoldOre;

    static DistributionSetting CoalOf(BuildingType type) =>
        type == BuildingType.IronSmelter ? DistributionSetting.IronSmelterCoal : DistributionSetting.GoldSmelterCoal;

    // State 0x1e (0x434133). Waiting (byte 11 is 0), without a coal on site or without an ore on site (the high nibbles of the fill bytes
    // their goods count in, as the request counts them)
    // he changes nothing. With both he takes one of each out of the fill, marks the building as working (bit 4 of its status), sets byte 11
    // to 0xff, the frame to that of his type, the count to 0x14, the timer to 0x17f, the stamp to the clock, and claims the node. Working,
    // the time since the stamp comes off the timer, and where it has run out the next stretch follows: a count of 0 ends the work, else the
    // count falls, the node is let go where it reaches 0, and 0x180 is added to the timer, which the next stretch follows at once
    // where that leaves it behind. At the end the building is no longer working and he steps out with the iron or the gold.
    void Work(int slot, Settler settler)
    {
        var node = _movement.Map.Index(settler.X, settler.Y);
        var smelts = (Smelts)settler.Activity;
        var done = false;
        if (smelts.Phase == 0)
        {
            var tables = _movement.Tables;
            var coal = tables.FillCounterOf(Good.Coal);
            if (
                _movement.BuildingAt(node) is { } smelter
                && tables.FillCounterOf(OreOf(smelter.Type)) is var ore
                && TwoInputRequest.HasOnSite(smelter, coal)
                && TwoInputRequest.HasOnSite(smelter, ore)
            )
            {
                smelter.AtWork = true;
                TwoInputRequest.TakeOnSite(smelter, coal);
                TwoInputRequest.TakeOnSite(smelter, ore);
                _movement.Become(settler, new Smelts { Phase = 1, Remaining = StretchCount });
                settler.Frame = IsGold(smelter) ? GoldFrame : IronFrame;
                settler.Timer = FirstStretch;
                settler.Stamp = _movement.Clock;
                _movement.Occupy(node, slot);
            }
        }
        else if (_movement.TimerRan(settler))
        {
            done = NextStretch(slot, settler, node, smelts);
        }

        _history.RecordSettler(slot, EventType.Smelts, Cause.Settlers);
        if (done)
        {
            _hut.StepOutWithGood(slot, settler);
        }
    }

    // The loop at 0x43425a: true where the metal is ready.
    bool NextStretch(int slot, Settler settler, int node, Smelts smelts)
    {
        var remaining = smelts.Remaining;
        var phase = smelts.Phase;
        while (true)
        {
            if (remaining == 0)
            {
                var smelter = _movement.BuildingAt(node);
                if (smelter is not null)
                {
                    smelter.AtWork = false;
                }

                _movement.Become(settler, new StepsOutWithGood { Good = IsGold(smelter) ? Good.Gold : Good.Iron });

                return true;
            }

            remaining--;
            if (remaining == 0)
            {
                _movement.Release(node);
                phase = 2;
            }

            _movement.Become(settler, new Smelts { Phase = phase, Remaining = remaining });
            if (SettlerMovement.AddToTimer(settler, Stretch))
            {
                return false;
            }
        }
    }
}
