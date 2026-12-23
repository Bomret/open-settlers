using System;
using System.Collections.Immutable;

namespace OpenSettlers.Domain.Transport;

/// <summary>
/// The costs the computer player's road search adds to the nodes around its farms and its foresters' huts, so that its roads keep off
/// the fields and the woods (<c>0x46f6f1</c> and <c>0x46f722</c>, <c>docs/rules/computer-roads.md</c>). Each shape is a square of
/// costs, row by row, centered on the building's node: 7 by 7 around a farm and 13 by 13 around a forester's hut. The History Edition
/// source reads the original's shapes, and the basic set states its own.
/// </summary>
public sealed class RoadAvoidance
{
    /// <summary>The side of the farm's square.</summary>
    public const int FarmSide = 7;

    /// <summary>The side of the forester's square.</summary>
    public const int ForesterSide = 13;

    /// <summary>The costs around a farm, <see cref="FarmSide"/> rows of <see cref="FarmSide"/> costs.</summary>
    public ImmutableArray<byte> Farm { get; }

    /// <summary>The costs around a forester's hut, <see cref="ForesterSide"/> rows of <see cref="ForesterSide"/> costs.</summary>
    public ImmutableArray<byte> Forester { get; }

    /// <summary>Creates the shapes from their costs, row by row.</summary>
    /// <exception cref="ArgumentException">Where a shape does not hold its square of costs.</exception>
    public RoadAvoidance(byte[] farm, byte[] forester)
    {
        if (farm.Length != FarmSide * FarmSide || forester.Length != ForesterSide * ForesterSide)
        {
            throw new ArgumentException(
                $"The farm's shape holds {FarmSide * FarmSide} costs and the forester's {ForesterSide * ForesterSide}."
            );
        }

        Farm = [.. farm];
        Forester = [.. forester];
    }
}
