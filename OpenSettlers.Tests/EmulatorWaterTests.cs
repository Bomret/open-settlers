using System;
using System.Globalization;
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

    // A waiting boatman (job 1) in the castle and no boat: the water road gets him, as the settler of the slot the setting took.
    [TestMethod]
    public void AWaterRoadGetsTheWaitingBoatmanOfTheCastle()
    {
        var lines = Emulate($"carrier:{Lake}:120#castle=/1=1");

        lines.Should().Contain(line => line.EndsWith(" waiting=20:1.01", StringComparison.Ordinal));
        lines.Should().Contain(line => line.Contains(" s20=040000003C19", StringComparison.Ordinal));
        CastleStock(lines, 8).Should().OnlyContain(boats => boats == 0);
    }

    // Stock entry e of the castle's storage item counts the good e + 1: the word at 6 + 2 * e, little-endian.
    static int[] CastleStock(string[] lines, int entry) =>
        [
            .. lines
                .Select(line => Regex.Match(line, " st=([0-9A-F]{240})"))
                .Where(match => match.Success)
                .Select(match => match.Groups[1].Value.Substring(2 * (6 + 2 * entry), 4))
                .Select(word => Convert.ToInt32(word[2..] + word[..2], 16)),
        ];

    // The goods on the places of the flag in the slot, over all lines that list it: the good is bits 0 to 4 of a place's byte.
    static int[] GoodsOnFlag(string[] lines, int slot) =>
        [
            .. lines
                .Select(line => Regex.Match(line, $" f{slot}=([0-9A-F]{{140}})"))
                .Where(match => match.Success)
                .SelectMany(match => Convert.FromHexString(match.Groups[1].Value)[0x0c..0x14])
                .Select(place => place & 0x1f),
        ];

    // A finished boat builder (type 3) at the flag 12,26 and two planks (good 8) laid on the castle's flag, one after the
    // other: its worker makes two boats (good 9) and lays them on its flag (slot 2), from where they reach the castle's
    // stock (entry 8).
    [TestMethod]
    public void ABoatBuilderTurnsTwoPlanksIntoTwoBoatsOnItsFlag()
    {
        var lines = Emulate("goods:1:1234,5678,9ABC:0:15,25:12,26:16,26,3333:12,26,3:4000:0::-1:600,0,8,1;1300,0,8,1");

        GoodsOnFlag(lines, 2).Should().Contain(9, because: "the boat builder lays its boats on its flag");
        CastleStock(lines, 8).Last().Should().Be(2);
    }

    // The building draw of the finished boat builder at 11,25 while its worker builds the first boat: the growing boat is
    // the one good sprite, drawn at its place beside the house (-42,501, as boat-draws.txt records it), with a later entry the
    // further the work is.
    [TestMethod]
    public void TheDrawOfABoatBuilderShowsItsGrowingBoat()
    {
        var lines = Emulate(
            "draw:1000-1000,1500-1500,1900-1900:site@11,25:goods:1:1234,5678,9ABC:0:15,25:12,26:16,26,3333:12,26,3:1901:0::-1:600,0,8,1"
        );

        var boats = lines
            .Select(line => Regex.Match(line, ";good([0-9]+)/(-?[0-9]+,-?[0-9]+)$"))
            .Where(match => match.Success)
            .Select(match =>
                (Entry: int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), Place: match.Groups[2].Value)
            );

        boats.Should().Equal((175, "-42,501"), (177, "-42,501"), (180, "-42,501"));
    }

    // One command: the water road over the lake, the boatman the original sends to it from the castle's one boat, and a log
    // (good 7) laid on the far flag (slot 3) that he takes over the lake, from where it reaches the castle's stock (entry 6).
    [TestMethod]
    public void TheBoatmanCarriesAGoodOverTheLake()
    {
        var lines = Emulate($"remove:{Lake}::99999:1400::600,3,0,7,0#castle=8=1/");

        lines.Should().Contain(line => line.EndsWith("road=19,26,321212223 BUILT", StringComparison.Ordinal));
        CastleStock(lines, 8).Should().StartWith(1).And.EndWith(0);
        HasSettlerOfJob(lines, 1).Should().BeTrue();
        GoodsOnFlag(lines, 3).Should().Contain(7);
        GoodsOnFlag(lines, 2).Should().Contain(7, because: "only the water road joins the two flags");
        CastleStock(lines, 6).Last().Should().Be(1);
    }

    // The verb goods takes the water road and the castle setting too: the road is built, and the boatman (job 1) comes of the
    // castle's one boat. A road the verb fails to build prints REFUSED and ends no run.
    [TestMethod]
    public void AWaterRoadOfTheGoodsVerbGetsABoatmanFromABoatInTheCastle()
    {
        var lines = Emulate($"goods:{Lake.Replace("19,26;19,1", "19,26;19,1;12,26")}:12,26,3:120:0::-1#castle=8=1/");

        lines.Should().Contain(line => line.EndsWith("road=19,26,321212223 BUILT", StringComparison.Ordinal));
        lines.Should().Contain(line => line.StartsWith("EMU castle ", StringComparison.Ordinal));
        HasSettlerOfJob(lines, 1).Should().BeTrue(because: "the water road asks for a boatman");
    }

    // The castle setting belongs to its command (INV-0018): its command prints the same lines alone and after a command of
    // another verb, and a later command without it gets neither its boat nor its waiting boatman.
    [TestMethod]
    public void ACommandWithACastleSettingPrintsItsOwnLaunchLinesAfterAnotherVerb()
    {
        var stocked = $"carrier:{Lake}:120#castle=8=1/1=1";
        var bare = $"carrier:{Lake}:120";
        var other = $"goods:{Lake.Replace("19,26;19,1", "19,26;19,1;12,26")}:12,26,3:40:0::-1";
        static string[] Carrier(string[] lines) =>
            [
                .. lines.Where(line =>
                    line.StartsWith("EMU carrier ", StringComparison.Ordinal)
                    || line.StartsWith("EMU castle ", StringComparison.Ordinal)
                ),
            ];

        var alone = Emulate(stocked);

        alone.Should().Contain(line => line.StartsWith("EMU castle ", StringComparison.Ordinal));
        Carrier(Emulate(other, stocked)).Should().Equal(alone);
        Carrier(Emulate(stocked, bare)).Skip(alone.Length).Should().Equal(Emulate(bare));
    }

    // The setting takes the two fields STOCK/WAITING. A value with another count of fields, an empty one included, would lose a
    // part with no error, so the call fails and prints no recording, on every verb.
    [TestMethod]
    [DataRow($"carrier:{Lake}:120#castle=8=1/1=1/0,0,0", "8=1/1=1/0,0,0")]
    [DataRow($"carrier:{Lake}:120#castle=8=1", "8=1")]
    [DataRow($"carrier:{Lake}:120#castle=", "")]
    [DataRow("rng:0000,0000,0000#castle=", "")]
    public void ACastleSettingThatIsNotStockAndWaitingFails(string command, string value)
    {
        var run = Launch(null, [command]);

        run.Exit.Should().NotBe(0);
        run.Stdout.Should().Be("");
        run.Stderr.Should().Contain($"the setting castle takes STOCK/WAITING, not '{value}'");
    }

    // A stores entry takes the four fields HEAD/STOCK/WAITING/SWITCHES at most: a further field would be lost with no error.
    [TestMethod]
    public void AStoresEntryWithMoreThanFourFieldsFails()
    {
        var run = Launch(null, [$"carrier:{Lake}:120#stores=9,26,0////8=1"]);

        run.Exit.Should().NotBe(0);
        run.Stdout.Should().Be("");
        run.Stderr.Should().Contain("a stores entry takes HEAD/STOCK/WAITING/SWITCHES, not '9,26,0////8=1'");
    }

    // A verb that builds no castle drops the setting: the call fails, names the setting, and prints no recording.
    [TestMethod]
    [DataRow("rng:0000,0000,0000#castle=8=1/")]
    [DataRow("census:-:-:-:0,0#castle=8=1/")]
    [DataRow("search:1:1234,5678,9ABC:0:10,10:1:1#castle=8=1/")]
    public void ACommandWhoseVerbDropsTheCastleSettingFails(string command)
    {
        var run = Launch(null, [command]);

        run.Exit.Should().NotBe(0);
        run.Stdout.Should().Be("");
        run.Stderr.Should().Contain("the verb does not apply the setting castle=8=1/");
    }
}
