namespace OpenSettlers.Application.Storage;

/// <summary>
/// What placing the first castle writes into the map (<c>0x442704</c>, <c>docs/rules/castle.md</c>): the castle on
/// its node, its flag south-east of it, and the levelled heights around it. The territory is the update's (<see cref="Territory"/>).
/// </summary>
static class CastlePlacement
{
    /// <summary>
    /// Writes the placement of the player's first castle at a node judged a castle site, levelled to
    /// <paramref name="height"/>. The record that links a node to its building or flag holds the slot of the item in its table:
    /// <paramref name="buildingSlot"/> for the castle, <paramref name="flagSlot"/> for its flag.
    /// </summary>
    internal static void Apply(Map map, int x, int y, int height, int buildingSlot, int flagSlot)
    {
        // The castle's node carries a large object and the road to its flag; the flag's node holds the flag's mark and
        // the road back to the castle.
        ref var castle = ref map.At(x, y);
        castle.Roads = castle.Roads.With(1);
        castle.LakeMark = true;
        castle.Object = MapObject.Castle;
        castle.LinkTo(buildingSlot);

        ref var flag = ref map.At(x + 1, y + 1);
        flag.Roads = flag.Roads.With(4);
        flag.FlagMark = true;
        flag.Object = MapObject.Flag;
        flag.LinkTo(flagSlot);

        // The node and its six neighbors, the first seven entries of the spiral, all take the site's height.
        for (var i = 0; i < 7; i++)
        {
            var (dx, dy) = Spiral.Offsets[i];
            map.At(x + dx, y + dy).Height = height;
        }
    }
}
