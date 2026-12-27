namespace OpenSettlers.Adapters.Simulation;

/// <summary>
/// The exporter of the typed building: it writes the original's status byte, worker word, fill word, and type index (the
/// building table's item, <c>Table18</c>) for the digest, the event snapshots, and the readouts (ADR 0013).
/// </summary>
public static class BuildingEncoder
{
    const int RequestFailedBit = 0x4;
    const int DemolishingBit = 0x20;
    const int WorkerInsideBit = 0x40;
    const int WorkerOnTheWayBit = 0x80;
    const int ConstructingBit = 0x20;
    const int AtWorkBit = 0x10;
    const int SecondOfPairBit = 0x8;
    const int KnightCountShift = 4;

    /// <summary>The status byte (byte 5): the building's flags. Bit 4 is at work or occupied, bit 3 the weaponsmith's second of a pair or a miner out of the pit head.</summary>
    public static int Status(Building building) =>
        building.EnemyDistance
        | (building.RequestFailed ? RequestFailedBit : 0)
        | (building.IsDemolishing ? DemolishingBit : 0)
        | (building.AtWork || building.Occupied ? AtWorkBit : 0)
        | (building.SecondOfPair || building.MinerOut ? SecondOfPairBit : 0)
        | (building.WorkerInside ? WorkerInsideBit : 0)
        | (building.WorkerOnTheWay ? WorkerOnTheWayBit : 0);

    /// <summary>
    /// The word at 10: the slot of the worker inside, the slot of the knight that went in last (the head of the list of the knights
    /// inside), or the countdown of a building that burns.
    /// </summary>
    public static int Worker(Building building) =>
        building.IsDemolishing ? building.BurnLeft
        : building.Knights.Count > 0 ? building.Knights[^1]
        : building.Worker ?? 0;

    /// <summary>
    /// The word at 12: the cycle history of a finished mine, and the build progress of every other building, the castle included.
    /// </summary>
    public static ushort ProgressWord(Building building) =>
        !building.Constructing && building.HasMineHistory ? building.MineHistory.Word : building.Progress;

    /// <summary>
    /// The fill word (bytes 8 and 9): the counters of the goods the building takes in, and in the high nibble of byte 8 the count of the
    /// knights inside a military building (<c>0x41f2d2</c> adds 0x10 for each). Byte 9 of a boat builder's house holds the progress of its
    /// boat, and no good counts there.
    /// </summary>
    public static int Fill(Building building) =>
        ((building.FillLow + building.KnightsComing + (building.Knights.Count << KnightCountShift)) & 0xff)
        | ((building.FillHigh | building.BoatProgress) << 8);

    /// <summary>
    /// The type as the tables of the walk index it: the type's word (<see cref="BuildingWords.Of"/>), plus 0x20 while the building is
    /// built. A free slot keeps the word of no building.
    /// </summary>
    public static int TypeIndex(Building building, ContentCatalog catalog) =>
        BuildingWords.Of(catalog, building.Type) | (building.Constructing ? ConstructingBit : 0);
}
