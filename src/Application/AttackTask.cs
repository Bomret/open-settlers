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
        var stray = false;
        while (true)
        {
            int x;
            int y;
            int index;
            if (taken is { } at)
            {
                var target = goals[at.List, at.Entry];
                goals.Clear(at.List, at.Entry);
                (x, y, index, stray) = (target.X, target.Y, map.Index(target.X, target.Y), false);
            }
            else
            {
                // Where no entry the scan read is better, the original takes the first words of the map as its entry (the pointer of the
                // entry is the map's start): the target words come from them, and the node is read from them as flat memory. It also clears the
                // first word of the map (node (0,0)'s flag byte and height byte), which no command of a person does; the engine writes none
                // (docs/rules/computer-attack.md, "The target"). simplicity: the original goes on past the last list when the node it forms
                // is a building again and nothing is better; what it reads there is not recovered (one emulator run did not end), and the engine
                // ends the pass at the second such node past the lists. A stray whose node holds an enemy non-military building is
                // inferred, not recorded.
                if (stray && cursor >= GoalLists.Goals * GoalLists.Entries)
                {
                    return false;
                }

                stray = true;
                (x, y) = FirstWords();
                if (FlatNode(x, y) is not { } found)
                {
                    return false;
                }

                index = found;
            }

            ref var node = ref map.At(index);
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

            opponent.SearchTarget(player, x, y);
            Attack(player, x, y, buildings[node.LinkedSlot]);

            return true;
        }
    }

    // The target words the original forms from the first words of the map: the x word is bytes 2 and 3 of node (0,0)'s record A (the terrain byte,
    // then the object byte), the y word is bytes 0 and 1 of node (1,0)'s record A (the flag byte, then the height byte with the owner bits).
    (int X, int Y) FirstWords()
    {
        ref var first = ref map.At(0, 0);
        ref var second = ref map.At(1, 0);

        return (
            (first.Object.Code | (first.WaterTriangle ? 0x80 : 0)) << 8 | (first.Upper.Code << 4 | first.Lower.Code),
            (second.Height | second.Owner.Code << 5) << 8
                | (second.Roads.Bits | (second.LakeMark ? 0x40 : 0) | (second.FlagMark ? 0x80 : 0))
        );
    }

    // The node at the flat position of the original's address (0x46c91c to 0x46c949): the row word shifted left by the row's bit count and the
    // column word added to its low word (inferred: no recording has a sum past 0x10000), in records of 4 bytes.
    // A row holds the records A of its columns, then the records B (docs/rules/map-form.md), so the position is a node of record A only
    // where it lies in the first half of a row of the map; null where it lies in the half of the records B (the original reads byte 3
    // of such a record, which no rule writes: 0, no object) or past the map (memory the engine has no word of).
    int? FlatNode(int x, int y)
    {
        var shift = System.Numerics.BitOperations.Log2((uint)map.Size.Width) + 1;
        var row = y << shift;
        var position = (row & ~0xffff) | ((row + x) & 0xffff);
        var (line, column) = (position >> shift, position & ((1 << shift) - 1));

        return line < map.Size.Height && column < map.Size.Width ? map.Index(column, line) : null;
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
