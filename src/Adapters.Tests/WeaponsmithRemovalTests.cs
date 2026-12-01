using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The removal of a finished weaponsmith against the emulator (weaponsmith-removals.txt, the verb remove of tools/GhidraDump/emulate.py): the
// remove click on the building takes it down and its worker walks home, from where he stands: waiting, working, out on the flag with the
// sword, or at the shield with nothing taken; the coal and the iron on their way are counted back and the ones held on site are lost with the
// building. The replay is the removal tests' (RemovalReplay.Replay).
[TestClass]
[TestCategory(Needs.Install)]
public sealed class WeaponsmithRemovalTests
{
    const string Fixture = "weaponsmith-removals.txt";

    public static IEnumerable<object[]> Scenarios =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void RemovingTheWeaponsmithSendsHisWorkerHomeAndCountsNoGoodAsOnItsWayAsTheOriginalDoes(string name) =>
        RemovalReplay.Replay(Fixture, name, (_, _) => [CommandKind.RemoveBuilding], line => line["sound"] == "4");
}
