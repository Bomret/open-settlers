using System;
using System.Collections.Generic;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Jobs;

/// <summary>
/// The toolmaker's building and its worker (type 0x13, job 18; <c>docs/rules/toolmaking.md</c>): the building's handler (<c>0x42e522</c>) keeps the
/// ranks of its flag's two requests for a plank and an iron, the start routine of job 18 at the door (<c>0x43d511</c>) writes them, and state
/// 0x28 (<c>0x432e04</c>) takes a plank and an iron out of the building's fill, works in three stretches of 0x600 clock units (the first 0x5ff),
/// picks the tool by the player's nine tool weights with one draw of the game's generator, and sends the worker out with it (state 0xb,
/// <c>0x43e1d0</c>), who lays it on the flag (state 0xd, <c>0x43c6aa</c>) and goes back in. In a plank emergency of the player's emergency
/// program (<see cref="EmergencyState.PlankShortage"/>, <c>0x42e59d</c>, the test of the flag byte's bit 1) the handler sets the plank rank to 0. **Not ported:** the player
/// statistic the step out counts (the goods made). It is the rules module of the toolmaker job (<see cref="JobRules{TJob}"/>) and takes the two-input request
/// (<see cref="TwoInputRequest"/>) from its parts.
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class ToolmakerRules(JobParts parts) : JobRules<Toolmaker>(parts)
{
    readonly SettlerMovement _movement = parts.Movement;
    readonly FlagTable _flags = parts.Flags;
    readonly GameHistory _history = parts.History;
    readonly HutWork _hut = parts.Hut;
    readonly DistributionSettings[] _settings = parts.Settings;
    readonly PlayerBlocks? _players = parts.Players;
    readonly IRandomDraws _draws = parts.Draws;

    // The frame of the work (0x432e84 to 0x432e8c), the time the first stretch takes (the timer's start), and what each further stretch adds
    // (0x432f0c).
    const int WorkFrame = 0x90;
    const ushort FirstStretch = 0x5ff;
    const int Stretch = 0x600;

    // The stretches of the work: the byte 11 counts them up from 0, which waits for the goods, to the one after which the tool is ready.
    const int FirstStroke = 1;
    const int ToolReady = 4;

    // The weights the pick sums are held in steps of 16 (the sum is shifted right by 4).
    const int WeightShift = 4;

    /// <summary>
    /// The nine tool weights in the order of the original's words (<c>-0x80</c> to <c>-0x70</c> of the player block), each with the tool it
    /// weighs: the work walks them from the good 16 on, so the weight at <c>-0x80 + 2k</c> weighs the good <c>16 + k</c>
    /// (<c>docs/rules/toolmaking.md</c>).
    /// </summary>
    public static IReadOnlyList<(DistributionSetting Weight, Good Tool)> Tools { get; } =
    [
        (DistributionSetting.ShovelWeight, Good.Shovel),
        (DistributionSetting.HammerWeight, Good.Hammer),
        (DistributionSetting.FishingRodWeight, Good.FishingRod),
        (DistributionSetting.ButcherKnifeWeight, Good.ButcherKnife),
        (DistributionSetting.ScytheWeight, Good.Scythe),
        (DistributionSetting.HatchetWeight, Good.Hatchet),
        (DistributionSetting.SawWeight, Good.Saw),
        (DistributionSetting.PickaxeWeight, Good.Pickaxe),
        (DistributionSetting.PliersWeight, Good.Pliers),
    ];

    /// <summary>Registers the behaviour of the toolmaker's work.</summary>
    public override void Register(ActivityRegistry registry) =>
        registry.Register<MakesTools>((slot, settler, _) => Work(slot, settler));

    /// <summary>
    /// The handler of the toolmaker's type (<c>0x42e522</c>) after its request for a worker, in the turn of each building that is no site: with
    /// the worker inside or the request just made found no worker (<see cref="FoodHutRequest.KeepsRank"/>, as the mill's), the rank of the flag's request for planks is the
    /// player's start rank (<see cref="DistributionSetting.ToolmakerPlanks"/>) shifted right by the planks the building holds, on site and on the
    /// way, and the rank of the request for iron is that of <see cref="DistributionSetting.ToolmakerIron"/> shifted right by its irons; each is 0
    /// where the building holds eight or more. A building of another type is left alone.
    /// </summary>
    public override void Turn(Building toolmaker)
    {
        // 0x42e588: a request that found no worker leaves the generation word 0xffff (0x42c720, 0x42c75d), so the bit-6 test holds and the
        // ranks stay, as the mill's (toolmaker-asks-fails in emergency-program.txt). Not ported: the limit exit 0x42c71e and the ranks
        // after a request that made the worker of a settler without a job (docs/rules/construction.md, "What a request leaves").
        if (toolmaker.Type != BuildingType.Toolmaker || !FoodHutRequest.KeepsRank(toolmaker))
        {
            return;
        }

        TwoInputRequest.KeepRanks(
            _movement,
            _flags,
            toolmaker,
            Good.Plank,
            _players?.Emergency(toolmaker.Player) is { PlankShortage: true }
                ? (byte)0
                : _settings[toolmaker.Player].Rank(DistributionSetting.ToolmakerPlanks),
            Good.Iron,
            _settings[toolmaker.Player].Rank(DistributionSetting.ToolmakerIron)
        );
    }

    /// <summary>
    /// The start routine of job 18 (<c>0x43d511</c>), run where the worker has stepped through the door: he leaves the building's node, and
    /// where the mode byte he walked in with is not 0 (the first time, not after he put a tool down) the flag asks for planks in the first word
    /// and for iron in the second, each with rank 0. He then waits for a plank and an iron.
    /// </summary>
    public override void Start(int slot, Settler settler, Building toolmaker)
    {
        _movement.Release(_movement.Map.Index(settler.X, settler.Y));
        var residue = _movement.ResidueOf(settler.Activity);
        if (residue.Mode != 0)
        {
            TwoInputRequest.Ask(_movement, _flags, toolmaker, Good.Plank, Good.Iron);
        }

        _movement.Become(settler, new MakesTools { Stroke = 0 }, residue with { Mode = 0 });
    }

    /// <summary>
    /// The index of the tool the pick takes (<c>0x432f15</c> onward): <paramref name="weights"/> are the nine tool weights in the
    /// order of the words, <paramref name="draw"/> the generator's draw. The weights are summed and the sum divided by 16. A sum of 0 picks by
    /// the draw alone, <c>draw * 9 / 65536</c>, so each tool is as likely as another. Otherwise the draw takes the point <c>sum * draw /
    /// 65536</c> on the line of the weights and the pick is the first tool at which the running sum divided by 16 passes it, so a tool
    /// of weight 0 is never picked.
    /// </summary>
    public static int Pick(ReadOnlySpan<ushort> weights, ushort draw)
    {
        var total = 0;
        foreach (var weight in weights)
        {
            total += weight;
        }

        total >>= WeightShift;
        if (total == 0)
        {
            return draw * weights.Length >> 16;
        }

        var point = (long)total * draw >> 16;
        var running = 0;
        for (var index = 0; index < weights.Length; index++)
        {
            running += weights[index];
            if (running >> WeightShift > point)
            {
                return index;
            }
        }

        return weights.Length - 1;
    }

    // State 0x28 (0x432e04). Waiting (byte 11 is 0), without a plank on site or without an iron on site (the high nibbles of the fill bytes
    // their goods count in, as the request counts them) he changes nothing. With both he takes one of each out of the fill, sets byte 11 to 1,
    // the frame to 0x90, the timer to 0x5ff, the stamp to the clock, and claims the node. Working, the time since the stamp comes off the timer,
    // and where it has run out the next stretch follows: byte 11 rises, and below 4 it adds 0x600 to the timer, which the next stretch follows at
    // once where that leaves it behind. At 4 the node is let go, the tool is picked, and he steps out with it.
    void Work(int slot, Settler settler)
    {
        var node = _movement.Map.Index(settler.X, settler.Y);
        var makes = (MakesTools)settler.Activity;
        var done = false;
        if (makes.Stroke == 0)
        {
            var tables = _movement.Tables;
            var planks = tables.FillCounterOf(Good.Plank);
            var iron = tables.FillCounterOf(Good.Iron);
            if (
                _movement.BuildingAt(node) is { } toolmaker
                && TwoInputRequest.HasOnSite(toolmaker, planks)
                && TwoInputRequest.HasOnSite(toolmaker, iron)
            )
            {
                TwoInputRequest.TakeOnSite(toolmaker, planks);
                TwoInputRequest.TakeOnSite(toolmaker, iron);
                _movement.Become(settler, new MakesTools { Stroke = FirstStroke });
                settler.Frame = WorkFrame;
                settler.Timer = FirstStretch;
                settler.Stamp = _movement.Clock;
                _movement.Occupy(node, slot);
            }
        }
        else if (_movement.TimerRan(settler))
        {
            done = NextStroke(settler, node, makes.Stroke);
        }

        _history.RecordSettler(slot, EventType.MakesTools, Cause.Settlers);
        if (done)
        {
            _hut.StepOutWithGood(slot, settler);
        }
    }

    // The loop at 0x432ef9: true where the tool is ready.
    bool NextStroke(Settler settler, int node, int stroke)
    {
        while (true)
        {
            stroke++;
            if (stroke == ToolReady)
            {
                _movement.Release(node);
                _movement.Become(settler, new StepsOutWithGood { Good = PickTool(settler.Player) });

                return true;
            }

            _movement.Become(settler, new MakesTools { Stroke = stroke });
            if (SettlerMovement.AddToTimer(settler, Stretch))
            {
                return false;
            }
        }
    }

    // The pick of the tool at the end of the work: one draw of the generator against the player's nine weights.
    internal Good PickTool(int player)
    {
        Span<ushort> weights = stackalloc ushort[Tools.Count];
        for (var index = 0; index < Tools.Count; index++)
        {
            weights[index] = _settings[player].Word(Tools[index].Weight);
        }

        return Tools[Pick(weights, _draws.Draw())].Tool;
    }
}
