using System;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// settler-draws-players.txt is the output of the emulator verb draw for settlers of the players 1 to 3 (EmulateDraw.java, ADR 0008): the
// original's row draw 0x44ffe7 run over the settlers of the carrier recording with their player bits set. Its colour overlays name the
// palette index the original blits for each player, which the History Edition source's colors must be.
[TestClass]
public sealed class SettlerPlayerColourTests
{
    const string Fixture = "settler-draws-players.txt";

    [TestMethod]
    public void EveryColourOverlayTheOriginalBlitsForAPlayerIsTheColourOfThatPlayer()
    {
        foreach (var scenario in RecordedDraws.Load(Fixture))
        {
            // draw:WINDOWS:CX,CY/PLAYER:VERB:...
            var player = int.Parse(
                scenario.Command.Split(':')[2].Split('/')[1],
                CultureInfo.InvariantCulture
            );
            var colours = scenario
                .Passes.SelectMany(pass => pass.Records)
                .SelectMany(record => record.Sprites)
                .Select(sprite => sprite.Colour)
                .Where(colour => colour != -1)
                .Distinct()
                .ToList();

            colours.Should().Equal([SettlerFigureTables.ColourOf(player)], because: scenario.Name);
        }
    }

    [TestMethod]
    public void TheRecordingsHoldTheThreePlayersOtherThanTheFirst()
    {
        RecordedDraws
            .Load(Fixture)
            .Select(scenario => scenario.Command.Split(':')[2].Split('/')[1])
            .Should()
            .Equal("1", "2", "3");
    }
}
