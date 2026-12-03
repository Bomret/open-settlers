using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class TextFileTests
{
    static TextFile Read(string text) => TextFile.Read(Encoding.Latin1.GetBytes(text));

    static string[] Pairs(TextFile file) => [.. file.Entries.Select(e => $"{e.Key}|{e.Value}")];

    [TestMethod]
    public void LinesOfKeyAndQuotedValueWithCrlfGiveKeysAndValues()
    {
        var file = Read("ALPHA=\"one\"\r\nBETA=\"two\"\r\n");

        Pairs(file).Should().Equal(["ALPHA|one", "BETA|two"]);
        file.Rejected.Should().BeEmpty();
    }

    [TestMethod]
    public void SpacesInsideAValueAreKept()
    {
        var file = Read("LEAD=\"  two\"\r\nTRAIL=\"two  \"\r\nONLY=\"   \"\r\nMID=\"a  b\"\r\n");

        Pairs(file).Should().Equal(["LEAD|  two", "TRAIL|two  ", "ONLY|   ", "MID|a  b"]);
    }

    [TestMethod]
    public void AnEmptyValueIsAValue()
    {
        var file = Read("EMPTY=\"\"\r\n");

        Pairs(file).Should().Equal(["EMPTY|"]);
    }

    [TestMethod]
    public void TextAfterTheClosingQuoteIsIgnored()
    {
        var file = Read("ALPHA=\"one\",-1 \r\nBETA=\"two\" more=\"x\"\r\n");

        Pairs(file).Should().Equal(["ALPHA|one", "BETA|two"]);
        file.Rejected.Should().BeEmpty();
    }

    [TestMethod]
    public void TextBetweenTheEqualsSignAndTheOpeningQuoteIsIgnored()
    {
        var file = Read("ALPHA= x \"one\"\r\n");

        Pairs(file).Should().Equal(["ALPHA|one"]);
    }

    [TestMethod]
    public void TheKeyIsEverythingBeforeTheFirstEqualsSignWithItsSpaces()
    {
        var file = Read("A B =\"one\"\r\n");

        Pairs(file).Should().Equal(["A B |one"]);
    }

    // Source: docs/rules/text-files.md, "Key": the key is everything before the first equals sign, so a line
    // that starts with the equals sign has the empty key.
    [TestMethod]
    public void ALineThatStartsWithTheEqualsSignHasTheEmptyKey()
    {
        var file = Read("=\"value\"\r\n");

        Pairs(file).Should().Equal(["|value"]);
        file.Get("").Should().Be("value");
        file.Rejected.Count.Should().Be(0);
    }

    [TestMethod]
    public void ALastLineWithoutCrlfIsRead()
    {
        var file = Read("ALPHA=\"one\"\r\nBETA=\"two\"");

        Pairs(file).Should().Equal(["ALPHA|one", "BETA|two"]);
        file.Rejected.Should().BeEmpty();
    }

    [TestMethod]
    public void ALastLineWithoutCrlfAndWithoutAClosingQuoteIsRejected()
    {
        var file = Read("ALPHA=\"one\"\r\nBETA=\"two");

        Pairs(file).Should().Equal(["ALPHA|one"]);
        file.Rejected.Single().Line.Should().Be(2);
    }

    [TestMethod]
    public void ALineFeedAloneAndACarriageReturnAloneEndALine()
    {
        var file = Read("ALPHA=\"one\"\nBETA=\"two\"\rGAMMA=\"three\"\r\n");

        Pairs(file).Should().Equal(["ALPHA|one", "BETA|two", "GAMMA|three"]);
        file.Rejected.Should().BeEmpty();
    }

    [TestMethod]
    public void ALastLineWithoutCrlfFollowsTheSameLengthLimitsAsAnyOtherLine()
    {
        var value254 = new string('x', 254 - "K=\"\"".Length);
        var value255 = new string('x', 255 - "K=\"\"".Length);

        var short4 = Read("A=\"\"");
        var long254 = Read($"K=\"{value254}\"");
        var long255 = Read($"K=\"{value255}\"");

        short4.Rejected.Single().Reason.Should().Contain("too short");
        long254.Entries.Count.Should().Be(1);
        long255.Rejected.Single().Reason.Should().Contain("too long");
    }

    [TestMethod]
    public void TheTerminatorAfterTheLastLineStartsNoLine()
    {
        Read("ALPHA=\"one\"\r\n").Rejected.Should().BeEmpty();
        Read("").Rejected.Should().BeEmpty();
    }

    [TestMethod]
    public void ARepeatedKeyKeepsItsFirstPlaceAndItsLastValue()
    {
        var file = Read("ALPHA=\"one\"\r\nBETA=\"two\"\r\nALPHA=\"three\"\r\n");

        Pairs(file).Should().Equal(["ALPHA|three", "BETA|two"]);
    }

    [TestMethod]
    public void KeysAreCaseSensitive()
    {
        var file = Read("ALPHA=\"one\"\r\nalpha=\"two\"\r\n");

        Pairs(file).Should().Equal(["ALPHA|one", "alpha|two"]);
    }

    [TestMethod]
    public void AValueLookupFindsTheValueOfAKey()
    {
        var file = Read("ALPHA=\"one\"\r\n");

        file.Get("ALPHA").Should().Be("one");
        file.Get("BETA").Should().BeNull();
    }

    [TestMethod]
    public void ALineOfFourCharactersIsRejectedAsTooShort()
    {
        var file = Read("A=\"b\r\nALPHA=\"one\"\r\n");

        Pairs(file).Should().Equal(["ALPHA|one"]);
        var rejected = file.Rejected.Single();
        rejected.Line.Should().Be(1);
        rejected.Reason.Should().Contain("too short");
    }

    [TestMethod]
    public void ALineOfFiveCharactersIsLongEnough()
    {
        var file = Read("A=\"b\"\r\n");

        Pairs(file).Should().Equal(["A|b"]);
    }

    [TestMethod]
    public void ABlankLineIsRejectedAndTheLineNumbersCountIt()
    {
        var file = Read("ALPHA=\"one\"\r\n\r\nBETA=\"two\" \r\nno equals sign\r\n");

        Pairs(file).Should().Equal(["ALPHA|one", "BETA|two"]);
        file.Rejected.Select(r => r.Line).ToArray().Should().Equal([2, 4]);
    }

    [TestMethod]
    public void ALineWithoutAnEqualsSignIsRejected()
    {
        var rejected = Read("ALPHA \"one\"\r\n").Rejected.Single();

        rejected.Reason.Should().Contain("'='");
    }

    [TestMethod]
    public void ALineWithoutAQuoteAfterTheEqualsSignIsRejected()
    {
        var rejected = Read("ALPHA=one\"\r\n").Rejected.Single();

        rejected.Reason.Should().Contain("opening quote");
    }

    [TestMethod]
    public void ALineWithoutAClosingQuoteIsRejected()
    {
        var rejected = Read("ALPHA=\"one\r\n").Rejected.Single();

        rejected.Reason.Should().Contain("closing quote");
    }

    [TestMethod]
    public void AQuoteBeforeTheEqualsSignDoesNotOpenTheValue()
    {
        var rejected = Read("AL\"PHA=one\r\n").Rejected.Single();

        rejected.Reason.Should().Contain("opening quote");
    }

    [TestMethod]
    public void ALineOf255CharactersEndsTheProgramAndIsRejectedWhileOneOf254IsRead()
    {
        var value254 = new string('x', 254 - "K=\"\"".Length);
        var value255 = new string('x', 255 - "K=\"\"".Length);

        var file = Read($"K=\"{value254}\"\r\nL=\"{value255}\"\r\n");

        file.Entries.Count.Should().Be(1);
        var rejected = file.Rejected.Single();
        rejected.Line.Should().Be(2);
        rejected.Reason.Should().Contain("too long");
        rejected.Reason.Should().Contain("loads no key of the file");
    }

    [TestMethod]
    public void AControlZEndsTheFile()
    {
        var file = Read("ALPHA=\"one\"\r\n\u001aBETA=\"two\"\r\n");

        Pairs(file).Should().Equal(["ALPHA|one"]);
        file.Rejected.Should().BeEmpty();
    }

    [TestMethod]
    public void ANulByteEndsWhatTheProgramSeesOfALine()
    {
        var file = Read("ALPHA=\"one\0two\"\r\n");

        file.Rejected.Single().Reason.Should().Contain("closing quote");
        file.Entries.Should().BeEmpty();
    }

    [TestMethod]
    public void EachByteIsOneCharacter()
    {
        var file = TextFile.Read([(byte)'K', (byte)'=', (byte)'"', 0xE4, 0xFF, (byte)'"']);

        file.Get("K").Should().Be("äÿ");
    }
}
