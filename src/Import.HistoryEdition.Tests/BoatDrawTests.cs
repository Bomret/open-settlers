using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// boat-draws.txt is the output of the emulator verb draw with site@X,Y on a finished boat builder's node (tools/GhidraDump/emulate.py,
// EmulateDraw.java, ADR 0008): the original's building draw (0x44e329, whose stub 0x44e64b draws the boat) after the passes of a goods game
// with one plank. good<entry>/x,y is the sprite of a good with the entry the call reads before it adds 320. MapView.Tests checks that the
// view places the boat at the offset from the house that the recording holds.
[TestClass]
public sealed class BoatDrawTests
{
    const string Fixture = "boat-draws.txt";

    [TestMethod]
    public void EachProgressOfTheBoatDrawsTheSpriteTheOriginalDrawsBesideTheHouse()
    {
        var passes = File.ReadAllLines(Fixture)
            .Where(line => line.StartsWith("pass=", StringComparison.Ordinal))
            .Select(line =>
            {
                var fields = line.Split(' ').Select(f => f.Split('=', 2)).ToDictionary(f => f[0], f => f[1]);

                return (Progress: Convert.FromHexString(fields["b"])[9], Drawn: fields["d"].Split(';'));
            })
            .ToList();
        passes.Select(p => (int)p.Progress).Distinct().Order().Should().Equal(0, 1, 2, 3, 4, 5, 6, 7);

        foreach (var (progress, drawn) in passes)
        {
            var goods = drawn.Where(call => call.StartsWith("good", StringComparison.Ordinal)).ToList();
            if (progress == 0)
            {
                goods.Should().BeEmpty();
                continue;
            }

            var (houseX, houseY) = Place(drawn[1]);
            var (x, y) = Place(goods.Single());
            (x - houseX, y - houseY).Should().Be((-10, 5));
            (ObjectSprites.BoatEntry(progress) - ObjectSprites.GoodsFirstEntry)
                .Should()
                .Be(int.Parse(goods.Single().Split('/')[0]["good".Length..], CultureInfo.InvariantCulture));
        }
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheInstallHoldsAnImageForEveryProgressOfTheBoat()
    {
        var source = HistoryEditionSource.Load(TestProgram.OpenInstall(), TestProgram.Tables());

        foreach (var progress in Enumerable.Range(1, 7))
        {
            var image = source.Draw(
                new BoatDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Progress = progress,
                }
            );

            image.Should().NotBeNull(because: $"progress {progress}");
            image!.Width.Should().BeGreaterThan(0, because: $"progress {progress}");
        }
    }

    static (int X, int Y) Place(string call)
    {
        var place = call.Split('/')[^1].Split(',');

        return (int.Parse(place[0], CultureInfo.InvariantCulture), int.Parse(place[1], CultureInfo.InvariantCulture));
    }
}
