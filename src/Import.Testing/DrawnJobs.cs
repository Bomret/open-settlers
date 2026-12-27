using System.Collections.Generic;
using OpenSettlers.Domain;

namespace OpenSettlers.Import.Testing;

/// <summary>
/// The jobs every graphics source draws a settler for through a look (ADR 0016, INV-0010). Each source's test project checks
/// that its looks hold these jobs, and the repository's cross-source check that every job with rules is among them. The boatman
/// is left out: the Open Settlers source draws him from four frames of his own without a look, so only the History Edition's
/// looks hold him beside these jobs.
/// </summary>
public static class DrawnJobs
{
    /// <summary>The jobs, one instance each.</summary>
    public static IReadOnlyList<Job> All { get; } =
    [
        new Carrier(),
        new CastleSettler(),
        new Woodcutter(),
        new Stonecutter(),
        new Fisher(),
        new Builder(),
        new Forester(),
        new Digger(),
        new Sawmiller(),
        new Miller(),
        new Baker(),
        new Farmer(),
        new Butcher(),
        new PigFarmer(),
        new Knight(),
        new Miner(),
        new SmelterWorker(),
        new Toolmaker(),
        new Weaponsmith(),
        new Geologist(),
        new ConverterWorker(),
        new BoatBuilder(),
    ];
}
