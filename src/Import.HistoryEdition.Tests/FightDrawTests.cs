using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The lines of fight-draws.txt are the output of the emulator verb draw with the verb fight (tools/GhidraDump/emulate.py, EmulateDraw.java,
// ADR 0008): two knights of different players in a fight, drawn by the original's view pass once for each pass of the windows. Each
// scenario runs from the attacker's start through the walk, the call of the defender, the blows, and the dying figure of the loser to the
// winner's way home or on. DrawReplay holds the comparison with the History Edition's figure tables: the picks of the knights' figures and
// of the dying figure must be the sprites the original blitted (docs/rules/military-fight.md, "Drawing the fight").
[TestClass]
public sealed class FightDrawTests
{
    const string Fixture = "fight-draws.txt";

    public static IEnumerable<object[]> Scenarios =>
        RecordedDraws.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    public void EveryRecordingNamesTheReferenceInstallItCameFrom()
    {
        var referenceSha256 = RecordedDraws.ReferenceSha256(Fixture);
        foreach (var scenario in RecordedDraws.Load(Fixture))
        {
            var install = scenario.Header.Single(line => line.StartsWith("install=", StringComparison.Ordinal));
            install.Should().Contain("History Edition", because: scenario.Name);
            install.Should().Contain($"sha256={referenceSha256}", because: scenario.Name);
        }
    }

    // draw:WINDOWS:CX,CY:fight:NAME:N:SEED:...; the map size is the part after the name.
    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    [TestCategory(Needs.Install)]
    public void TheEnginesDrawsOfAFightAreTheOriginalsPassForPass(string name) => DrawReplay.Check(Fixture, name, 5);
}
