namespace OpenSettlers.Domain.Testing;

/// <summary>The node facts a recorded waiting record names (<see cref="RecordedPass.Waiting"/>).</summary>
public static class WaitingNodes
{
    /// <summary>The lake mark in a node's flag byte.</summary>
    public const int LakeMark = 0x40;

    const int RoadBits = 0x3f;

    /// <summary>Sets the roads and the lake mark of the node of <paramref name="settler"/> from its flag byte.</summary>
    public static void Mark(Map map, Settler settler, byte flags)
    {
        ref var node = ref map.At(settler.X, settler.Y);
        node.Roads = new RoadSet { Bits = (byte)(flags & RoadBits) };
        node.LakeMark = (flags & LakeMark) != 0;
    }
}
