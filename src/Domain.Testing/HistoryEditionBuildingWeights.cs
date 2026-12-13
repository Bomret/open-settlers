using System.Collections.Immutable;

namespace OpenSettlers.Domain.Testing;

/// <summary>
/// The History Edition's building weight table (<c>0x41e615</c>, docs/rules/computer-executor.md, "The weight counter"), held once for the
/// tests that pin the importer against it, build a made-up catalog with its values, or check that another content set does not copy it.
/// </summary>
public static class HistoryEditionBuildingWeights
{
    /// <summary>The weight of each building type by original code, 0 to 24.</summary>
    public static ImmutableArray<byte> ByCode { get; } =
    [0, 2, 2, 2, 2, 5, 5, 5, 5, 2, 10, 3, 6, 4, 6, 5, 4, 7, 7, 9, 4, 8, 15, 6, 20];

    /// <summary>The weight of a building type the table names, by its code in <see cref="TestCatalog"/>.</summary>
    public static int Of(BuildingType type) => ByCode[TestCatalog.CodeOf(type)];
}
