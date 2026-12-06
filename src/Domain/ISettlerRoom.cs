using System.Collections.Generic;

namespace OpenSettlers.Domain;

/// <summary>The settlers in the order of their slots, read-only, with the room the settler table has left.</summary>
public interface ISettlerRoom : IReadOnlyList<Settler>
{
    /// <summary>The number of settlers the table still takes (<see cref="SettlerTable.Room"/>).</summary>
    int Room { get; }
}
