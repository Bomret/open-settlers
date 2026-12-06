using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The lines of settler-draws.txt are the output of the emulator verb draw (tools/GhidraDump/emulate.py, EmulateDraw.java,
// ADR 0008): the settler draw path of the original's main loop run after the passes of a game, once for each pass of its
// windows (RecordedDraws reads them). DrawReplay holds the comparison with the History Edition's figure tables: the picks must be
// the sprites the original blitted for each settler.
[TestClass]
public sealed class SettlerDrawTests
{
    const string Fixture = "settler-draws.txt";

    // The build the recordings came from: the sha256 of the first "install=" line of the fixture (every recording must
    // name the same one).
    static readonly string ReferenceSha256 = RecordedDraws.ReferenceSha256(Fixture);

    public static IEnumerable<object[]> Scenarios =>
        RecordedDraws.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    public void EveryRecordingNamesTheReferenceInstallItCameFrom()
    {
        foreach (var scenario in RecordedDraws.Load(Fixture))
        {
            var install = scenario.Header.Single(line => line.StartsWith("install=", StringComparison.Ordinal));
            install.Should().Contain("History Edition", because: scenario.Name);
            install.Should().Contain($"sha256={ReferenceSha256}", because: scenario.Name);
        }
    }

    // draw:WINDOWS:CX,CY:VERB:N:SEED:...; the map size is the part after the verb.
    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    [TestCategory(Needs.Install)]
    public void TheEnginesDrawsAreTheOriginalsPassForPass(string name) => DrawReplay.Check(Fixture, name, 4);
}
