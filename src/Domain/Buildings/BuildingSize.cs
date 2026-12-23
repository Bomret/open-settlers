namespace OpenSettlers.Domain.Buildings;

/// <summary>
/// How much room a building type takes, as the program's size table gives it (<c>0x42d307</c>, <c>docs/rules/build-sites.md</c>):
/// the site value the build-site evaluator must reach for the type, and the object code its node takes.
/// </summary>
public enum BuildingSize
{
    /// <summary>A mine: it needs the mountain site (2); its node takes the object code 2 (<c>0x42d207</c>, <c>docs/rules/mining-buildings.md</c>).</summary>
    Mine,

    /// <summary>A small building: it needs the site of a small or a large building (3 or 4); its node takes the object code 2.</summary>
    Small,

    /// <summary>A large building: it needs the site of a large building (4); its node takes the object code 3.</summary>
    Large,

    /// <summary>
    /// No size: the castle, whose type the size table does not cover (it holds the types 0 to 0x17), and a node that holds no building.
    /// It is none of the three sizes the table names, so a rule that asks for a mine never matches it.
    /// </summary>
    None = 3,
}
