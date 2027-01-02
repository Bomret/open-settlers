using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Testing;

namespace OpenSettlers.Tests.Transport;

// The slot limit of the flag table and the slots the flag pass serves (docs/rules/item-tables.md, "The slot limits"), compared with the
// emulator's recording. The recording's slots are the program's, and the engine's pass groups its own slots by the same numbers. The phase test compares
// equal slot numbers. It claims nothing of one flag's turn: the engine's table has no dummy, so the flag in the program's slot n + 1 lies in the engine's
// slot n and can get its turn one phase earlier (docs/rules/item-tables.md, "In the engine").
[TestClass]
public sealed class FlagLimitTests
{
    static string[] Recording => RecordingLines.WithoutHashComments("flag-limit.txt").Single().Split(' ');

    [TestMethod]
    public void TheTableHoldsTheProgramsSlotsLessTheDummys()
    {
        var limit = Recording.Single(field => field.StartsWith("limit=", StringComparison.Ordinal)).Split('=')[1];

        FlagTable.Capacity.Should().Be(int.Parse(limit) - 1);
    }

    [TestMethod]
    public void EachSlotGetsItsTurnInTheRecordedPhaseAlone()
    {
        var rig = new CarrierRig();
        while (!rig.Bench.Flags.IsFull)
        {
            rig.Bench.Flags.Add(rig.Bench.Map.Size.Width + rig.Bench.Flags.Count, 0);
        }

        foreach (var field in Recording.Where(field => field.StartsWith("slot=", StringComparison.Ordinal)))
        {
            var parts = field.Split('=', '/');
            var flag = rig.Bench.Flags[int.Parse(parts[1])];

            var phases = Enumerable
                .Range(0, 32)
                .Where(phase =>
                {
                    // The turn of a flag without goods does nothing but clear the mark.
                    flag.MarkGoodsTurnDue();
                    rig.Carriers.FlagPass(phase);

                    return !flag.NeedsGoodsTurn;
                });

            string.Join(',', phases).Should().Be(parts[3], because: $"the program serves the slot {parts[1]} then");
        }
    }
}
