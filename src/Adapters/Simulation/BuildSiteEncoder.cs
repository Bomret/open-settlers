namespace OpenSettlers.Simulation;

/// <summary>
/// The exporter of the typed build-site verdict: it writes the numbers the original's evaluator leaves at <c>+0x100</c> (the node
/// standing) and <c>+0x101</c> (the site class) of the player block, and reads them back, for the captures of the emulator
/// (<c>docs/rules/build-sites.md</c>, ADR 0013).
/// </summary>
public static class BuildSiteEncoder
{
    /// <summary>The byte at <c>+0x100</c> for a node standing: 0, 4, 5, 6, or 7.</summary>
    public static int Node(NodeStanding node) =>
        node switch
        {
            NodeStanding.OnRoad => 4,
            NodeStanding.FlagSouthEast => 5,
            NodeStanding.RoadSouthEast => 6,
            NodeStanding.Free => 7,
            _ => 0,
        };

    /// <summary>The node standing a byte at <c>+0x100</c> names; a value no standing has is <see cref="NodeStanding.NotJudged"/>.</summary>
    public static NodeStanding Node(int value) =>
        value switch
        {
            4 => NodeStanding.OnRoad,
            5 => NodeStanding.FlagSouthEast,
            6 => NodeStanding.RoadSouthEast,
            7 => NodeStanding.Free,
            _ => NodeStanding.NotJudged,
        };

    /// <summary>The byte at <c>+0x101</c> for a site class: 0 to 5.</summary>
    public static int Site(SiteClass site) =>
        site switch
        {
            SiteClass.Flag => 1,
            SiteClass.Mine => 2,
            SiteClass.Small => 3,
            SiteClass.Large => 4,
            SiteClass.Castle => 5,
            _ => 0,
        };

    /// <summary>The site class a byte at <c>+0x101</c> names; a value no class has is <see cref="SiteClass.None"/>.</summary>
    public static SiteClass Site(int value) =>
        value switch
        {
            1 => SiteClass.Flag,
            2 => SiteClass.Mine,
            3 => SiteClass.Small,
            4 => SiteClass.Large,
            5 => SiteClass.Castle,
            _ => SiteClass.None,
        };
}
