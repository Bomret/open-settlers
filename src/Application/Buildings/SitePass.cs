using System;
using System.Collections.Generic;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Buildings;

/// <summary>
/// The building pass's turn of a building site (<c>0x42d328</c>, <c>0x42d55f</c>, <c>docs/rules/construction-materials.md</c>): a large
/// site that has not started waits until the ground around it is levelled, and asks for a digger (<c>0x42d52a</c>,
/// <c>docs/rules/digging.md</c>) where none is inside or on the way and its last request did not fail; then the pass keeps the rank of the
/// requests of the site's flag for planks and stones from what the site holds on site and on the way against what it needs, so that it never
/// asks for more than it needs. A site with no worker inside or on the way, whose last request did not fail, asks for its builder
/// (<c>0x42d5fc</c>) and takes the progress word 1. The workers it asks for are those the job rules modules name for each
/// <see cref="SiteStage"/> (<see cref="JobRules.SiteWorker"/>); the pass names no job. The branches of the player's emergency program
/// (<see cref="EmergencyState"/>, <c>docs/rules/emergency-program.md</c>): a restricted player's site asks for a builder only where it is one
/// of the first three (<c>0x42d5b7</c>), and for a digger only where it is a woodcutter's, stonecutter's, or sawmill's (<c>0x42d4e9</c>); in a
/// shortage of planks every site but the first three keeps no rank for planks, and in a shortage of stones every site but the first woodcutter's
/// and sawmill's keeps none for stones. A computer player's site is also taken down at random in those cases (<c>0x42d6b9</c>,
/// <c>0x42d82d</c>): the draw is the site's progress word complemented, shifted right by 5, and the site goes where a draw is below it.
/// </summary>
/// <param name="map">The map: the heights of the ground around a large site.</param>
/// <param name="flags">The flag table: the site's flag holds its requests.</param>
/// <param name="tables">The rule tables: the size of a type and the workers' requests.</param>
/// <param name="settings">The distribution settings of each player: the site's player's plank setting gives the rank the planks start from.</param>
/// <param name="modules">The job rules modules, which name the worker of each stage of a site.</param>
/// <param name="askForWorker">The request of a worker for a building (the castle's), or null where the site asks for none.</param>
/// <param name="players">The players' blocks: each player's emergency program and whether it is a computer player; null where the game has none.</param>
/// <param name="buildings">The building table: the slot of a site, which the emergency program compares with the player's first sites.</param>
/// <param name="draws">The game's random draws, for a computer player's take-down of a site.</param>
/// <param name="removal">The removal, which takes a site down.</param>
public sealed class SitePass(
    Map map,
    FlagTable flags,
    RuleTables tables,
    DistributionSettings[] settings,
    IReadOnlyList<JobRules> modules,
    Action<Building, WorkerRequest>? askForWorker = null,
    PlayerBlocks? players = null,
    BuildingTable? buildings = null,
    IRandomDraws? draws = null,
    Removal? removal = null
)
{
    // The rank the stones start from: a constant of the routine (0x42d8ff), unlike the planks', which the player's plank setting gives.
    const byte StoneRankStart = 0xff;

    /// <summary>Runs the turn of a building site.</summary>
    public void Turn(Building site)
    {
        if (site.Site is not { } needs)
        {
            return;
        }

        if (tables.SizeOf(site.Type) == BuildingSize.Large && site.Progress == 0)
        {
            // A digger inside or on the way (status bits 6 and 7) leaves the ground to him (0x42d33b).
            if (site.WorkerInside || site.WorkerOnTheWay)
            {
                return;
            }

            if (!Levelled(site, needs.TargetHeight))
            {
                // 0x42d4a3: a site whose last request failed (status bit 2) waits for the retry scan to clear the bit; else it asks the
                // castle for a digger (0x42d52a), and the failing request sets the bit (CastleRoster.AskForWorker).
                if (!site.RequestFailed)
                {
                    // 0x42d4e9: a restricted player's site asks for a digger only where it is a woodcutter's, stonecutter's, or sawmill's;
                    // any other fails its request at once.
                    if (Emergency(site) is { Restricted: true } && !IsFirstKind(site.Type))
                    {
                        site.RequestFailed = true;
                    }
                    else
                    {
                        Ask(site, SiteStage.Levelling);
                    }
                }

                return;
            }
        }

        // 0x42d55f: a site whose bits 2, 6, and 7 are clear (no failed request, no worker inside or on the way) takes the progress word 1
        // and asks for its builder, unless its player is restricted and it is none of the first three sites: its request fails at once and
        // the pass keeps no rank (0x42d5b7).
        if (!(site.RequestFailed || site.WorkerInside || site.WorkerOnTheWay))
        {
            site.Progress = 1;
            if (Emergency(site) is { Restricted: true } restricted && !restricted.IsFirst(SlotOf(site)))
            {
                site.RequestFailed = true;

                return;
            }

            Ask(site, SiteStage.Building);
        }

        var flag = flags[site.Flag];
        var state = Emergency(site);
        if (state is { PlankShortage: true } && !state.IsFirst(SlotOf(site)))
        {
            // 0x42d66d to 0x42d6b3: no rank for planks; 0x42d6b9: and a computer player's site may go.
            if (TakesDown(site))
            {
                return;
            }

            flag.RankRequest(RequestWord.First, 0);
        }
        else
        {
            Keep(
                flag,
                RequestWord.First,
                needs.Planks,
                site.FillLow,
                settings[site.Player].Rank(DistributionSetting.ConstructionPlanks),
                site.WorkerInside
            );
        }

        if (
            state is { StoneShortage: true }
            && SlotOf(site) != state.FirstWoodcutter
            && SlotOf(site) != state.FirstSawmill
        )
        {
            // 0x42d7d6 (the first woodcutter's and sawmill's slots at 0x42d7f4 and 0x42d805): no rank for stones. **Oddity:** only the first
            // stonecutter's site (its slot is tested at 0x42d819) is a computer player's to take down here (0x42d82d).
            if (SlotOf(site) == state.FirstStonecutter && TakesDown(site))
            {
                return;
            }

            flag.RankRequest(RequestWord.Second, 0);
        }
        else
        {
            Keep(flag, RequestWord.Second, needs.Stones, site.FillHigh, StoneRankStart, site.WorkerInside);
        }
    }

    // The emergency program of the site's player where the pass runs it. The branches test the flags alone (0x42d4e9, 0x42d5b7, 0x42d66d,
    // 0x42d7d6), not the program's end: the end clears the shortage flags and the restriction goes with them.
    EmergencyState? Emergency(Building site) => players?.Emergency(site.Player);

    int SlotOf(Building site) => buildings?.SlotOf(site) ?? -1;

    // The types whose sites a restricted player may still ask a digger for (0x42d4f7 to 0x42d513).
    static bool IsFirstKind(BuildingType type) =>
        type == BuildingType.Woodcutter || type == BuildingType.Stonecutter || type == BuildingType.Sawmill;

    // A computer player's site is taken down where a draw is below the complement of its progress word shifted right by 5 (0x42d6bc to
    // 0x42d73a, and 0x42d82d on); the original tests the computer player's mark, byte 2 bit 7 (INV-0019). A person's site is never taken down.
    bool TakesDown(Building site)
    {
        if (players?.IsComputer(site.Player) != true)
        {
            return false;
        }

        var limit = (ushort)~site.Progress >> 5;
        if ((draws ?? throw new InvalidOperationException("A game with a computer player draws.")).Draw() >= limit)
        {
            return false;
        }

        (removal ?? throw new InvalidOperationException("A game with a computer player takes sites down.")).TakeDown(
            site
        );

        return true;
    }

    // The site's request for the worker of the stage, none where no module names one. Two modules that name the worker of one stage
    // are refused, so no module's answer depends on the registry's order. The answers read the tables, which a partial table set
    // holds no data for until a site asks, so the refusal comes with the first ask of the stage.
    void Ask(Building site, SiteStage stage)
    {
        JobRules? first = null;
        WorkerRequest? worker = null;
        foreach (var module in modules)
        {
            if (module.SiteWorker(stage, tables) is not { } request)
            {
                continue;
            }

            if (first is not null)
            {
                throw new InvalidOperationException(
                    $"the job rules modules {first.GetType().Name} and {module.GetType().Name} both name the worker of the {stage} stage of a site"
                );
            }

            first = module;
            worker = request;
        }

        if (worker is not null)
        {
            askForWorker?.Invoke(site, worker);
        }
    }

    // The ground is levelled where the node and its six neighbours all lie at the site's height (0x42d34e to 0x42d490).
    bool Levelled(Building site, int height)
    {
        if (map.At(site.X, site.Y).Height != height)
        {
            return false;
        }

        for (var direction = 0; direction < Direction.Count; direction++)
        {
            var (dx, dy) = Direction.Steps[direction];
            if (map.At(site.X + dx, site.Y + dy).Height != height)
            {
                return false;
            }
        }

        return true;
    }

    // The rank of one request (0x42d740 to 0x42d7d6 for the planks): the fill byte holds the goods on site in its high nibble and
    // those on the way in its low nibble. A site that holds, with what is on the way, the goods it needs (or 8 or more) asks for no
    // more: its rank is 0. Otherwise the start shifted right by the goods held, again by 2 where no builder is inside, with bit 0
    // cleared.
    static void Keep(Flag flag, RequestWord word, int needed, int fill, byte start, bool builderInside)
    {
        var held = (fill >> 4) + (fill & 0xf);
        var rank = 0;
        if (held < 8 && held != (needed & 0xff))
        {
            rank = start >> held;
            if (!builderInside)
            {
                rank >>= 2;
            }

            rank &= 0xfe;
        }

        flag.RankRequest(word, (byte)rank);
    }
}
