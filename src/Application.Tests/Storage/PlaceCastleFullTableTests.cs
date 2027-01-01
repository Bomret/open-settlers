using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;

namespace OpenSettlers.Tests.Storage;

// The castle's placement (0x442704) takes its storage item, its building slot, and its flag slot first. Where the flag table is full it gives the
// other two back and writes nothing (docs/rules/castle.md; the emulator verb flagput with the limit 0 shows it).
[TestClass]
public sealed class PlaceCastleFullTableTests
{
    [TestMethod]
    public void ACastleOnAFullFlagTableIsRefusedAndStandsOnceAFlagIsGone()
    {
        var game = GameBench.Create(ConstructionTables.Tables(), GameBench.Flat());
        while (!game.Flags.IsFull)
        {
            game.Flags.Add(game.Map.Size.Width + game.Flags.Count, 0);
        }

        GameBench.Apply(game, CommandKind.PlaceCastle, 15, 5).Should().BeFalse(because: "the flag table is full");

        game.Players.HasCastle(0).Should().BeFalse();
        game.Buildings.Count.Should().Be(0);
        game.Settlers.Count.Should().Be(0);
        game.Map.At(15, 5).Object.IsStructure.Should().BeFalse();
        game.Flags.Count.Should().Be(FlagTable.Capacity);

        game.Flags.Free(7);

        GameBench.Apply(game, CommandKind.PlaceCastle, 15, 5).Should().BeTrue(because: "its flag takes the free slot");
        game.Flags.SlotAt(16, 6).Should().Be(7);
    }
}
