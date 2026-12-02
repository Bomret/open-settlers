using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The removal of a finished sawmill against the emulator (saw-removals.txt, the verb remove of tools/GhidraDump/emulate.py): the remove
// click on the building takes it down and its worker walks home, from where he stands: waiting for a log, sawing, or on the flag with the
// plank. The replay is the removal tests' (RemovalReplay.Replay).
[TestClass]
[TestCategory(Needs.Install)]
public sealed class SawmillRemovalTests
{
    const string Fixture = "saw-removals.txt";

    public static IEnumerable<object[]> Scenarios =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void RemovingASawmillSendsItsWorkerHomeAsTheOriginalDoes(string name) =>
        RemovalReplay.Replay(Fixture, name, (_, _) => [CommandKind.RemoveBuilding], line => line["sound"] == "4");

    // The same recordings with the converter worker playing the sawmill's recipe: the bytes match but for the settler's job field.
    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void RemovingASawmillWorkedByTheConverterWorkerSendsItsWorkerHomeAsTheOriginalDoes(string name) =>
        RemovalReplay.Replay(
            Fixture,
            name,
            (_, _) => [CommandKind.RemoveBuilding],
            line => line["sound"] == "4",
            converter: ConverterParity.Sawmill
        );
}
