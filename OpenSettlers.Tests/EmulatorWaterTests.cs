using System;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Import.HistoryEdition.Testing;
using static OpenSettlers.Tests.EmulatorLaunchTests;

namespace OpenSettlers.Tests;

// The scenarios of the emulator harness (tools/GhidraDump/README.md, "The lake scenario") with a water road over a lake and a
// finished boat builder. The runs need Ghidra and the install, and are inconclusive without them.
[TestClass]
[TestCategory(Needs.Install)]
[TestCategory(Needs.Ghidra)]
public sealed class EmulatorWaterTests
{
    // The castle at 15,25 of the map, a land road from its flag to the flag at 19,26, and a water road from there to 19,1.
    const string Lake = "1:1234,5678,9ABC:0:15,25:19,26;19,1:16,26,0501;19,26,321212223";

    // Settler items of the job: bits 2 to 6 of byte 0, the player in bits 0 and 1.
    static bool HasSettlerOfJob(string[] lines, int job) =>
        lines.Any(line =>
            Regex
                .Matches(line, " s[0-9]+=([0-9A-F]{2})[0-9A-F]{30}")
                .Any(item => Convert.ToInt32(item.Groups[1].Value, 16) >> 2 == job)
        );

    // A boat in the castle's stock (good 9, stock entry 8) and no waiting boatman: the water road gets its boatman (job 1).
    [TestMethod]
    public void AWaterRoadGetsABoatmanFromABoatInTheCastle()
    {
        var lines = Emulate($"carrier:{Lake}:120#castle=8=1/");

        lines.Should().Contain(line => line.StartsWith("EMU castle ", StringComparison.Ordinal));
        HasSettlerOfJob(lines, 1).Should().BeTrue(because: "the water road asks for a boatman");
    }
}
