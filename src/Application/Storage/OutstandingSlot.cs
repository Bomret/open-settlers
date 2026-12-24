using OpenSettlers.Domain;

namespace OpenSettlers.Application.Storage;

/// <summary>
/// An outstanding slot of a storage item: a good the storage has handed out of its stock that its keeper has not carried out yet. The item has two
/// (the goods at <c>+0x3a</c> and <c>+0x3b</c>, the destinations at <c>+0x3c</c> and <c>+0x3e</c>, <c>docs/rules/storehouse.md</c>).
/// </summary>
/// <param name="Good">The good in the slot, or none for a free slot.</param>
/// <param name="Destination">
/// The slot of the flag the good is bound for, or null for none. A slot the keeper freed keeps the destination of the good that left it, as the
/// item's word does.
/// </param>
public readonly record struct OutstandingSlot(Good Good, int? Destination)
{
    /// <summary>Whether the slot holds no good.</summary>
    public bool IsFree => Good.IsNone;
}
