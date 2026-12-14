using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The build-site verdict's typed standing and class are written as the original's bytes at +0x100 and +0x101 at the edge (ADR 0013).
[TestClass]
public sealed class BuildSiteEncoderTests
{
    [TestMethod]
    public void EachNodeStandingEncodesAsItsByteAndDecodesBack()
    {
        NodeStanding[] standings =
        [
            NodeStanding.NotJudged,
            NodeStanding.OnRoad,
            NodeStanding.FlagSouthEast,
            NodeStanding.RoadSouthEast,
            NodeStanding.Free,
        ];
        int[] bytes = [0, 4, 5, 6, 7];

        standings.Select(BuildSiteEncoder.Node).Should().Equal(bytes);
        bytes.Select(BuildSiteEncoder.Node).Should().Equal(standings);
    }

    [TestMethod]
    public void EachSiteClassEncodesAsItsByteAndDecodesBack()
    {
        SiteClass[] sites =
        [
            SiteClass.None,
            SiteClass.Flag,
            SiteClass.Mine,
            SiteClass.Small,
            SiteClass.Large,
            SiteClass.Castle,
        ];
        int[] bytes = [0, 1, 2, 3, 4, 5];

        sites.Select(BuildSiteEncoder.Site).Should().Equal(bytes);
        bytes.Select(BuildSiteEncoder.Site).Should().Equal(sites);
    }

    [TestMethod]
    public void ANodeByteNoStandingHasDecodesAsNotJudged()
    {
        new[] { 1, 2, 3, 8 }.Select(BuildSiteEncoder.Node).Should().AllBeEquivalentTo(NodeStanding.NotJudged);
    }

    [TestMethod]
    public void ASiteByteNoClassHasDecodesAsNone()
    {
        new[] { 6, -1 }.Select(BuildSiteEncoder.Site).Should().AllBeEquivalentTo(SiteClass.None);
    }
}
