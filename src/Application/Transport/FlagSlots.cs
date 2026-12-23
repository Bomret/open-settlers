namespace OpenSettlers.Application.Transport;

// The one way a flag takes a slot of the flag table.
static class FlagSlots
{
    // Puts a flag of the player in the next slot; the item of the slot starts as zeros (the allocator clears it) and then takes the
    // player (Flag_Place, 0x4422c5).
    internal static int Add(FlagTable flags, GameHistory history, int x, int y, int player)
    {
        var slot = flags.Add(x, y, player);
        history.FillFlag(slot);

        return slot;
    }
}
