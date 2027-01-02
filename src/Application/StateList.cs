using System;
using System.Collections.Immutable;

namespace OpenSettlers.Application;

/// <summary>The lists of a state, checked against what the game they go into holds.</summary>
static class StateList
{
    /// <summary>Throws <see cref="ArgumentException"/> naming the list where it holds another number of values than the game.</summary>
    public static void Check<T>(ImmutableArray<T> from, int count, string name)
    {
        if (from.Length != count)
        {
            throw new ArgumentException($"{name} holds {from.Length} values where this game has {count}.", name);
        }
    }

    /// <summary>Copies the list into the game's own, which must have its length (<see cref="Check"/>).</summary>
    public static void Take<T>(ImmutableArray<T> from, T[] to, string name)
    {
        Check(from, to.Length, name);
        from.CopyTo(to);
    }
}
