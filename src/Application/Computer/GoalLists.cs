using System;
using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Application.Computer;

/// <summary>One entry of a goal's best-sites list: a score and the node it was scored for (<c>docs/rules/computer-survey.md</c>, "The goal lists").</summary>
public readonly record struct GoalEntry
{
    /// <summary>The word the original keeps: a score of 0 is an entry that holds none, and also a recorded score of 0.</summary>
    public required ushort Score { get; init; }

    /// <summary>The node's column.</summary>
    public required int X { get; init; }

    /// <summary>The node's row.</summary>
    public required int Y { get; init; }
}

/// <summary>
/// A computer player's goal lists (player block <c>+0x434</c>, <c>docs/rules/computer-survey.md</c>, "The goal lists"): for each of the 35 goals the eight best
/// scored sites, six bytes each (a word score and the node as the dword <c>(y &lt;&lt; 16) | x</c>), which the survey fills and the executor reads. Goal 0 is
/// the flag, goals 1 to 24 are the building types that carry the original's codes 1 to 24, goal 25 is the geologist, and goals 26 to 34 are the
/// attack goals. The lists are the opponent's own state: only its survey writes them.
/// </summary>
public sealed class GoalLists
{
    /// <summary>The number of goals.</summary>
    public const int Goals = 35;

    /// <summary>The number of entries of a goal's list.</summary>
    public const int Entries = 8;

    /// <summary>The first attack goal (an enemy military building's node is scored for it).</summary>
    public const int FirstAttack = 26;

    /// <summary>The last attack goal.</summary>
    public const int LastAttack = 34;

    readonly ushort[] _scores = new ushort[Goals * Entries];
    readonly uint[] _nodes = new uint[Goals * Entries];

    /// <summary>The entry of a goal's list; entries are in the order the original stores them, not sorted.</summary>
    public GoalEntry this[int goal, int entry]
    {
        get
        {
            var at = Index(goal, entry);

            return new GoalEntry
            {
                Score = _scores[at],
                X = (int)(_nodes[at] & 0xffff),
                Y = (int)(_nodes[at] >> 16),
            };
        }
    }

    /// <summary>
    /// Records a score for a node (<c>Ai_RecordGoal</c>, <c>0x476529</c>). An entry that already holds the node takes the score, even a lower one.
    /// Otherwise the score replaces the entry with the least score, the last of them where several tie, unless it is lower than that least score.
    /// </summary>
    public void Record(int goal, ushort score, int x, int y)
    {
        var node = ((uint)(ushort)y << 16) | (ushort)x;
        var least = Index(goal, 0);
        var lowest = ushort.MaxValue;
        for (var entry = 0; entry < Entries; entry++)
        {
            var at = Index(goal, entry);
            if (_scores[at] <= lowest)
            {
                lowest = _scores[at];
                least = at;
            }

            if (_nodes[at] == node)
            {
                _scores[at] = score;

                return;
            }
        }

        if (score >= _scores[least])
        {
            _scores[least] = score;
            _nodes[least] = node;
        }
    }

    /// <summary>
    /// The entry of a goal's list with the greatest score, the first of those that tie (the scan of <c>0x46c899</c> and <c>0x46c42a</c>), or null
    /// where every score is 0.
    /// </summary>
    public int? Best(int goal)
    {
        int? best = null;
        ushort greatest = 0;
        for (var entry = 0; entry < Entries; entry++)
        {
            if (_scores[Index(goal, entry)] > greatest)
            {
                greatest = _scores[Index(goal, entry)];
                best = entry;
            }
        }

        return best;
    }

    /// <summary>The entries of every goal's list, one goal after the other.</summary>
    internal ImmutableArray<GoalEntry> State() =>
        [
            .. Enumerable
                .Range(0, Goals)
                .SelectMany(goal => Enumerable.Range(0, Entries).Select(entry => this[goal, entry])),
        ];

    /// <summary>Takes back the entries <see cref="State"/> gave. Throws <see cref="ArgumentException"/> where they are more or fewer.</summary>
    internal void Restore(ImmutableArray<GoalEntry> entries)
    {
        StateList.Check(entries, Goals * Entries, nameof(OpponentState.Goals));
        for (var at = 0; at < entries.Length; at++)
        {
            Put(at / Entries, at % Entries, entries[at].Score, entries[at].X, entries[at].Y);
        }
    }

    /// <summary>
    /// Writes an entry as it stands in the original's list, at its place: the restore of a game does, and a test starts the lists from the bytes of a
    /// recording with it.
    /// </summary>
    internal void Put(int goal, int entry, ushort score, int x, int y)
    {
        _scores[Index(goal, entry)] = score;
        _nodes[Index(goal, entry)] = ((uint)(ushort)y << 16) | (ushort)x;
    }

    /// <summary>
    /// Takes an entry's score off the list and keeps its node, as the build task does when it takes the entry as the best site (<c>0x46d985</c>)
    /// and the attack task does for the target it looks at (<c>0x46c8e1</c>).
    /// </summary>
    internal void Clear(int goal, int entry) => _scores[Index(goal, entry)] = 0;

    static int Index(int goal, int entry)
    {
        if (goal is < 0 or >= Goals)
        {
            throw new ArgumentOutOfRangeException(nameof(goal), goal, $"A goal is 0 to {Goals - 1}.");
        }

        return (goal * Entries) + entry;
    }
}
