using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The expected lines in territory-updates.txt are the output of the emulator harness (tools/GhidraDump/emulate.py, command
// territory:N:S0,S1,S2:STEPS) running the territory update at 0x45e375 of the reference Siedler1.exe on an empty map with the
// buildings the steps write (docs/rules/territory.md). A case is replayed here with the same buildings in typed state and the program's
// weights, and each update's owner counts and changed nodes are compared.
[TestClass]
public sealed class TerritoryUpdateTests
{
    public static IEnumerable<object[]> Cases
    {
        get
        {
            var lines = RecordingLines.WithoutHashComments("territory-updates.txt").ToList();
            var starts = lines.Select((line, index) => (line, index)).Where(l => l.line.StartsWith("case ")).ToList();
            foreach (var (line, index) in starts)
            {
                var next = starts
                    .Where(other => other.index > index)
                    .Select(other => other.index)
                    .DefaultIfEmpty(lines.Count)
                    .First();
                yield return [line, string.Join('\n', lines.Skip(index + 1).Take(next - index - 1))];
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    [TestCategory(Needs.Install)]
    public void EachUpdateGivesTheNodesAndCountsOfTheEmulator(string header, string expected)
    {
        var fields = header["case ".Length..]
            .Split(' ')
            .Select(f => f.Split('=', 2))
            .ToDictionary(f => f[0], f => f[1]);
        MapSize.TryFromValue(int.Parse(fields["size"], CultureInfo.InvariantCulture), out var size, out _);
        var tables = TestProgram.Tables();
        var map = new Map(size!);
        var buildings = new BuildingTable();
        var territory = new Territory(map, buildings, tables);
        var actual = new List<string>();

        foreach (var step in fields["steps"].Split(';'))
        {
            var (kind, rest) = step.Split(':') is [var k, var r]
                ? (k, r.Split(','))
                : throw new InvalidDataException(step);
            var node = (
                X: int.Parse(rest[0], CultureInfo.InvariantCulture),
                Y: int.Parse(rest[1], CultureInfo.InvariantCulture)
            );
            if (kind == "b")
            {
                buildings.Add(BuildingOf(rest, node));

                continue;
            }

            var before = Enumerable.Range(0, map.Count).Select(index => map.At(index).Owner.Code).ToArray();
            territory.Update(node.X, node.Y);
            var changed = Enumerable
                .Range(0, map.Count)
                .Where(index => map.At(index).Owner.Code != before[index])
                .Select(index => $"{index % size!.Width},{index / size.Width}:{map.At(index).Owner.Code}");
            var counts = Enumerable.Range(0, Territory.Players).Select(territory.OwnedNodes);
            actual.Add(
                $"update={node.X},{node.Y} counts={string.Join(',', counts)} changed={string.Join(';', changed)}"
            );
        }

        string.Join('\n', actual).Should().Be(expected);
    }

    // The emulator's building: the type's number, the player, and the status byte (0x10 occupied, 0x20 burning), with a sixth field for a site.
    static Building BuildingOf(string[] fields, (int X, int Y) node)
    {
        var type = int.Parse(fields[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture) switch
        {
            0x18 => BuildingType.Castle,
            0xb => BuildingType.GuardHut,
            0x15 => BuildingType.Watchtower,
            _ => BuildingType.LargeCastle,
        };
        var status = int.Parse(fields[4], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var site = fields.Length > 5;
        var building = new Building(type, node.X, node.Y, 0, constructing: site || type == BuildingType.Castle)
        {
            Player = int.Parse(fields[3], CultureInfo.InvariantCulture),
            IsDemolishing = (status & 0x20) != 0,
            Site = site
                ? new BuildingSite
                {
                    Planks = 1,
                    Stones = 1,
                    TargetHeight = 1,
                }
                : null,
        };
        if ((status & 0x10) != 0)
        {
            building.Knights.Add(1);
            building.Occupied = true;
        }

        return building;
    }
}
