using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Storage;

// The lines of slot-releases.txt are the output of the emulator verb construct (tools/GhidraDump/emulate.py, ADR 0008): the outstanding slots of a storehouse and
// the good in its keeper's hands when the storehouse, or a site a good is bound for, is taken down, and when its goods switch refuses
// (docs/rules/removal.md, "The goods a storage has handed out"). The rules on made-up tables are in StorehouseTakeDownTests and StorageSwitchCommandTests.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class SlotReleaseRecordingTests
{
    [TestMethod]
    [DataRow("storehouse-down")]
    [DataRow("flag-first-slot")]
    [DataRow("flag-second-slot")]
    [DataRow("flag-both-slots")]
    [DataRow("keeper-outside")]
    [DataRow("keeper-outside-site-down")]
    [DataRow("goods-refused")]
    public void TheSlotsTheKeeperAndTheSitesHoldTheBytesOfTheOriginalAfterEachPass(string name) =>
        KeeperCarryOutRecordingTests.Replay("slot-releases.txt", name);
}
