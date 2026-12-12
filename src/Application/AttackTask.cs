using System;
using System.Collections.Generic;
using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The attack task (<c>0x46c262</c>, slots 4 and 12 of the executor's rotation, <c>docs/rules/computer-attack.md</c>): it decides from the strength
/// ratio, the military level, and the character whether to attack, picks an attack goal by the best score of its list, takes the best target of that
/// list that is still an enemy military building near the player's land, and sends an <see cref="CommandKind.Attack"/> of its player with the
/// count of knights the strength of both sides asks for (ADR 0024, INV-0020). Where it does not attack it hands the turn to the survey, as the
/// original does at <c>0x474da3</c>.
/// </summary>
/// <remarks>A computer-only task: only the executor of a computer player calls it (INV-0019).</remarks>
/// <param name="players">The player blocks: the character's words, the knights, the strength, the morale, and the goal lists.</param>
/// <param name="map">The map.</param>
/// <param name="buildings">The building table.</param>
/// <param name="settlers">The settler table: the level of the knights inside the target.</param>
/// <param name="opponent">The survey, which judges a target and runs the ring searches round it.</param>
/// <param name="chances">The table at <c>0x46c240</c>: the chance factor of each military level.</param>
/// <param name="offered">The knights the player's buildings can send against the node (<c>0x444780</c>), by player and node.</param>
/// <param name="draws">The draws.</param>
/// <param name="survey">The survey entry the task hands the turn to.</param>
/// <param name="sink">The command sink, taken when the task runs.</param>
public sealed class AttackTask(
    PlayerBlocks players,
    Map map,
    IReadOnlyList<Building> buildings,
    IReadOnlyList<Settler> settlers,
    ComputerOpponent opponent,
    IReadOnlyList<ushort> chances,
    Func<int, int, int, int> offered,
    IRandomDraws draws,
    Action<int> survey,
    Func<CommandSink> sink
)
{
    /// <summary>The task's name, which its command carries as its cause in the history.</summary>
    public const string Name = "attack";

    /// <summary>The task as an entry of the executor's rotation.</summary>
    public OpponentTask AsTask() => new(Name, Run);

    /// <summary>Runs the task for the computer player.</summary>
    public void Run(int player)
    {
        if (players.FieldsOf(player) is not { } fields || players.GoalsOf(player) is not { } goals)
        {
            return;
        }

        var words = players.WordsOf(player);
        if (
            AttackPlan.Chance(
                players.StrengthRatio[player],
                fields.MilitaryLevel,
                players.KnightsAt[player],
                players.Threshold(player),
                words[2],
                chances
            )
                is { } chance
            && draws.Draw() >= chance
        )
        {
            survey(player);

            return;
        }

        var greatest = new ushort[AttackPlan.Goals];
        for (var goal = 0; goal < greatest.Length; goal++)
        {
            greatest[goal] = goals.Best(GoalLists.FirstAttack + goal) is { } best
                ? goals[GoalLists.FirstAttack + goal, best].Score
                : (ushort)0;
        }

        var weights = AttackPlan.Weights(
            greatest,
            [fields.Stock[9], fields.Stock[10], fields.Stock[12], fields.Stock[13]],
            words[3]
        );
        if (AttackPlan.Pick(weights, draws.Draw()) is not { } picked)
        {
            survey(player);

            return;
        }

        // The goal's list is scanned for its best entry again after each target that fails; an entry is taken off the list when it is looked at.
        var list = GoalLists.FirstAttack + picked;
        var own = Owner.Player(player);
        while (goals.Best(list) is { } entry)
        {
            if (Look(player, goals, own, list, entry))
            {
                return;
            }
        }
    }

    // One pass of the original's scan from 0x46c852 with the list's best entry; true where the pass ended in a target the task went on with.
    bool Look(int player, GoalLists goals, Owner own, int list, int first)
    {
        // The scan's pointer: the entries of all lists are one run, so the entries after the list's are the next goal's.
        var cursor = (list + 1) * GoalLists.Entries;
        (int List, int Entry)? taken = (list, first);
        var mark = goals[list, first].Score;
        while (true)
        {
            // simplicity: where no entry of the next lists is better, the original takes the first words of the map as the entry, reads a node from
            // them, and clears a map word. The engine takes it as a node that fails and clears no word; the original's words past the
            // last list are read as no entry (docs/rules/computer-attack.md, "The target").
            if (taken is not { } at)
            {
                return false;
            }

            var target = goals[at.List, at.Entry];
            goals.Clear(at.List, at.Entry);
            ref var node = ref map.At(target.X, target.Y);
            if (node.Owner == own || node.Owner.Code < 4 || node.Object.Code is < 2 or >= 5)
            {
                return false;
            }

            if (!opponent.HoldsMilitaryBuilding(node))
            {
                // The scan goes on from where it stopped, over as many entries as the object code and one, and takes a greater mark than the last.
                taken = null;
                for (int left = node.Object.Code; left >= 0; left--, cursor++)
                {
                    var (nextList, nextEntry) = (cursor / GoalLists.Entries, cursor % GoalLists.Entries);
                    if (nextList < GoalLists.Goals && goals[nextList, nextEntry].Score > mark)
                    {
                        mark = goals[nextList, nextEntry].Score;
                        taken = (nextList, nextEntry);
                    }
                }

                continue;
            }

            if (!opponent.IsAttackTarget(own, in node))
            {
                return false;
            }

            opponent.SearchTarget(player, target.X, target.Y);
            Attack(player, target.X, target.Y, buildings[node.LinkedSlot]);

            return true;
        }
    }

    void Attack(int player, int x, int y, Building enemy)
    {
        var weight = 0;
        foreach (var slot in enemy.Knights)
        {
            weight += 1 << (settlers[slot].Job is Knight knight ? knight.Level : 0);
        }

        if (
            AttackPlan.Count(
                weight,
                enemy.Type.Equals(BuildingType.Castle),
                players.Morale[player].Value,
                players.WordsOf(player)[1],
                players.Strength[player],
                players.KnightsAt[player]
            )
                is not { } count
            || offered(player, x, y) < count
        )
        {
            return;
        }

        sink()
            .Send(
                new Command
                {
                    Player = player,
                    Kind = CommandKind.Attack,
                    Tick = 0,
                    X = x,
                    Y = y,
                    Value = count,
                },
                Name
            );
    }
}
