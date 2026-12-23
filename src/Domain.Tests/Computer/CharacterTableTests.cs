using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Computer;

// The character and intelligence of a computer player and the six words a character picks (0x42055e, 0x420ba0,
// docs/rules/computer-player.md). The words are made up here, each different, so a lookup of the wrong row or word shows.
[TestClass]
public sealed class CharacterTableTests
{
    // Row r (character r + 1), word w: 100 * (r + 1) + w.
    static ushort[][] MadeRows() =>
        [
            .. Enumerable
                .Range(1, 11)
                .Select(character => Enumerable.Range(0, 6).Select(word => (ushort)(100 * character + word)).ToArray()),
        ];

    [TestMethod]
    public void ACharacterPicksItsOwnRowOfSixWords()
    {
        var table = new CharacterTable(MadeRows());

        table.Of(new Character { Value = 3 }).Should().Equal(300, 301, 302, 303, 304, 305);
    }

    [TestMethod]
    public void TheFirstAndTheLastCharacterPickTheFirstAndTheLastRow()
    {
        var table = new CharacterTable(MadeRows());

        table.Of(new Character { Value = 1 })[0].Should().Be(100);
        table.Of(new Character { Value = 11 })[5].Should().Be(1105);
    }

    [TestMethod]
    public void ATableOfAnotherShapeIsRefused()
    {
        Action tenRows = () => _ = new CharacterTable([.. MadeRows().Take(10)]);
        Action fiveWords = () => _ = new CharacterTable([.. MadeRows().Select(row => row[..5])]);

        tenRows.Should().Throw<ArgumentException>();
        fiveWords.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public void ARuleTablesSetHoldsTheTableItWasGiven()
    {
        var table = new CharacterTable(MadeRows());
        var tables = new RuleTables(
            new ObjectClass[RuleTables.ClassCount],
            MadeProgram.MadeStartStock(),
            characters: table
        );

        tables.Characters.Should().BeSameAs(table);
    }

    [TestMethod]
    public void ASetThatStatesNoCharactersHoldsNone()
    {
        var tables = new RuleTables(new ObjectClass[RuleTables.ClassCount], MadeProgram.MadeStartStock());

        tables.Characters.Should().BeNull();
    }

    [TestMethod]
    public void TheThresholdOfAnIntelligenceIsTheWordThePlayerSetupStores()
    {
        new Intelligence { Value = 0 }
            .Threshold.Should()
            .Be(13535);
        new Intelligence { Value = 20 }
            .Threshold.Should()
            .Be(39535);
        new Intelligence { Value = 40 }
            .Threshold.Should()
            .Be(65535);
    }

    [TestMethod]
    public void ACharacterOutsideOneToElevenAndAnIntelligenceOutsideZeroToFortyAreRefused()
    {
        foreach (var value in new[] { 0, 12 })
        {
            Action character = () => _ = new Character { Value = value };
            character.Should().Throw<ArgumentOutOfRangeException>();
        }

        foreach (var value in new[] { -1, 41 })
        {
            Action intelligence = () => _ = new Intelligence { Value = value };
            intelligence.Should().Throw<ArgumentOutOfRangeException>();
        }
    }
}
