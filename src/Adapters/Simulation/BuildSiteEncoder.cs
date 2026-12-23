using System;

namespace OpenSettlers.Adapters.Simulation;

/// <summary>
/// The exporter of the typed build-site verdict: it writes the numbers the original's evaluator leaves at <c>+0x100</c> (the node
/// standing) and <c>+0x101</c> (the site class) of the player block, and reads them back, for the captures of the emulator
/// (<c>docs/rules/build-sites.md</c>, ADR 0013).
/// </summary>
public static class BuildSiteEncoder
{
    /// <summary>The byte at <c>+0x100</c> for a node standing: 0, 4, 5, 6, or 7. The enum's values are the bytes.</summary>
    public static int Node(NodeStanding node) => (int)node;

    /// <summary>The node standing a byte at <c>+0x100</c> names; a value no standing has is <see cref="NodeStanding.NotJudged"/>.</summary>
    public static NodeStanding Node(int value) =>
        Enum.IsDefined((NodeStanding)value) ? (NodeStanding)value : NodeStanding.NotJudged;

    /// <summary>The byte at <c>+0x101</c> for a site class: 0 to 5. The enum's values are the bytes.</summary>
    public static int Site(SiteClass site) => (int)site;

    /// <summary>The site class a byte at <c>+0x101</c> names; a value no class has is <see cref="SiteClass.None"/>.</summary>
    public static SiteClass Site(int value) => Enum.IsDefined((SiteClass)value) ? (SiteClass)value : SiteClass.None;
}
