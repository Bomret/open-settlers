using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace OpenSettlers.Domain.Military;

/// <summary>
/// The nodes a military building scans for another player's land, in the groups it reads them in (<c>Building_SetEnemyDistance</c>,
/// <c>0x45f402</c>, <c>docs/rules/military-buildings.md</c>, "The enemy distance"). A scan reads the first group, then the second, then the
/// third, and the building's enemy distance is the number of groups left when it stops at the first node another player owns: 3 for a
/// node in the first group, 2 for the second, 1 for the third, and 0 where no node of any group has such an owner. The original's three
/// groups hold 60, 12, and 18 offsets; the History Edition source reads them from the program and the basic set states stand-ins
/// (<see cref="StandIn"/>).
/// </summary>
public sealed class EnemyScan
{
    /// <summary>The number of groups, which is also the largest enemy distance (<c>0x45f402</c> counts 3 down to 1).</summary>
    public const int Groups = 3;

    /// <summary>Creates a scan from its groups of offsets, each offset the column and row from the building's node.</summary>
    /// <exception cref="System.ArgumentException">Where the number of groups is not <see cref="Groups"/>.</exception>
    public EnemyScan(IEnumerable<IEnumerable<(int Dx, int Dy)>> groups)
    {
        Offsets = [.. groups.Select(group => group.ToImmutableArray())];
        if (Offsets.Length != Groups)
        {
            throw new System.ArgumentException($"A scan reads {Groups} groups of nodes.", nameof(groups));
        }
    }

    /// <summary>The offsets of each group in the order the scan reads them.</summary>
    public ImmutableArray<ImmutableArray<(int Dx, int Dy)>> Offsets { get; }

    /// <summary>
    /// **Stand-in** for a set that states no scan of its own (the basic set, a test's bare tables): the nodes at the claim's distance from
    /// the building (<see cref="TerritoryClaim.Distance"/>) of 4 to 8 steps, of 9 to 12, and of 13 to 16, row by row, as the three groups.
    /// The original's groups are a mix of near and far nodes of its spiral table.
    /// </summary>
    public static EnemyScan StandIn { get; } = new([Band(4, 8), Band(9, 12), Band(13, 16)]);

    static IEnumerable<(int Dx, int Dy)> Band(int nearest, int farthest) =>
        from dy in Enumerable.Range(-farthest, (2 * farthest) + 1)
        from dx in Enumerable.Range(-farthest, (2 * farthest) + 1)
        let distance = TerritoryClaim.Distance(dx, dy)
        where distance >= nearest && distance <= farthest
        select (dx, dy);
}
