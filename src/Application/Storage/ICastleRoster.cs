namespace OpenSettlers.Application.Storage;

/// <summary>
/// The lists of waiting settlers of a player's storages (the word at 0x42 + 2 times the job in the storage item), which the road's request for a
/// carrier or a boatman takes a settler from (<c>0x42b455</c>, <c>0x42b4bc</c>, <c>docs/rules/carriers.md</c>, "The request").
/// </summary>
public interface ICastleRoster
{
    /// <summary>
    /// The settler a road's request takes, with the end of the road the storage's flag was reached from (0 the road's flag, 1 its far end), or
    /// null where no land road leads to a storage that can give one: for a land road a settler of job 0 or one without a job, for a water road a
    /// boatman, or a settler without a job together with a boat. The storage gives the settler up, and the boat for a new boatman, and counts
    /// him as sent out. For a <paramref name="layout"/> (a layout stands the road's carrier waiting at its end) a settler that waits in the
    /// storage counts as held before his turn entered him in its list, and the storage does not count him as sent out.
    /// </summary>
    /// <param name="start">The flag the request comes from.</param>
    /// <param name="far">The flag at the road's far end.</param>
    /// <param name="layout">Whether a layout stands the carrier instead of a request sending him.</param>
    /// <param name="water">Whether the road is a water road, whose settler is a boatman.</param>
    (int Slot, int End)? TakeCarrier(int start, int far, bool layout, bool water = false);

    /// <summary>Whether a land road leads from the road (its flag and its far end) to the flag of a storage.</summary>
    bool ReachesStorage(int start, int far);
}
