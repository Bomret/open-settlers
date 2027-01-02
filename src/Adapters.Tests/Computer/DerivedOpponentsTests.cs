using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Computer;

// The lines of free-game-opponents.txt are the setting bytes the original draws from a free-game seed (docs/rules/map-start.md, "The opponents from the
// seed"). The seeds leave no seat, one seat, and two seats empty.
[TestClass]
public sealed class DerivedOpponentsTests
{
    const string Recording = "free-game-opponents.txt";

    public static IEnumerable<object[]> Cases =>
        EmulatorFixture.Load(Recording).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheOpponentsOfASeedAreTheOnesTheOriginalDraws(string name)
    {
        var line = EmulatorFixture.Load(Recording).Single(candidate => candidate.Name == name).Lines.Single();
        var words = line["seed"].Split(',').Select(word => ushort.Parse(word, NumberStyles.HexNumber)).ToList();
        var settings = line["settings"].Split(',').Select(value => int.Parse(value, CultureInfo.InvariantCulture));
        // The characters, intelligences, start stock levels, and settler rates, each of the seats 0 to 3.
        var rows = settings.Chunk(4).ToList();

        var opponents = DerivedOpponents.Of(
            new Seed
            {
                W0 = words[0],
                W1 = words[1],
                W2 = words[2],
            }
        );

        opponents
            .Select(seat =>
                $"{seat.Player}: {seat.Computer?.Character.Value} {seat.Computer?.Intelligence.Value} {seat.StockLevel} {seat.SettlerRate}"
            )
            .Should()
            .Equal(
                Enumerable
                    .Range(1, 3)
                    .Where(seat => rows[0][seat] != 0)
                    .Select(seat => $"{seat}: {string.Join(' ', rows.Take(4).Select(row => row[seat]))}")
            );
    }
}
