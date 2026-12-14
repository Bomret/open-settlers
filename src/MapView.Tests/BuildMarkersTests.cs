using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The marker the original draws for each judgment of the build-site evaluator (docs/rules/build-sites.md, "The build-site
// overlay", 0x450d85).
[TestClass]
public sealed class BuildMarkersTests
{
    static BuildMarker? Of(NodeStanding node, SiteClass site) =>
        BuildMarkers.Of(
            new BuildSiteResult
            {
                Node = node,
                Site = site,
                Height = 0,
            }
        );

    [TestMethod]
    public void EveryNodeStateAndSiteGivesTheMarkerOfTheRuleNote()
    {
        BuildMarker?[] bySite =
        [
            null,
            BuildMarker.Flag,
            BuildMarker.Mine,
            BuildMarker.Small,
            BuildMarker.Large,
            BuildMarker.Large,
        ];
        foreach (var node in Enum.GetValues<NodeStanding>())
        {
            foreach (var site in Enum.GetValues<SiteClass>())
            {
                var expected =
                    node == NodeStanding.NotJudged ? null
                    : node == NodeStanding.OnRoad ? (site == SiteClass.None ? null : BuildMarker.Flag)
                    : bySite[(int)site];

                Of(node, site).Should().Be(expected, because: $"node state {node}, site {site}");
            }
        }
    }

    [TestMethod]
    public void TheEvaluatorsDefaultResultShowsNoMarker() => BuildMarkers.Of(default).Should().BeNull();

    [TestMethod]
    public void TheOriginalDrawsAFlagMarkerWhereAFlagStandsSouthEast()
    {
        // Node state 5 means a flag stands on the south-east node; the flag click refuses it (AllowsFlag), but the
        // original's marker for site 1 there is a flag.
        var result = new BuildSiteResult
        {
            Node = NodeStanding.FlagSouthEast,
            Site = SiteClass.Flag,
            Height = 0,
        };

        result.AllowsFlag.Should().BeFalse();
        BuildMarkers.Of(result).Should().Be(BuildMarker.Flag);
    }

    [TestMethod]
    public void TheCastleSiteShowsTheLargeBuildingMarker() =>
        Of(NodeStanding.Free, SiteClass.Castle).Should().Be(BuildMarker.Large);
}
