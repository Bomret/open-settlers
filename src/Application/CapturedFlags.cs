namespace OpenSettlers.Simulation;

/// <summary>
/// The list of captured flags of a computer player (the eight entries from <c>+0x1bc</c>, <c>docs/rules/computer-flag-roads.md</c>): the
/// position of the flag of each building the player captured, which the roads-and-flags task connects. A person's captures record nothing.
/// </summary>
public sealed class CapturedFlags
{
    /// <summary>The number of entries.</summary>
    public const int Capacity = 8;

    readonly (int X, int Y)?[] _entries = new (int X, int Y)?[Capacity];

    /// <summary>The entry at the index, or null where it is empty.</summary>
    public (int X, int Y)? this[int index] => _entries[index];

    /// <summary>Takes the position into the first empty entry (<c>0x430b9b</c>); a full list drops it. Tells whether it was taken.</summary>
    public bool Add(int x, int y)
    {
        for (var i = 0; i < Capacity; i++)
        {
            if (_entries[i] is null)
            {
                _entries[i] = (x, y);

                return true;
            }
        }

        return false;
    }

    /// <summary>Empties the entry.</summary>
    public void Clear(int index) => _entries[index] = null;
}
